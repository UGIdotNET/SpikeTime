using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Playwright;
using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class TaskCreationBrowserTests
{
    [Fact]
    public async Task StartupCreatesDatabaseAndAllowsTaskCreationWithoutManualMigration()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"spiketime-startup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "tasks.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        var address = $"http://127.0.0.1:{GetAvailablePort()}";
        Process? server = null;
        try
        {
            Assert.False(File.Exists(databasePath));
            server = await StartServerAsync(FindProjectDirectory(), address, connectionString, waitForSuccessfulResponse: false);
            Assert.True(File.Exists(databasePath), "L'avvio deve creare il database configurato.");
            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();
            await using var schema = connection.CreateCommand();
            schema.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Tasks'";
            Assert.Equal(1L, (long)(await schema.ExecuteScalarAsync())!);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Channel = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSER_CHANNEL")
            });
            await using var session = await browser.NewContextAsync();
            var page = await session.NewPageAsync();
            await page.GotoAsync(address);
            await page.GetByLabel("Titolo").FillAsync("Task dopo l'avvio");
            await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
            await page.GetByText("Task creato", new() { Exact = true }).WaitForAsync();
            await using var query = connection.CreateCommand();
            query.CommandText = "SELECT Title FROM Tasks";
            Assert.Equal("Task dopo l'avvio", await query.ExecuteScalarAsync());
        }
        finally
        {
            if (server is not null)
                StopServer(server);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SaveFailureIsReportedWithoutSuccessAndLogged()
    {
        var logs = new ConcurrentQueue<string>();
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByLabel("Titolo").FillAsync("Task non salvato");
            await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
            await page.GetByText("Impossibile salvare il task. Riprova.", new() { Exact = true })
                .WaitForAsync(new() { Timeout = 5000 });
            Assert.Equal(0, await page.GetByText("Task creato", new() { Exact = true }).CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Article).CountAsync());
            Assert.Contains(logs, line => line.Contains("Errore durante il salvataggio del task", StringComparison.Ordinal));
        }, async context =>
        {
            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER fail_task_save BEFORE INSERT ON Tasks BEGIN SELECT RAISE(FAIL, 'test save failure'); END;");
        }, logs);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Dettagli del task")]
    public async Task FormCreatesTaskWithOptionalDescription(string? description)
    {
        await RunUiScenarioAsync(async page =>
        {
            Assert.Equal(1, await page.GetByLabel("Titolo").CountAsync());
            await page.GetByLabel("Titolo").FillAsync("Un nuovo task", new() { Timeout = 3000 });
            if (description is not null)
                await page.GetByLabel("Descrizione").FillAsync(description);
            await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
            await page.GetByText("Task creato", new() { Exact = true }).WaitForAsync(new() { Timeout = 10000 });
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Un nuovo task" });
            await task.WaitForAsync();
            if (description is not null)
                Assert.Contains(description, await task.InnerTextAsync());
            var contents = await task.InnerTextAsync();
            Assert.DoesNotContain("Presa in carico", contents);
            Assert.DoesNotContain("Completamento", contents);
            Assert.DoesNotContain("Effort", contents, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task CreatedTasksCanBeStartedIndependentlyAndCompleted()
    {
        await RunUiScenarioAsync(async page =>
        {
            foreach (var title in new[] { "Primo task", "Secondo task" })
            {
                await page.GetByLabel("Titolo").FillAsync(title);
                await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
                await page.GetByText("Task creato", new() { Exact = true }).WaitForAsync();
                await page.GetByRole(AriaRole.Article).Filter(new() { HasText = title }).WaitForAsync();
            }

            var pending = page.GetByRole(AriaRole.Region, new() { Name = "Da iniziare" });
            var active = page.GetByRole(AriaRole.Region, new() { Name = "Task attivi" });
            foreach (var title in new[] { "Primo task", "Secondo task" })
            {
                var task = pending.GetByRole(AriaRole.Article).Filter(new() { HasText = title });
                await task.GetByRole(AriaRole.Button, new() { Name = "Prendi in carico" }).ClickAsync(new() { Timeout = 5000 });
                await active.GetByRole(AriaRole.Article).Filter(new() { HasText = title }).WaitForAsync(new() { Timeout = 5000 });
            }
            Assert.Equal(0, await pending.GetByRole(AriaRole.Article).CountAsync());
            var first = active.GetByRole(AriaRole.Article).Filter(new() { HasText = "Primo task" });
            Assert.DoesNotContain("Effort", await first.InnerTextAsync(), StringComparison.OrdinalIgnoreCase);
            await first.GetByRole(AriaRole.Button, new() { Name = "Completa" }).ClickAsync();
            await first.GetByText("Effort totale", new() { Exact = false }).WaitForAsync();
            var second = active.GetByRole(AriaRole.Article).Filter(new() { HasText = "Secondo task" });
            Assert.DoesNotContain("Effort", await second.InnerTextAsync(), StringComparison.OrdinalIgnoreCase);
        });
    }

    [Theory]
    [InlineData("Europe/Rome", "3,00", "2,00")]
    [InlineData("America/New_York", "5,00", "0,00")]
    public async Task DailyViewUsesBrowserTimeZone(string timeZone, string firstDayHours, string secondDayHours)
    {
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByLabel("Giorno").FillAsync("2024-01-01", new() { Timeout = 5000 });
            var task = page.GetByRole(AriaRole.Region, new() { Name = "Task attivi" })
                .GetByRole(AriaRole.Article).Filter(new() { HasText = "Cambio giorno" });
            if (firstDayHours == "0,00")
                Assert.Equal(0, await task.CountAsync());
            else
            {
                Assert.Contains($"Effort giornaliero: {firstDayHours}", await task.InnerTextAsync());
                Assert.Contains("Effort totale: 5,00", await task.InnerTextAsync());
            }
            await page.GetByLabel("Giorno").FillAsync("2024-01-02");
            if (secondDayHours == "0,00")
                await task.WaitForAsync(new() { State = WaitForSelectorState.Detached });
            else
            {
                await task.WaitForAsync();
                Assert.Contains($"Effort giornaliero: {secondDayHours}", await task.InnerTextAsync());
                Assert.Contains("Effort totale: 5,00", await task.InnerTextAsync());
            }
        }, async context =>
        {
            context.Tasks.Add(new TaskItem
            {
                Title = "Cambio giorno",
                StartedAt = DateTimeOffset.Parse("2024-01-01T22:00:00+02:00"),
                CompletedAt = DateTimeOffset.Parse("2024-01-02T03:00:00+02:00")
            });
            await context.SaveChangesAsync();
        }, timeZone: timeZone);
    }

    [Fact]
    public async Task CorrectionRequiresAmbiguousOccurrenceAndUpdatesEffort()
    {
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Correzione" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync(new() { Timeout = 5000 });
            await task.GetByLabel("Presa in carico", new() { Exact = true }).FillAsync("2024-10-27T02:30");
            await task.GetByLabel("Completamento", new() { Exact = true }).FillAsync("2024-10-27T03:00");
            await task.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await page.GetByText("Selezionare l'occorrenza dell'ora ambigua.", new() { Exact = true }).WaitForAsync();
            await task.GetByLabel("Occorrenza presa in carico").SelectOptionAsync(new SelectOptionValue { Label = "UTC+01:00" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await task.GetByText("Effort totale: 0,50 ore", new() { Exact = true }).WaitForAsync();
            await task.GetByText("Effort giornaliero: 0,50 ore", new() { Exact = true }).WaitForAsync();
        }, SeedCompletedTask, timeZone: "Europe/Rome");
    }

    [Fact]
    public async Task InvalidCorrectionKeepsInputAndSavedDates()
    {
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Correzione" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync(new() { Timeout = 5000 });
            await task.GetByLabel("Presa in carico", new() { Exact = true }).FillAsync("2024-03-31T02:30");
            await task.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await page.GetByText("L'ora locale non esiste nel fuso del browser.", new() { Exact = true }).WaitForAsync();
            Assert.StartsWith("2024-03-31T02:30", await task.GetByLabel("Presa in carico", new() { Exact = true }).InputValueAsync());
            await page.ReloadAsync();
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            await task.GetByText("Effort totale: 2,50 ore", new() { Exact = true }).WaitForAsync();
        }, SeedCompletedTask, timeZone: "Europe/Rome");
    }

    [Fact]
    public async Task MissingBrowserTimeZoneDoesNotUseFallback()
    {
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByText("Impossibile determinare il fuso del browser.", new() { Exact = true }).WaitForAsync();
            Assert.Equal(0, await page.GetByLabel("Giorno").CountAsync());
            await page.GetByText("Da iniziare", new() { Exact = true }).WaitForAsync();
        }, unavailableTimeZone: true);
    }

    [Fact]
    public async Task FailedLifecycleSaveIsReportedAndLogged()
    {
        var logs = new ConcurrentQueue<string>();
        await RunUiScenarioAsync(async page =>
        {
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Non salvato" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Prendi in carico" }).ClickAsync(new() { Timeout = 5000 });
            await page.GetByText("Impossibile salvare il task. Riprova.", new() { Exact = true }).WaitForAsync();
            Assert.Equal(1, await page.GetByRole(AriaRole.Region, new() { Name = "Da iniziare" }).GetByRole(AriaRole.Article).CountAsync());
            Assert.Contains(logs, line => line.Contains("Errore durante la modifica del task", StringComparison.Ordinal));
        }, async context =>
        {
            context.Tasks.Add(new TaskItem { Title = "Non salvato" });
            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER fail_lifecycle_save BEFORE UPDATE ON Tasks BEGIN SELECT RAISE(FAIL, 'test save failure'); END;");
        }, logs);
    }

    [Fact]
    public async Task FailedCorrectionPreservesInputAndDatabase()
    {
        var logs = new ConcurrentQueue<string>();
        await RunUiScenarioAsync(async page =>
        {
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Correzione" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync();
            var start = task.GetByLabel("Presa in carico", new() { Exact = true });
            await start.FillAsync("2024-10-27T01:30");
            await task.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await page.GetByText("Impossibile salvare il task. Riprova.", new() { Exact = true }).WaitForAsync();
            Assert.StartsWith("2024-10-27T01:30", await start.InputValueAsync());
            Assert.Contains(logs, line => line.Contains("Errore durante la modifica del task", StringComparison.Ordinal));
            await page.ReloadAsync();
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            await task.GetByText("Effort totale: 2,50 ore", new() { Exact = true }).WaitForAsync();
        }, async context =>
        {
            await SeedCompletedTask(context);
            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER fail_correction BEFORE UPDATE ON Tasks BEGIN SELECT RAISE(FAIL, 'test save failure'); END;");
        }, logs, "Europe/Rome");
    }

    [Fact]
    public async Task StaleCorrectionPreservesInputUntilExplicitRefresh()
    {
        await RunUiScenarioAsync(async page =>
        {
            await using var secondSession = await page.Context.Browser!.NewContextAsync(new() { TimezoneId = "Europe/Rome" });
            var secondPage = await secondSession.NewPageAsync();
            await secondPage.GotoAsync(page.Url);
            await page.GetByLabel("Giorno").FillAsync("2024-10-27");
            await secondPage.GetByLabel("Giorno").FillAsync("2024-10-27");
            var first = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Correzione" });
            var second = secondPage.GetByRole(AriaRole.Article).Filter(new() { HasText = "Correzione" });
            await first.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync();
            await second.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync();
            await first.GetByLabel("Presa in carico", new() { Exact = true }).FillAsync("2024-10-27T01:30");
            await second.GetByLabel("Presa in carico", new() { Exact = true }).FillAsync("2024-10-27T01:00");
            await first.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await first.GetByText("Effort totale: 3,50 ore", new() { Exact = true }).WaitForAsync();
            await second.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await secondPage.GetByText("Il task è stato modificato da un'altra sessione. Aggiorna la vista.", new() { Exact = true }).WaitForAsync();
            Assert.StartsWith("2024-10-27T01:00", await second.GetByLabel("Presa in carico", new() { Exact = true }).InputValueAsync());
            await secondPage.GetByRole(AriaRole.Button, new() { Name = "Aggiorna vista" }).ClickAsync();
            await second.GetByText("Effort totale: 3,50 ore", new() { Exact = true }).WaitForAsync();
            Assert.StartsWith("2024-10-27T01:00", await second.GetByLabel("Presa in carico", new() { Exact = true }).InputValueAsync());
        }, SeedCompletedTask, timeZone: "Europe/Rome");
    }

    [Fact]
    public async Task StaleBrowserSessionShowsConflictWithoutOverwriting()
    {
        await RunUiScenarioAsync(async page =>
        {
            await using var secondSession = await page.Context.Browser!.NewContextAsync(new() { TimezoneId = "UTC" });
            var secondPage = await secondSession.NewPageAsync();
            await secondPage.GotoAsync(page.Url);
            var first = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "In corso" });
            var second = secondPage.GetByRole(AriaRole.Article).Filter(new() { HasText = "In corso" });
            await second.GetByRole(AriaRole.Button, new() { Name = "Completa" }).WaitForAsync(new() { Timeout = 5000 });
            await first.GetByRole(AriaRole.Button, new() { Name = "Completa" }).ClickAsync();
            await first.GetByText("Effort totale", new() { Exact = false }).WaitForAsync();
            await second.GetByRole(AriaRole.Button, new() { Name = "Completa" }).ClickAsync();
            await secondPage.GetByText("Il task è stato modificato da un'altra sessione. Aggiorna la vista.", new() { Exact = true }).WaitForAsync();
            await secondPage.GetByRole(AriaRole.Button, new() { Name = "Aggiorna vista" }).ClickAsync();
            await second.GetByText("Effort totale", new() { Exact = false }).WaitForAsync();
        }, async context =>
        {
            context.Tasks.Add(new TaskItem { Title = "In corso", StartedAt = DateTimeOffset.UtcNow.AddMinutes(-1) });
            await context.SaveChangesAsync();
        }, timeZone: "UTC");
    }

    private static async Task SeedCompletedTask(TaskDbContext context)
    {
        context.Tasks.Add(new TaskItem
        {
            Title = "Correzione",
            StartedAt = DateTimeOffset.Parse("2024-10-27T00:30:00Z"),
            CompletedAt = DateTimeOffset.Parse("2024-10-27T03:00:00Z")
        });
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FormRejectsMissingTitle(string title)
    {
        await RunUiScenarioAsync(async page =>
        {
            Assert.Equal(1, await page.GetByLabel("Titolo").CountAsync());
            await page.GetByLabel("Titolo").FillAsync(title, new() { Timeout = 3000 });
            await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
            await page.GetByText("Il titolo è obbligatorio.", new() { Exact = true }).WaitForAsync();
            Assert.Equal(0, await page.GetByRole(AriaRole.Article).CountAsync());
            Assert.Equal(0, await page.GetByText("Task creato", new() { Exact = true }).CountAsync());
        });
    }

    [Fact]
    public async Task CreatedTaskIsAvailableInAnotherSessionAndAfterRestart()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"spiketime-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "tasks.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";
        var projectDirectory = FindProjectDirectory();
        var port = GetAvailablePort();
        var address = $"http://127.0.0.1:{port}";
        Process? server = null;
        try
        {
            server = await StartServerAsync(projectDirectory, address, connectionString);
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Channel = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSER_CHANNEL")
            });
            await using (var firstSession = await browser.NewContextAsync())
            {
                var page = await firstSession.NewPageAsync();
                await page.GotoAsync(address);
                await page.GetByLabel("Titolo").FillAsync("Preparare il report", new() { Timeout = 3000 });
                await page.GetByLabel("Descrizione").FillAsync("Raccogliere i dati");
                await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
                await page.GetByText("Task creato", new() { Exact = true }).WaitForAsync();
            }

            await using (var secondSession = await browser.NewContextAsync())
            {
                var page = await secondSession.NewPageAsync();
                await page.GotoAsync(address);
                await AssertTaskVisibleAsync(page);
            }

            StopServer(server);
            server = null;
            server = await StartServerAsync(projectDirectory, address, connectionString);
            await using var afterRestart = await browser.NewContextAsync();
            var restartPage = await afterRestart.NewPageAsync();
            await restartPage.GotoAsync(address);
            await AssertTaskVisibleAsync(restartPage);
        }
        finally
        {
            if (server is not null)
                StopServer(server);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task MigratedDatabaseSupportsFullLifecycleAcrossBrowserTimeZones()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"spiketime-upgrade-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var connectionString = $"Data Source={Path.Combine(directory, "tasks.db")};Pooling=False";
        var address = $"http://127.0.0.1:{GetAvailablePort()}";
        var options = new DbContextOptionsBuilder<TaskDbContext>().UseSqlite(connectionString).Options;
        Process? server = null;
        try
        {
            await using (var oldDatabase = new TaskDbContext(options))
            {
                await oldDatabase.GetService<IMigrator>().MigrateAsync("20261127180817_InitialCreate");
                await oldDatabase.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Tasks (Title, Description, StartedAt, CompletedAt) VALUES ('Task precedente', 'Conservato', NULL, NULL)");
            }
            server = await StartServerAsync(FindProjectDirectory(), address, connectionString);
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new()
            {
                Headless = true,
                Channel = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSER_CHANNEL")
            });
            await using var rome = await browser.NewContextAsync(new() { TimezoneId = "Europe/Rome" });
            var page = await rome.NewPageAsync();
            await page.GotoAsync(address);
            await page.GetByText("Task precedente", new() { Exact = true }).WaitForAsync();
            await page.GetByLabel("Titolo").FillAsync("Verifica migrazione");
            await page.GetByRole(AriaRole.Button, new() { Name = "Salva task" }).ClickAsync();
            var task = page.GetByRole(AriaRole.Article).Filter(new() { HasText = "Verifica migrazione" });
            await task.GetByRole(AriaRole.Button, new() { Name = "Prendi in carico" }).ClickAsync();
            await task.GetByRole(AriaRole.Button, new() { Name = "Completa" }).ClickAsync();
            await task.GetByRole(AriaRole.Button, new() { Name = "Correggi date" }).ClickAsync();
            await task.GetByLabel("Presa in carico", new() { Exact = true }).FillAsync("2024-01-02T00:00");
            await task.GetByLabel("Completamento", new() { Exact = true }).FillAsync("2024-01-02T03:00");
            await task.GetByRole(AriaRole.Button, new() { Name = "Salva correzione" }).ClickAsync();
            await task.WaitForAsync(new() { State = WaitForSelectorState.Detached });
            await page.GetByLabel("Giorno").FillAsync("2024-01-02");
            await task.GetByText("Effort giornaliero: 3,00 ore", new() { Exact = true }).WaitForAsync();
            await page.ReloadAsync();
            await page.GetByLabel("Giorno").FillAsync("2024-01-02");
            await task.GetByText("Effort totale: 3,00 ore", new() { Exact = true }).WaitForAsync();

            await using var newYork = await browser.NewContextAsync(new() { TimezoneId = "America/New_York" });
            var otherPage = await newYork.NewPageAsync();
            await otherPage.GotoAsync(address);
            await otherPage.GetByLabel("Giorno").FillAsync("2024-01-02");
            var otherTask = otherPage.GetByRole(AriaRole.Article).Filter(new() { HasText = "Verifica migrazione" });
            Assert.Equal(0, await otherTask.CountAsync());
            await otherPage.GetByLabel("Giorno").FillAsync("2024-01-01");
            await otherTask.GetByText("Effort giornaliero: 3,00 ore", new() { Exact = true }).WaitForAsync();

            await using var database = new TaskDbContext(options);
            Assert.Equal(2, (await database.Database.GetAppliedMigrationsAsync()).Count());
            var existing = await database.Tasks.SingleAsync(item => item.Title == "Task precedente");
            Assert.Equal("Conservato", existing.Description);
            var stored = await database.Tasks.SingleAsync(item => item.Title == "Verifica migrazione");
            Assert.Equal(DateTimeOffset.Parse("2024-01-01T23:00:00Z"), stored.StartedAt);
            Assert.Equal(DateTimeOffset.Parse("2024-01-02T02:00:00Z"), stored.CompletedAt);
        }
        finally
        {
            if (server is not null)
                StopServer(server);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task AssertTaskVisibleAsync(IPage page)
    {
        await page.GetByText("Preparare il report", new() { Exact = true }).WaitForAsync();
        await page.GetByText("Raccogliere i dati", new() { Exact = true }).WaitForAsync();
    }

    private static async Task RunUiScenarioAsync(
        Func<IPage, Task> scenario,
        Func<TaskDbContext, Task>? setup = null,
        ConcurrentQueue<string>? logs = null,
        string? timeZone = null,
        bool unavailableTimeZone = false)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"spiketime-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var connectionString = $"Data Source={Path.Combine(directory, "tasks.db")};Pooling=False";
        Process? server = null;
        try
        {
            var address = $"http://127.0.0.1:{GetAvailablePort()}";
            server = await StartServerAsync(FindProjectDirectory(), address, connectionString, logs);
            if (setup is not null)
            {
                var options = new DbContextOptionsBuilder<TaskDbContext>().UseSqlite(connectionString).Options;
                await using var context = new TaskDbContext(options);
                await setup(context);
            }
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Channel = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSER_CHANNEL")
            });
            await using var session = await browser.NewContextAsync(new() { TimezoneId = timeZone });
            var page = await session.NewPageAsync();
            if (unavailableTimeZone)
                await page.RouteAsync("**/timezone*.js*", route => route.FulfillAsync(new()
                {
                    Status = 200, ContentType = "application/javascript", Body = "window.spikeTime = { timeZone: () => null };"
                }));
            await page.GotoAsync(address);
            await scenario(page);
        }
        finally
        {
            if (server is not null)
                StopServer(server);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string FindProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var project = Path.Combine(directory.FullName, "SpikeTime.Web", "SpikeTime.Web.csproj");
            if (File.Exists(project))
                return Path.GetDirectoryName(project)!;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("SpikeTime.Web project not found.");
    }

    private static int GetAvailablePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
        finally { listener.Stop(); }
    }

    private static async Task<Process> StartServerAsync(
        string projectDirectory,
        string address,
        string connectionString,
        ConcurrentQueue<string>? logs = null,
        bool waitForSuccessfulResponse = true)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = projectDirectory,
            UseShellExecute = false
        };
        if (logs is not null)
        {
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
        }
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name
            ?? throw new InvalidOperationException("Test build configuration not found.");
        foreach (var argument in new[] { "run", "--no-build", "--no-launch-profile", "--configuration", configuration, "--urls", address })
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["ConnectionStrings__Tasks"] = connectionString;
        var process = new Process { StartInfo = startInfo };
        if (logs is not null)
        {
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) logs.Enqueue(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) logs.Enqueue(e.Data); };
        }
        if (!process.Start())
            throw new InvalidOperationException("Could not start server.");
        if (logs is not null)
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false })
        {
            Timeout = TimeSpan.FromSeconds(1)
        };
        var ready = false;
        try
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (process.HasExited)
                    throw new InvalidOperationException($"Server exited with code {process.ExitCode}.");
                try
                {
                    using var response = await client.GetAsync(address);
                    if (response.IsSuccessStatusCode || !waitForSuccessfulResponse)
                    {
                        ready = true;
                        return process;
                    }
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                await Task.Delay(200);
            }
            throw new TimeoutException("Server did not become ready.");
        }
        finally
        {
            if (!ready)
                StopServer(process);
        }
    }

    private static void StopServer(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
        process.Dispose();
    }
}
