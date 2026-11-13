# Implementation Plan: Application Infrastructure Foundation

**Branch**: `main` (actual Git branch; unchanged) | **Date**: 2026-11-13
**Spec**: [spec.md](spec.md)
**Feature identifier**: `001-apphost-infrastructure` (reported as `BRANCH` by Spec Kit)

**Input**: Feature specification from `specs\001-apphost-infrastructure\spec.md`.

## Summary

Design a .NET 11 solution with a C# Aspire AppHost orchestrating a Blazor portal, a Minimal
API service, and SQL Server. Use static server-side rendering for the initial page and a
server-side HTTP client for the portal-to-API connection. The API checks its actual database
with a read-only query. Both portal and API report unavailable when storage fails, as
clarified in the spec. The portal process starts independently so its unavailable page can
still be displayed during backend startup or failure.

This command produces design artifacts only. No application projects, dependencies, tests,
or services are created or run. Implementation follows task generation.

## Technical Context

**Language/Version**: C# with the .NET 11 SDK default language version; all solution projects
target `net11.0`. Pin SDK `11.0.100` with patch-only roll-forward.

**Primary Dependencies**: ASP.NET Core 11 shared framework; Blazor Web App static SSR;
Aspire AppHost SDK, Hosting.AppHost, Hosting.SqlServer, and Hosting.Testing `13.6.5`;
Microsoft.Data.SqlClient `7.0.2`; ServiceDefaults with service discovery and OpenTelemetry.
Exact package versions and evidence appear in [research.md](research.md).

**Storage**: SQL Server 2022 Linux container, explicit tag `2022-latest`, checkout-scoped
named data volume, logical database `spiketime`. No product schema, ORM, migration,
repository, or proposal seed data.

**Testing**: xUnit `2.9.3`, xunit.runner.visualstudio `4.0.1`, Microsoft.NET.Test.Sdk
`18.12.0`; Aspire.Hosting.Testing `13.6.5` for real distributed integration tests;
Microsoft.Playwright `1.64.1` with Chromium and fresh contexts for anonymous browser tests.
Use the Playwright library directly rather than another test-framework adapter.

**Target Platform**: Windows 11 x64, PowerShell 7, and a Docker-compatible Linux-container
runtime. SQL Server requires an x86-64 container host. Other host platforms are not part
of this feature's acceptance matrix.

**Project Type**: Public web application, separate frontend/backend, layered backend,
orchestration project, shared hosting defaults.

**Performance Goals**: Warm-dependency startup within five minutes in three trials;
two-second overall SQL probe budget and three-second overall portal-to-API request budget.
No automatic probe retries; no production throughput or availability SLA.

**Constraints**: No application authentication; no secret exposure; normal shutdown preserves
data; probes are read-only; a running process is not proof of readiness. Apply generic public
errors in Development too, without developer exception pages.

**Scale/Scope**: One contributor's local environment, one initial page, three runnable
services, and one logical database resource. Proposal workflows and deployment are excluded.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle or gate | Before research | Post-design evidence |
|-------------------|-----------------|----------------------|
| I. Test-first | PASS: Red-Green-Refactor required | Tests precede each behavioral slice; compilation failures do not count as Red |
| II. Layer boundaries | PASS: distinct projects/layers required | Reference directions below; SQL only in Infrastructure; Web consumes HTTP only |
| III. Public without authentication | PASS: no identity/login feature | Anonymous `/`, `/health`, `/alive`; management remains local |
| IV. Required stack | PASS: no substitutions proposed | `net11.0`, Blazor, Minimal API, actual SQL Server |
| V. Aspire orchestration | PASS: one AppHost owns graph | References, startup dependencies, service discovery, persistent volume |
| Integration and contracts | PASS: actual storage required | HTTP/runtime contracts, distributed outage/recovery/persistence checks |
| Governance and scope | PASS: design artifacts only | No product/source/test/deployment/constitution edits |

Post-design result: PASS; no constitutional exceptions. These are design-compliance results,
not claims that runtime validation has passed.

Aspire 13.6.5 provides earlier-target compatible assets rather than a dedicated `net11.0`
asset. The first implementation gate is restoring and compiling the actual net11.0 solution,
including AppHost and test harness. Failure blocks further implementation; never silently
downgrade .NET or switch to experimental resource APIs. This is a dependency verification
gate, not an unresolved product decision.

## Project Structure

### Documentation (this feature)

```text
specs\001-apphost-infrastructure\
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts\
|   |-- availability.openapi.json
|   `-- runtime.md
`-- checklists\
    `-- requirements.md
```

`tasks.md` is produced later by `/speckit-tasks`, not by this command.

### Source Code (repository root)

Planned paths are relative to this Spec Kit project, not its parent Git repository.
None of these application files exists yet.

```text
SpikeTime.slnx
global.json
Directory.Packages.props
README.md
src\
|-- SpikeTime.AppHost\
|-- SpikeTime.ServiceDefaults\
|-- SpikeTime.Web\
|   |-- Components\Pages\
|   `-- Services\
|-- SpikeTime.Api\
|   `-- Endpoints\
|-- SpikeTime.Application\
|   `-- Availability\
|-- SpikeTime.Domain\
`-- SpikeTime.Infrastructure\
    `-- Availability\
tests\
|-- SpikeTime.UnitTests\
`-- SpikeTime.AcceptanceTests\
    |-- Fixtures\
    |-- Connectivity\
    `-- Browser\
```

**Structure Decision**: Api references Application, Infrastructure for composition, and
ServiceDefaults. Infrastructure references Application and Domain; Application references
Domain. Web references ServiceDefaults only, not backend implementation projects or SQL
packages. AppHost references runnable projects for metadata. Acceptance tests reference
AppHost and communicate with applications through HTTP.

Domain establishes the inward layer but contains no invented proposal entities or operational
pseudo-domain. Availability abstractions belong to Application; SQL belongs to Infrastructure.
No shared DTO project, mediator, repository, or general-purpose result framework is necessary.

## Implementation Design

### Resource graph and configuration

- `sql`: `AddSqlServer`, explicit image tag, session container lifetime, and `WithDataVolume`.
  Retain AppHost-derived checkout-scoped naming instead of a globally fixed volume name.
- `spiketime`: `AddDatabase` under `sql`; resource/connection-string name `spiketime`.
- `api`: stable `AddProject`, `WithReference(spiketime)`, `WaitFor(spiketime)`, and
  `WithHttpHealthCheck` for `/health`.
- `web`: stable `AddProject`, `WithReference(api)`, and `/health` HTTP checking. Do not
  gate its process start on API or database health.
- Use a local API endpoint named `http` and logical client base address `http://api`
  through service discovery. Visitors use the discovered portal HTTPS endpoint.
- Generate and retain the SQL password through the AppHost secret parameter store.
  Do not rotate credentials while retaining an initialized volume without a separate migration.
- SQL and dashboard bindings remain local and are verified during acceptance. Neither is
  exposed through application routes.

### Availability, errors, and telemetry

Minimal API `/health` delegates to an Application availability use case consuming
`IStorageAvailabilityProbe`. Its Infrastructure implementation opens the configured database
with Microsoft.Data.SqlClient and executes `SELECT 1` within two seconds overall.
Do not register another SQL health check that bypasses this sanitized path.
Missing configuration fails startup with the key and corrective action, never its value.

The portal page and its `/health` share the same HTTP availability client. A valid successful
response alone means available. Connection errors, non-success responses, malformed bodies,
and the three-second request timeout mean unavailable. Propagate caller cancellation rather
than misclassify it. Every explicit check is fresh; no cached healthy result may hide failure.

Expose only [the HTTP contract](contracts\availability.openapi.json). Liveness `/alive`
does not contact dependencies. Expected failures generate sanitized structured events naming
the logical dependency and category; SQL events may contain numeric error codes, never raw
messages, exception objects, connection strings, SQL connection attributes, or user secrets.
Unexpected failures use the generic error path, not a success-shaped fallback.
Configure the exception handler to suppress framework diagnostics containing raw exceptions
and emit a sanitized replacement event; a generic response alone does not protect logs.

ServiceDefaults supplies service discovery, ASP.NET Core/HTTP telemetry, and OTLP export
to the local dashboard. Do not enable SQL statement/exception tracing or global probe
retry policies. Contributor diagnostics distinguish storage failure from API unreachability;
visitor responses stay generic.

### Test-first slices and acceptance evidence

1. Establish compilable scaffolding and pinned dependencies only; verify net11.0 compatibility.
   Remove unrelated template demo routes and weather data.
2. Write failing graph/configuration tests, then implement the graph and safe configuration.
   Verify references, persistent storage, local bindings, and missing-value diagnostics.
3. Write failing use-case and HTTP contract tests, then implement the SQL probe, liveness,
   readiness, bounded cancellation, and sanitized failures.
4. Write failing frontend-client and anonymous browser scenarios, then implement the page
   and unavailable presentation. Use semantic selectors and discovered URLs, never fixed ports.
5. Add outage, recovery, persistence, and output-redaction regressions before implementing
   any missing behavior. Record intended assertion failures followed by passing results.

Use one distributed fixture for normal connectivity/browser checks. Serialize outage scenarios
within their test-owned environment. Test volumes/databases are run-specific. Persistence
tests reuse their own volume across harness sessions, then perform targeted cleanup.
Never stop or remove a developer's AppHost, container, or volume. No tests for empty Domain
scaffolding are needed.

| Requirement coverage | Planned validation |
|----------------------|--------------------|
| FR-001, FR-002, FR-011; SC-001 | Three clean-checkout startup trials with cached dependencies; no per-service source edits |
| FR-003, FR-009; SC-002 | Actual configured-database probe, graph checks, no product writes |
| FR-004, FR-005; SC-003 | Anonymous contracts/page; API outage; SQL outage with API live; recovery |
| FR-006, FR-007; SC-004 | Missing value, endpoint conflict, dependency failure, actionable sanitized diagnostics |
| FR-008, FR-012; SC-005 | Three normal restarts and failure/recovery retain isolated fixture data |
| FR-010; SC-006 | Tracked-file/output inspection, local bindings, HTTP/browser secret-redaction assertions |

See [quickstart.md](quickstart.md) for executable validation commands after implementation.

## Complexity Tracking

No constitutional violations or extra complexity exceptions are requested.
