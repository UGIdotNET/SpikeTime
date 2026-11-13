# Research: Application Infrastructure Foundation

**Date**: 2026-11-13
**Scope**: Phase 0 decisions for [plan.md](plan.md); no application execution.

## 1. Runtime and dependency baseline

**Decision**: Target every project at `net11.0`; pin SDK `11.0.100` and Aspire `13.6.5`.
Use central package management for ordinary PackageReferences and pin the AppHost SDK
separately. Do not install the obsolete Aspire workload.

**Rationale**: The constitution explicitly fixes .NET 11. Local read-only inspection found
SDK `11.0.100` and Aspire CLI `13.6.5`. Official NuGet metadata confirms the following versions:

| Package | Version |
|---------|---------|
| Aspire.AppHost.Sdk | 13.6.5 |
| Aspire.Hosting.AppHost | 13.6.5 |
| Aspire.Hosting.SqlServer | 13.6.5 |
| Aspire.Hosting.Testing | 13.6.5 |
| Microsoft.Data.SqlClient | 7.0.2 |
| System.Security.Cryptography.Pkcs | 9.0.21 |
| Microsoft.Extensions.ServiceDiscovery | 11.0.0 |
| OpenTelemetry.Extensions.Hosting | 1.21.0 |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.21.0 |
| OpenTelemetry.Instrumentation.AspNetCore | 1.21.0 |
| OpenTelemetry.Instrumentation.Http | 1.21.0 |
| xunit | 2.9.3 |
| xunit.runner.visualstudio | 4.0.1 |
| Microsoft.NET.Test.Sdk | 18.12.0 |
| Microsoft.Playwright | 1.64.1 |

Aspire hosting/testing 13.6.5 metadata includes net8.0/net9.0/net10.0 groups, not a dedicated
net11.0 group. Consumption of compatible earlier-target assets is distinct from an explicit
vendor guarantee for a net11.0 AppHost. No restore/build was run in planning.
The first implementation gate must build AppHost, API, Web, layers, and tests together with
the pinned SDK and packages. Compile the chosen resource APIs; the first tested graph slice
then proves the distributed fixture starts its resources. If this fails, report the exact blocker
and reassess compatible package versions without weakening the constitution.

**Alternatives considered**: .NET 10 violates the requested major version; floating Aspire
versions obscure reproducibility; experimental Project v2 adds no necessary capability.

**Evidence**: NuGet version indexes and per-version nuspecs, for example
[Aspire.Hosting.AppHost](https://api.nuget.org/v3-flatcontainer/aspire.hosting.apphost/index.json),
[Aspire.Hosting.Testing](https://api.nuget.org/v3-flatcontainer/aspire.hosting.testing/index.json),
[SqlClient](https://api.nuget.org/v3-flatcontainer/microsoft.data.sqlclient/index.json),
[service discovery](https://api.nuget.org/v3-flatcontainer/microsoft.extensions.servicediscovery/index.json),
[xUnit](https://api.nuget.org/v3-flatcontainer/xunit/index.json),
[runner](https://api.nuget.org/v3-flatcontainer/xunit.runner.visualstudio/index.json),
[test SDK](https://api.nuget.org/v3-flatcontainer/microsoft.net.test.sdk/index.json),
[Playwright](https://api.nuget.org/v3-flatcontainer/microsoft.playwright/index.json).
OpenTelemetry packages were checked through the same NuGet version-index mechanism.

**Implementation security adjustment**: Microsoft.Data.SqlClient `7.0.2` resolved the
transitive `System.Security.Cryptography.Pkcs` package to vulnerable `9.0.13`. The implementation
pins the compatible patched `9.0.21` version directly in Infrastructure, based on the patched
version listed in [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx)
and [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7).

## 2. AppHost, resource graph, and durable storage

**Decision**: Use a project-based C# AppHost and stable project-resource APIs. Declare SQL
Server, its database, API, and Web. Reference the database only from the API; reference API
only from Web. API waits for the database; Web starts independently and reports unavailable
until its dependencies can serve requests.

Use SQL Server `2022-latest` explicitly, a data volume, and session container lifetime.
This stops the SQL process during ordinary AppHost shutdown while preserving its volume.
Use AppHost-derived volume naming for development; run-specific volumes for tests.

**Rationale**: `WithReference` supplies configuration; readiness dependencies are separate.
Waiting for API health before starting Web would prevent the required unavailable page.
A persistent container lifetime is unnecessary for the five-minute warm-start target and
would intentionally leave SQL running after ordinary shutdown. A volume, not container
lifetime alone, provides durability.

The explicit image tag is mutable within the 2022 line; this is a reproducible major-version
baseline, not a bit-identical image guarantee. Capture the resolved digest in acceptance
evidence. If stricter reproducibility becomes necessary, adopt a verified digest separately.

**Alternatives considered**: Globally fixed volume names collide across checkouts. Bind mounts
add host-specific permissions. A preview database image and additional caches/brokers
are unnecessary. Persistent SQL container lifetime trades simpler shutdown for startup speed.

**Evidence**:
[SQL Server hosting](https://aspire.dev/integrations/databases/sql-server/sql-server-host/),
[resource lifetimes](https://aspire.dev/app-host/resource-lifetimes/),
[Aspire 13.6.5 SQL image defaults](https://github.com/microsoft/aspire/blob/v13.6.5/src/Aspire.Hosting.SqlServer/SqlServerContainerImageTags.cs).

## 3. Frontend rendering and service communication

**Decision**: Use a Blazor Web App with static SSR and a typed server-side HTTP client.
Reloading the page performs a fresh availability check. Do not add a WebAssembly client
project, persistent browser circuit, automatic polling, or cross-origin setup.

**Rationale**: One initial status page needs no interactive render mode. HTTP keeps frontend
and backend separate, while server-side discovery keeps connection configuration out of
browser payloads. Later feature specifications may add interactivity without replacing Blazor.

**Alternatives considered**: Interactive Server adds a circuit without a present interaction;
WebAssembly adds a second runtime and browser-side service-address concerns.

**Evidence**:
[Blazor render modes](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-11.0),
[HTTP client factory](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/http-requests?view=aspnetcore-11.0).

## 4. Safe readiness and dependency diagnostics

**Decision**: Separate `/alive` from `/health`; implement readiness through one Application
use case and a SqlClient Infrastructure probe executing `SELECT 1` in the configured database.
Use a two-second overall database budget and three-second HTTP budget, with no retries.
Map storage and backend failures to generic HTTP 503 responses. Keep the initial page HTTP
200 so it can explain unavailability without exposing internals.

**Rationale**: The accepted clarification requires storage-aware public availability.
Opening the configured database and executing a scalar query proves more than process
liveness or a successful connection to the server's default database.
Custom bounded probing makes error sanitization explicit and avoids exposing framework
health-report exceptions, descriptions, or automatic database logging.

**Alternatives considered**: Aspire.Microsoft.Data.SqlClient `13.6.5` exists and supplies
registration/health checks, but adds an unnecessary second path for this single probe.
Direct SqlClient plus the required application abstraction is smaller and keeps SQL in
Infrastructure. Do not introduce EF Core or migrations without a product data model.

Treat expected SQL errors as explicit unavailability and log only logical dependency,
category, and optional numeric code. Do not log raw exceptions or embed them in a health
report. Propagate caller cancellation; bound internal timeouts independently.
Unexpected exceptions receive generic server errors and sanitized diagnostics.
Suppress the exception handler's default raw-exception diagnostics and replace them with a
sanitized event; changing the HTTP body alone is insufficient.

The HTTP contract uses OpenAPI JSON so its syntax and internal references can be checked with
existing standard-library tooling without introducing a YAML parser dependency.

**Evidence**:
[SQL Server client integration](https://aspire.dev/integrations/databases/sql-server/sql-server-connect/),
[ASP.NET Core health checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-11.0).

## 5. Lifecycle, diagnostics, and test ownership

**Decision**: Document exact-target Aspire CLI start/wait/describe/resource/stop operations.
Use Aspire.Hosting.Testing for real processes and SQL containers, with endpoint discovery
and bounded resource-health waits. Use Playwright for anonymous HTML behavior.

Keep test resource names/volumes isolated by run, serialize failure injection, and retain only
the persistence fixture's own volume across its harness sessions. Dispose test-owned resources
and explicitly clean only the resolved test-owned volume after evidence collection.

**Rationale**: An in-memory store cannot prove SQL connectivity or persistence. A running
developer AppHost must not be used as a destructive test fixture in a shared environment.
`aspire describe` can expose embedded connection strings in resource detail; its redaction
is not a substitute for safe logging. Use the summary view, not captured environment dumps.

Ordinary `aspire stop` is the documented shutdown. Do not use force/volume-removal options
for shutdown or recovery; they require separate explicit destructive-action approval.
During an outage, wait for a live process (`--status up`), not impossible healthy readiness,
before testing its unavailable response.

**Alternatives considered**: Manual fixed-port launch scripts are brittle; mocks alone cannot
prove distributed behavior; repeatedly restarting the whole environment conceals failures.

**Evidence**:
[start](https://aspire.dev/reference/cli/commands/aspire-start/),
[wait](https://aspire.dev/reference/cli/commands/aspire-wait/),
[describe](https://aspire.dev/reference/cli/commands/aspire-describe/),
[resource](https://aspire.dev/reference/cli/commands/aspire-resource/),
[stop](https://aspire.dev/reference/cli/commands/aspire-stop/),
[distributed testing](https://aspire.dev/testing/write-your-first-test/),
[Playwright .NET](https://playwright.dev/dotnet/docs/intro).

## Research disposition

The planning coordinator accepts the bounded research findings into this plan on 2026-11-13.
All design choices are resolved; dependency compilation and runtime assertions are explicit
implementation gates, not completed validations. No separate issue, PR, application change,
or tool installation is warranted during this planning-only command.
