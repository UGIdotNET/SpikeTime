using Microsoft.EntityFrameworkCore;
using SpikeTime.Web.Components;
using SpikeTime.Web.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTaskDatabase(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TaskService>();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

try
{
    await using var context = await app.Services.GetRequiredService<IDbContextFactory<TaskDbContext>>().CreateDbContextAsync();
    await context.Database.MigrateAsync();
}
catch (Exception exception)
{
    app.Logger.LogCritical(exception, "Impossibile applicare le migrazioni del database all'avvio.");
    throw;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
