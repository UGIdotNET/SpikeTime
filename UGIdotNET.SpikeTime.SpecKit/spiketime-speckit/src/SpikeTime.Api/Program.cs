using SpikeTime.Api.Endpoints;
using SpikeTime.Application.Availability;
using SpikeTime.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<CheckAvailability>();

var app = builder.Build();

app.UseExceptionHandler();
app.MapStatusEndpoints();

app.Run();
