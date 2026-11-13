# Runtime and Portal Contracts

**Scope**: [plan.md](..\plan.md), resource configuration and observable behavior.

## Resource identity and ownership

| Resource | Kind | Configuration/reference | Startup dependency |
|----------|------|-------------------------|--------------------|
| `sql` | SQL Server 2022 container | Secret parameter `sql-password`; named data volume | Container runtime |
| `spiketime` | Database in `sql` | Logical connection-string resource | Parent SQL resource |
| `api` | ASP.NET Core Minimal API | Reference to `spiketime`; HTTP endpoint named `http` | Database readiness |
| `web` | Blazor Web App | Reference to `api`; portal HTTPS endpoint | No API/database process-start gate |

Only these three runnable services and the database resource are required. The dashboard
is a local developer tool, not a product service or public route.

`sql` uses session lifetime. Ordinary shutdown stops application services and the SQL
container, but preserves the named volume. Starting the same checkout reattaches that volume
using the same credential. A clean checkout has its own resource ownership and must not
attach to another checkout's volume.

## Configuration boundary

| Consumer | Key or logical address | Source | Missing/invalid behavior |
|----------|------------------------|--------|--------------------------|
| API | `ConnectionStrings:spiketime` | AppHost database reference | Fail startup; identify key and configuration action without its value |
| Web | Service `api`, endpoint `http` | AppHost service reference | Fail for absent discovery configuration; actual connection failures become unavailable |
| Web | `http://api` | Typed client plus service discovery | Never replace with a committed physical host/port |
| AppHost | Secret parameter `sql-password` | Generated local secret-store value | Keep persistent value; never commit or print it |
| Test AppHost | `Infrastructure:TestRunId` | In-memory harness configuration | Reject invalid identity before allocating resources |

Environment equivalents include `ConnectionStrings__spiketime` and
`services__api__http__0`; the AppHost supplies them. The portal must not receive the database
connection string. There are no authentication settings, tokens, roles, or identity services
for application users.

Initial development setup can use the generated SQL password without manual entry.
Test fixtures override credentials in memory, retain them for their own persistence trial,
and must not overwrite developer secrets. Document credential mismatch as a configuration
problem; deleting storage is not the normal repair path.

## HTTP behavior

See [availability.openapi.json](availability.openapi.json) for schemas and status codes.

- Both processes expose anonymous `/alive` and `/health` in Development as well as other
  environments. No endpoint reports detailed health entries, exception messages, or settings.
- API `/health` opens `spiketime` and executes a scalar read. Failure opening that configured
  catalog is unavailable even if the SQL server itself accepts connections.
- Web `/health` performs an HTTP call to API `/health`. HTTP 200 with `status=available`
  is the only success; other status codes, malformed JSON, unexpected fields/values, connection
  failures, and the request timeout produce HTTP 503 with the generic unavailable body.
- An API SQL outage must leave `/alive` HTTP 200 while `/health` returns HTTP 503, provided
  the API process is still running. This distinguishes failure from process unreachability.
- Overall probe timeouts are two seconds for SQL and three seconds for Web's HTTP call.
  Include connection opening, query execution, and response reading in the respective budgets.
- Caller-request cancellation propagates; it is not logged as an internal storage timeout.
- Status responses are not cached. Expected dependency failures are explicit 503 results;
  unexpected application errors are sanitized 500 results.

## Anonymous initial page

`GET /` on Web returns HTTP 200 and an HTML page identifying `spiketime-speckit`, with
one main heading and an accessible status region. It never redirects to sign-in.

The page performs one server-side availability check before displaying the result:

| Condition | Visitor-visible text |
|-----------|----------------------|
| API readiness succeeds | `Servizio disponibile` |
| API unreachable, unhealthy, invalid, or timed out | `Servizio temporaneamente non disponibile. Riprova piu tardi.` |

Use semantic markup such as a `role="status"` region, readable text independent of color,
and Italian document language. Do not add a spinner requiring interactive rendering or a
live-polling promise. A browser refresh performs a new check and reflects recovery.

Do not expose database names, server addresses, exception text, diagnostics, or dashboard links.
Render normal text through Blazor encoding. There are no proposal inputs or user-submitted
content in this feature.

## Diagnostics and failure handling

- Contributor events identify resource/logical dependency, category, event identifier, and
  corrective action where applicable. SQL failures may include numeric error codes.
- Never pass raw SQL exceptions, connection strings, secret values, or private response bodies
  to logs, HTTP errors, telemetry tags, or trace events. This applies to failure paths too.
  Suppress raw framework exception-handler diagnostics and emit sanitized replacement events.
- Missing prerequisites and occupied endpoints must be actionable in startup output.
  Do not convert a startup failure into a healthy resource or suppress the error.
- Read-only Aspire resource-state summaries provide startup/waiting/unhealthy information.
  Detailed environment dumps are not captured as validation evidence.
- Service discovery, HTTP/ASP.NET Core telemetry, and local OTLP export are sufficient.
  SQL statement/exception instrumentation and automatic probe retries are deliberately absent.
- Local SQL/dashboard access is limited to the contributor machine; application access does
  not grant a route or proxy to either. Verify binding scope, not just absence of page links.

## Test ownership and acceptance boundaries

The distributed harness creates unique resource ownership per run and gets URLs from the
running application. It must not enumerate unrelated containers and select one by a generic
name. Outage injection operates only on fixture-owned `api` or `sql` resources.

Persistence fixtures retain one isolated named volume, credential, and test database across
their own sessions. Cleanup targets only their resolved resource identifiers. No automatic
global cleanup, developer AppHost shutdown, or destructive reset is part of recovery.

Missing-value, endpoint-conflict, and dependency-failure scenarios are exercised by controlled
fixtures. A failed runtime prerequisite makes the distributed suite fail explicitly with an
actionable message; it must not silently skip required SQL/browser coverage.
