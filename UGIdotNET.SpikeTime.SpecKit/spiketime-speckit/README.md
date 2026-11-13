# spiketime-speckit

## Local startup, configuration, and shutdown

### Prerequisites

- Windows 11 x64, PowerShell 7, .NET SDK `11.0.100` (patch roll-forward is enabled),
  Aspire CLI `13.6.5`, and a Docker-compatible Linux-container runtime.
- NuGet and container-registry access. Trust the ASP.NET Core HTTPS development
  certificate through the normal .NET setup.

Restore and build the full solution from this directory:

```powershell
dotnet restore .\SpikeTime.slnx
dotnet build .\SpikeTime.slnx --no-restore
```

### Start and inspect

The AppHost creates a SQL password in its local secret store and reuses it with the
checkout-scoped SQL data volume. Do not rotate that password while retaining the volume.
The Web and API projects should be started through the AppHost, not launched individually.

```powershell
$appHost = (Resolve-Path .\src\SpikeTime.AppHost\SpikeTime.AppHost.csproj).Path
aspire start --apphost $appHost --non-interactive
aspire wait sql --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait api --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait web --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire describe --format Table --apphost $appHost --non-interactive
```

Open the portal HTTPS address from the summary. The initial page is anonymous. Its
availability is refreshed when the page is reloaded; it shows a generic unavailable message
if the API or database cannot serve requests. No per-service source edits or manually entered
SQL credentials are needed.

Use the summary for endpoint discovery. Do not capture resource-detail or environment output,
which may include connection strings and other local secrets.

### Shutdown

```powershell
aspire stop --apphost $appHost --non-interactive
```

This stops the SQL container and application processes while preserving the checkout-scoped
data volume. Restart through the same AppHost and keep the generated password. Force cleanup,
password rotation, and volume deletion are not normal recovery steps.
