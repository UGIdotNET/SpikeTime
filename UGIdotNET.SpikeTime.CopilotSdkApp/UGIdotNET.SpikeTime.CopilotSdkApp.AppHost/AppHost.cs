var builder = DistributedApplication.CreateBuilder(args);

builder.AddProject<Projects.UGIdotNET_SpikeTime_CopilotSdkApp_Web>("webapp")
    .WithEnvironment("COPILOT_OTLP_ENDPOINT",
        builder.Configuration["ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL"]);

builder.Build().Run();
