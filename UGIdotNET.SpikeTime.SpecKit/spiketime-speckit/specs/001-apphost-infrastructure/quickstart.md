# Quickstart Validation: Application Infrastructure Foundation

This is the validation guide for the planned implementation, not a claim that the commands
work in the current documentation-only tree. Run it after implementation creates the solution,
projects, and tests named in [plan.md](plan.md). Commands use PowerShell from the project root.

## Prerequisites and first setup

- Windows 11 x64, PowerShell 7, .NET SDK `11.0.100` or an allowed servicing patch,
  Aspire CLI `13.6.5`, and a running Docker-compatible Linux-container runtime.
- Access to NuGet, the SQL Server container registry, and Playwright's browser downloads.
  Download dependencies before measuring the five-minute startup target.
- Trust the local ASP.NET Core HTTPS certificate once through the normal development setup.
  Do not bypass certificate validation or commit certificates/private keys.
- No account, identity provider, or manually committed SQL password is required.
  The AppHost retains its generated SQL secret locally.

```powershell
dotnet --list-sdks
aspire --version
aspire doctor --non-interactive
dotnet restore .\SpikeTime.slnx
dotnet build .\SpikeTime.slnx --no-restore
& .\tests\SpikeTime.AcceptanceTests\bin\Debug\net11.0\playwright.ps1 install chromium
```

The first build is a blocking compatibility check for the pinned SDK, Aspire assets, and
test runner. If it fails, stop and report the exact error; do not lower the target framework.
Missing runtime/browser prerequisites must be corrected explicitly, not hidden by skipped tests.
The final README will document secure local configuration and any tooling-specific setup.

## Test-first evidence

During implementation, run the focused test for each new behavior before adding that behavior.
Record an intended assertion failure and its subsequent passing result. Missing packages,
compilation errors, and unavailable test infrastructure do not qualify as the Red stage.

After implementation, run both existing suites:

```powershell
dotnet test .\tests\SpikeTime.UnitTests\SpikeTime.UnitTests.csproj --no-restore
dotnet test .\tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj --no-restore
```

Acceptance tests start their own AppHost through Aspire.Hosting.Testing, discover endpoints,
wait for resources, and dispose test-owned resources. They must not attach to a developer
AppHost. The suite includes real SQL checks, anonymous Chromium checks, and serialized outage,
recovery, persistence, and output-sanitization trials. Both commands must exit successfully.

## Start the development environment

```powershell
$appHost = (Resolve-Path .\src\SpikeTime.AppHost\SpikeTime.AppHost.csproj).Path
aspire start --apphost $appHost --non-interactive
aspire wait sql --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait api --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait web --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire describe --format Table --apphost $appHost --non-interactive
```

For three warm-dependency trials from clean checkouts, measure elapsed time from the startup
invocation until all readiness checks pass. The entire sequence must finish within five
minutes per trial, not five minutes for each individual wait. The automated startup scenario
must enforce one overall five-minute deadline.

The summary must identify `sql`, `spiketime`, `api`, and `web`. Use the portal HTTPS URL
from the summary in a fresh browser session. Expect the product heading and
`Servizio disponibile`, without sign-in or a credential prompt.

Use only the summary view for shareable evidence. Resource-detail/environment output can
contain connection strings; do not dump it, export it into committed files, or paste it into
logs. Keep dashboard access URLs/tokens private.

For optional direct HTTP checks, use the discovered addresses, not fixed ports:

```powershell
$apiUrl = (Read-Host 'API HTTP origin from the resource summary').TrimEnd('/')
$webUrl = (Read-Host 'Portal HTTPS origin from the resource summary').TrimEnd('/')
curl.exe --include "$apiUrl/alive"
curl.exe --include "$apiUrl/health"
curl.exe --include "$webUrl/health"
```

Expect the exact bodies, status codes, and cache headers in
[contracts\availability.openapi.json](contracts\availability.openapi.json).
No user credentials or authorization headers are supplied.

## Demonstrate dependency failure and recovery

Run manual failure injection only against the exact development AppHost you own and intend
to interrupt. Automated acceptance scenarios use a separate fixture instead.

First stop only SQL, leaving the API and portal processes running:

```powershell
aspire resource sql stop --apphost $appHost --non-interactive
aspire wait sql --status down --timeout 120 --apphost $appHost --non-interactive
aspire wait api --status up --timeout 120 --apphost $appHost --non-interactive
aspire wait web --status up --timeout 120 --apphost $appHost --non-interactive
curl.exe --include "$apiUrl/alive"
curl.exe --include "$apiUrl/health"
curl.exe --include "$webUrl/health"
```

Expect API liveness HTTP 200, API/Web readiness HTTP 503, and a freshly loaded portal page
with `Servizio temporaneamente non disponibile. Riprova piu tardi.`. The page itself remains
HTTP 200. No internal dependency names, connection attributes, or exception text may appear.

Restore only that resource and recheck:

```powershell
aspire resource sql start --apphost $appHost --non-interactive
aspire wait sql --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait api --status healthy --timeout 120 --apphost $appHost --non-interactive
aspire wait web --status healthy --timeout 120 --apphost $appHost --non-interactive
```

Refresh the portal; it must show available again without source edits or data deletion.
Repeat the corresponding API-only outage through the acceptance suite: it must distinguish
unreachable API from reachable API with failed SQL in contributor diagnostics, but display
the same generic unavailable message to visitors.

## Persistence, configuration, and privacy evidence

The acceptance suite creates the isolated verification fixture described in
[data-model.md](data-model.md), then proves three ordinary restart cycles and one dependency
failure/recovery preserve its exact values. It retains only its own named volume between
sessions, then performs narrowly scoped cleanup. Application probes do not create or alter
fixture/product records.

Controlled fixtures also exercise missing connection configuration, missing runtime
prerequisites, and an occupied endpoint. Each must produce an actionable error, never a false
ready result. Confirm the application connection actually targets its configured database.

Inspect tracked configuration, browser-visible HTML/traffic, and sanitized success/failure
output. Expect zero connection secrets or raw exception disclosures. Verify SQL and dashboard
network bindings are local; a hidden link alone is not protection.
Acceptance artifacts must report what was checked, without storing the secrets being checked.

## Ordinary shutdown

```powershell
aspire stop --apphost $appHost --non-interactive
```

With session container lifetime, this stops SQL as well as the application processes and
preserves the data volume. Restart through the same AppHost and re-run readiness checks.
Do not change the stored SQL password or remove volumes to make a restart pass.

Force cleanup and volume deletion are not startup, shutdown, or recovery steps. They require
separate explicit approval for exact owned resources and are intentionally absent here.
