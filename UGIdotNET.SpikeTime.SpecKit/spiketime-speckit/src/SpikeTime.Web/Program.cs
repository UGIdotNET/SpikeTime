using SpikeTime.Web.Components;
using SpikeTime.Web.Endpoints;
using SpikeTime.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents();
if (string.IsNullOrWhiteSpace(builder.Configuration["services:api:http:0"]))
{
    throw new InvalidOperationException(
        "Missing service discovery configuration 'services:api:http:0'; start the portal through its AppHost.");
}
builder.Services.AddHttpClient<ApiAvailabilityClient>(client =>
    client.BaseAddress = new Uri("http://api"));

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.MapStatusEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>();

app.Run();
