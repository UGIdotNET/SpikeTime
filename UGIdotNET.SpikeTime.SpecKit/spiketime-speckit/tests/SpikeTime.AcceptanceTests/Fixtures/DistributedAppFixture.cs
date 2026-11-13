using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace SpikeTime.AcceptanceTests.Fixtures;

public sealed class DistributedAppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);
    private static readonly HashSet<string> CommandResources = ["api", "sql"];
    private static readonly HashSet<string> ResourceCommands =
        [KnownResourceCommands.StartCommand, KnownResourceCommands.StopCommand];
    private readonly string _password =
        "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
    private readonly Stopwatch _startupTimer = new();
    private IDistributedApplicationTestingBuilder? _builder;
    private DistributedApplication? _application;

    public string RunId { get; } = Guid.NewGuid().ToString("N");

    public string GetEndpoint(string resourceName, string endpointName = "http") =>
        Application.GetEndpoint(resourceName, endpointName).ToString();

    public HttpClient CreateHttpClient(string resourceName)
    {
        var client = new HttpClient(new SocketsHttpHandler { UseProxy = false })
        {
            BaseAddress = new Uri(GetEndpoint(resourceName)),
            Timeout = TimeSpan.FromSeconds(10)
        };
        return client;
    }

    public async Task InitializeAsync()
    {
        _startupTimer.Start();
        await EnsureLinuxContainerRuntimeAsync();
        await StartApplicationAsync();
    }

    public async Task RestartAsync()
    {
        await DisposeApplicationAsync();
        _startupTimer.Restart();
        await StartApplicationAsync();
    }

    public async Task<string> GetConnectionStringAsync(
        string resourceName,
        CancellationToken cancellationToken = default) =>
        await Application.GetConnectionStringAsync(resourceName, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The fixture-owned '{resourceName}' resource has no connection string.");

    public async Task<bool> HasConnectionStringAsync(
        string resourceName,
        CancellationToken cancellationToken = default)
    {
        var connectionString = await Application.GetConnectionStringAsync(
            resourceName,
            cancellationToken);
        return !string.IsNullOrWhiteSpace(connectionString);
    }

    public async Task ExecuteResourceCommandAsync(
        string resourceName,
        string commandName,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (!CommandResources.Contains(resourceName))
        {
            throw new ArgumentOutOfRangeException(
                nameof(resourceName),
                "Only fixture-owned API and SQL resources can be controlled.");
        }

        if (!ResourceCommands.Contains(commandName))
        {
            throw new ArgumentOutOfRangeException(nameof(commandName));
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            var service = Application.Services.GetRequiredService<ResourceCommandService>();
            var result = await service.ExecuteCommandAsync(resourceName, commandName, deadline.Token)
                .WaitAsync(timeout, cancellationToken);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    $"The fixture-owned '{resourceName}' resource command '{commandName}' failed.");
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The fixture-owned '{resourceName}' resource command '{commandName}' exceeded {timeout}.",
                exception);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"The fixture-owned '{resourceName}' resource command '{commandName}' exceeded {timeout}.",
                exception);
        }
    }

    public async Task WaitForAllHealthyAsync(CancellationToken cancellationToken = default)
    {
        foreach (var resourceName in new[] { "sql", "api", "web" })
        {
            var remaining = StartupTimeout - _startupTimer.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                throw new TimeoutException(
                    $"The complete application did not become healthy within {StartupTimeout}.");
            }

            await WaitForHealthyAsync(resourceName, remaining, cancellationToken);
        }
    }

    public async Task DisposeAsync() => await DisposeApplicationAsync();

    private async Task StartApplicationAsync()
    {
        var remaining = StartupTimeout - _startupTimer.Elapsed;
        if (remaining <= TimeSpan.Zero)
        {
            throw new TimeoutException(
                $"The distributed application did not start within {StartupTimeout}.");
        }

        using var setupTimeout = new CancellationTokenSource(remaining);
        try
        {
            _builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.SpikeTime_AppHost>(
                [
                    "--environment=Testing",
                    $"Infrastructure:TestRunId={RunId}",
                    $"Parameters:sql-password={_password}"
                ],
                setupTimeout.Token);
        }
        catch (OperationCanceledException exception) when (setupTimeout.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The distributed application test builder was not created within {StartupTimeout}.",
                exception);
        }

        remaining = StartupTimeout - _startupTimer.Elapsed;
        if (remaining <= TimeSpan.Zero)
        {
            throw new TimeoutException(
                $"The distributed application did not start within {StartupTimeout}.");
        }

        using var buildTimeout = new CancellationTokenSource(remaining);
        try
        {
            _application = await _builder.BuildAsync(buildTimeout.Token).WaitAsync(remaining);
        }
        catch
        {
            _builder.Dispose();
            _builder = null;
            throw;
        }

        remaining = StartupTimeout - _startupTimer.Elapsed;
        if (remaining <= TimeSpan.Zero)
        {
            await DisposeApplicationAsync();
            throw new TimeoutException(
                $"The distributed application did not start within {StartupTimeout}.");
        }

        using var startTimeout = new CancellationTokenSource(remaining);
        try
        {
            await _application.StartAsync(startTimeout.Token).WaitAsync(remaining);
        }
        catch (OperationCanceledException exception) when (startTimeout.IsCancellationRequested)
        {
            await DisposeApplicationAsync();
            throw new TimeoutException(
                $"The distributed application did not start within {StartupTimeout}.",
                exception);
        }
        catch
        {
            await DisposeApplicationAsync();
            throw;
        }
    }

    public async Task WaitForProcessUpAsync(
        string resourceName,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        await WaitForResourceAsync(resourceName, timeout, cancellationToken);
    }

    public async Task WaitForHealthyAsync(
        string resourceName,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        await WaitForResourceHealthyAsync(resourceName, timeout, cancellationToken);
    }

    private async Task DisposeApplicationAsync()
    {
        if (_application is not null)
        {
            await _application.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(30));
            _application = null;
        }

        _builder?.Dispose();
        _builder = null;
    }

    private DistributedApplication Application =>
        _application ?? throw new InvalidOperationException("The distributed fixture is not initialized.");

    private async Task WaitForResourceAsync(
        string resourceName,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await Application.ResourceNotifications.WaitForResourceAsync(
                resourceName,
                KnownResourceStates.Running,
                deadline.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Resource '{resourceName}' did not start within {timeout}.",
                exception);
        }
    }

    private async Task WaitForResourceHealthyAsync(
        string resourceName,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await Application.ResourceNotifications.WaitForResourceHealthyAsync(
                resourceName,
                deadline.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Resource '{resourceName}' did not become healthy within {timeout}.",
                exception);
        }
    }

    private static async Task EnsureLinuxContainerRuntimeAsync()
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "docker",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("info");
        process.StartInfo.ArgumentList.Add("--format");
        process.StartInfo.ArgumentList.Add("{{.OSType}}");

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException(
                    "A Docker-compatible Linux container runtime is required for acceptance tests.");
            }
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException(
                "Install or start a Docker-compatible Linux container runtime before running acceptance tests.");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(outputTask, errorTask);
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            throw new InvalidOperationException(
                "The Docker-compatible container runtime did not respond within ten seconds.",
                exception);
        }

        var output = await outputTask;
        if (process.ExitCode != 0 || !string.Equals(output.Trim(), "linux", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Start a Docker-compatible Linux container runtime before running acceptance tests.");
        }
    }
}
