---
description: "Executable test-first tasks for the application infrastructure foundation"
---

# Tasks: Application Infrastructure Foundation

**Input**: Design documents from `specs\001-apphost-infrastructure\`.
**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md),
[data-model.md](data-model.md), [runtime contract](contracts\runtime.md),
[HTTP contract](contracts\availability.openapi.json), and [quickstart.md](quickstart.md).
**Tests**: Mandatory under Constitution I and the feature specification's test-first assumption.
**Organization**: Shared setup/foundation, then US1 (P1), US2 (P2), US3 (P3), then polish.

## Format: `[ID] [P?] [Story] Description`

- Every task has an unchecked marker, sequential ID, concrete file path, and a story label
  only when it belongs to a user-story phase.
- `[P]` means independent files and no dependency within the specified execution batch;
  it does not authorize parallel mutation of shared resources.
- A test-writing task may add only nonfunctional signatures needed for compilation.
  Observe an intended assertion failure before implementing new behavior. Missing packages,
  compilation errors, and a broken test environment do not count as Red.
- Regression safeguards for behavior already delivered by an earlier slice may start green.
  Do not disable existing protections or manufacture regressions to force a failing test.
- Add `Story=US1`, `Story=US2`, or `Story=US3` xUnit traits to story tests so the documented
  checkpoints can run focused selections. Record Red/Green evidence in ignored `TestResults\`
  output or session artifacts, without storing credentials or raw sensitive diagnostics.

## Path Conventions

All paths are relative to the Spec Kit project root, not the parent Git repository.
Application code belongs in `src\`, tests in `tests\`, and contributor instructions in
`README.md`. Do not add product data, authentication, deployment artifacts, an ORM, or
proposal workflows. `SpikeTime.Domain` remains an empty inward layer until business rules exist.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Create compilable, nonfunctional scaffolding and prove the dependency baseline.

- [X] T001 Create `global.json` pinned to SDK `11.0.100` with patch-only roll-forward, `SpikeTime.slnx`, and `net11.0` project shells under `src\SpikeTime.AppHost\`, `src\SpikeTime.ServiceDefaults\`, `src\SpikeTime.Web\`, `src\SpikeTime.Api\`, `src\SpikeTime.Application\`, `src\SpikeTime.Domain\`, and `src\SpikeTime.Infrastructure\`; add `.gitignore` entries for build/test output and local secrets, and omit template demo behavior.
- [X] T002 Pin the exact versions from `specs\001-apphost-infrastructure\research.md` in `Directory.Packages.props` and `src\SpikeTime.AppHost\SpikeTime.AppHost.csproj`; wire Api to Application/Infrastructure/ServiceDefaults, Infrastructure to Application/Domain, Application to Domain, Web to ServiceDefaults only, and AppHost to runnable projects through their `.csproj` files, without frontend SQL or backend implementation dependencies.
- [X] T003 Create `tests\SpikeTime.UnitTests\SpikeTime.UnitTests.csproj` and `tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj` with the planned xUnit/VSTest packages, Aspire.Hosting.Testing and Playwright where appropriate; add them to `SpikeTime.slnx`, establish test collection ownership, and remove sample tests rather than count trivial template assertions as coverage.
- [X] T004 Restore and build `SpikeTime.slnx` with the pinned SDK to verify AppHost, application, layer, and test-package compatibility with `net11.0`; resolve real compilation/package conflicts before continuing and report a blocker instead of downgrading .NET or adopting experimental Project v2 APIs. `dotnet restore` and `dotnet build --no-restore` pass with SDK `11.0.100`; pinned the vulnerable transitive `System.Security.Cryptography.Pkcs` to patched `9.0.21`. NU1507 remains because the environment's NuGet configuration defines multiple sources.

**Checkpoint**: The whole solution compiles; no feature behavior or passing behavioral tests
are claimed. Missing tools/packages must be surfaced, not silently installed or skipped.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Provide shared test ownership, safe hosting, and the basic resource graph.

**CRITICAL**: All user stories depend on this phase. Resources may start at its checkpoint,
but full application readiness is not delivered until US1.

- [X] T005 [P] Implement `tests\SpikeTime.AcceptanceTests\Fixtures\DistributedAppFixture.cs` with Aspire.Hosting.Testing, unique in-memory run identity/credentials, discovered endpoints, bounded startup/disposal and resource commands, separate process-up versus healthy waits, and explicit failures for unavailable prerequisites; never attach to or clean up developer resources. The fixture retains its test-owned AppHost across restart cycles, scopes commands to its API/SQL resources, and uses dynamically discovered HTTP endpoints.
- [X] T006 [P] Implement `tests\SpikeTime.AcceptanceTests\Fixtures\SanitizedOutputCapture.cs` to inspect process logs, responses, and telemetry in memory and persist only sanitized findings; failed assertions must not print sentinel secrets or raw captured output, and fixture cleanup must use only resolved test-owned identifiers. A focused sentinel test passes without retaining captured payloads.
- [X] T007 [P] Write and run failing shared-hosting tests in `tests\SpikeTime.UnitTests\HostingDefaultsTests.cs` and resource-model tests in `tests\SpikeTime.AcceptanceTests\Fixtures\ResourceGraphTests.cs`: assert safe generic error handling in Development, discovery/telemetry registration without probe retries, SQL/database/API/Web references, session lifetime and durable volume, API-only database waiting, and test identity validation with the exact constraint "Lowercase letters/digits/hyphens, 1-32 characters; absent during normal development". The initial intended failures were observed for retries, missing exception handling, empty graph and unvalidated test identity; all pass after their implementations.
- [X] T008 Implement `src\SpikeTime.ServiceDefaults\Extensions.cs` and `src\SpikeTime.ServiceDefaults\SanitizedExceptionHandler.cs` to satisfy T007: register discovery and ASP.NET Core/HTTP OTLP telemetry, disable raw framework exception diagnostics in favor of sanitized events, and return the contract's generic 500 response without developer exception pages, SQL tracing, authentication, or automatic probe retries. The focused hosting tests pass.
- [X] T009 Implement the basic graph in `src\SpikeTime.AppHost\AppHost.cs` and shared-host composition in `src\SpikeTime.Api\Program.cs` and `src\SpikeTime.Web\Program.cs`: declare `sql`, `spiketime`, `api`, and `web`, SQL tag `2022-latest`, session lifetime, checkout-scoped volume, database-to-API and API-to-Web references, API waiting for the database but no Web readiness gate; enforce test identity validation and isolated test names, keep SQL/dashboard bindings local, and honor credential constraints "Generated/persisted by the AppHost secret store; never a model field or browser value" and "Stable across normal restart; credential must remain consistent with initialized storage". Resource-model tests pass without starting containers.

**Checkpoint**: T007 passes. Test fixtures can inspect the graph and start real SQL/API/Web
processes without expecting nonexistent status routes to be healthy. Normal test code waits
for health; tests establishing Red for missing endpoints wait only for process startup and
assert the actual HTTP result. No guessed ports or fixed global volume names are permitted.

---

## Phase 3: User Story 1 - Start a Complete Development Environment (Priority: P1) - MVP

**Goal**: Start all three services through one entry point and prove the complete, read-only
Web-to-API-to-SQL readiness chain with restart-safe storage.

**Independent Test**: From a clean checkout with cached dependencies and prerequisites,
start the AppHost, obtain successful API/Web readiness through actual SQL Server, and verify
the same isolated data survives ordinary shutdown/restart. Three warm clean-checkout trials
must each reach readiness within five minutes.

### Tests for User Story 1

- [X] T010 [P] [US1] Write and run failing startup/readiness tests in `tests\SpikeTime.AcceptanceTests\Connectivity\StartupTests.cs` using the foundational graph: distinguish process-up from healthy, verify injected discovery/configuration without printing values, and enforce one five-minute overall readiness deadline; the initial Red must identify missing readiness behavior, not a missing runtime. Startup/readiness now passes with a shared five-minute deadline and endpoint/configuration checks that never print connection strings.
- [X] T011 [P] [US1] Write and run failing use-case tests in `tests\SpikeTime.UnitTests\AvailabilityUseCaseTests.cs` for successful configured-store probing, unavailable outcomes, optional numeric SQL diagnostics, and propagation of caller cancellation without business records or SQL implementation dependencies.
- [X] T012 [P] [US1] Write and run failing HTTP-client tests in `tests\SpikeTime.UnitTests\ApiAvailabilityClientTests.cs`: only HTTP 200 with the exact available schema succeeds; non-success, malformed/extra fields, wrong values, connection failures, and the three-second overall request timeout return unavailable; assert no retries, no cached success, and propagated caller cancellation.
- [X] T013 [P] [US1] Write and run failing anonymous status-contract tests in `tests\SpikeTime.AcceptanceTests\Connectivity\StatusContractTests.cs` against started processes and `specs\001-apphost-infrastructure\contracts\availability.openapi.json`: require exactly one required string `status`, `available` for 200 readiness, `unavailable` for 503, `alive` for 200 liveness, no extra fields, and `Cache-Control: no-store`; verify a missing configured catalog is unhealthy even when the SQL server accepts connections, and reuse T007 for sanitized 500 handling. API/Web liveness and readiness match the contract; the missing-catalog probe returns unavailable while a direct read from SQL `master` succeeds.
- [X] T014 [P] [US1] Add `tests\SpikeTime.AcceptanceTests\Fixtures\PersistenceFixture.cs` and `tests\SpikeTime.AcceptanceTests\Connectivity\PersistenceTests.cs` with test-owned `verification.PersistenceProbe` data using constraints "Nonempty UUID, primary key" for ProbeId and "Nonempty generated text, at most 128 characters" for Payload; cover three ordinary restart cycles and prove readiness checks never modify fixture records, retaining one run-specific volume/credential across sessions and cleaning only owned resources. Three ordinary AppHost restart cycles preserve the exact payload and readiness leaves it unchanged; cleanup targets only the run-specific test volume.

### Implementation for User Story 1

- [X] T015 [P] [US1] Define `src\SpikeTime.Application\Availability\AvailabilityResult.cs`, `src\SpikeTime.Application\Availability\IStorageAvailabilityProbe.cs`, and `src\SpikeTime.Application\Availability\CheckAvailability.cs`; enforce Availability values `available`, `unavailable`, failure category "Absent on success; `storage_unreachable`, `storage_rejected`, `storage_timeout` on expected failure", and SQL error number "Optional integer on SQL failure", without serializing these internal diagnostic fields wholesale.
- [X] T016 [US1] Implement `src\SpikeTime.Infrastructure\Availability\SqlStorageAvailabilityProbe.cs` and `src\SpikeTime.Infrastructure\DependencyInjection.cs` using Microsoft.Data.SqlClient, the configuration constraint "Required nonempty SQL connection configuration; validate without echoing its value", configured-catalog connection plus `SELECT 1`, a two-second overall open/query budget, typed expected failures, numeric-only SQL diagnostics, caller cancellation, and no data writes or second competing health-check path. The probe maps expected SQL failures to sanitized categories, logs only numeric codes, propagates caller cancellation, and acceptance tests cover missing configuration/catalog behavior.
- [X] T017 [US1] Implement `src\SpikeTime.Api\Endpoints\StatusEndpoints.cs` and register it in `src\SpikeTime.Api\Program.cs`; delegate `/health` to the Application use case, keep `/alive` independent of storage, validate required startup configuration with key-only actionable errors, and produce anonymous contract responses with no cached success or diagnostic detail. `/health` and `/alive` are anonymous, uncached contract endpoints; missing configuration fails startup with the key and an action, never its value.
- [X] T018 [P] [US1] Implement `src\SpikeTime.Web\Services\ApiAvailabilityClient.cs` and its registration in `src\SpikeTime.Web\Program.cs` using the logical `http://api` address and injected `http` endpoint, fail clearly for absent discovery configuration, and satisfy T012's strict schema, three-second budget, cancellation, no-retry, no-cache, and sanitized-unavailable behavior.
- [X] T019 [US1] Implement `src\SpikeTime.Web\Endpoints\StatusEndpoints.cs` and register it in `src\SpikeTime.Web\Program.cs`, reusing the HTTP availability client for `/health` and dependency-free `/alive`; ensure API-reachable-but-storage-unavailable yields Web 503, not healthy. `/health` delegates to the fresh API HTTP check and `/alive` never contacts dependencies.
- [X] T020 [US1] Attach API/Web `/health` HTTP checks in `src\SpikeTime.AppHost\AppHost.cs` and extend `tests\SpikeTime.AcceptanceTests\Fixtures\ResourceGraphTests.cs` with a failing assertion before that registration; preserve the tested basic graph and independent Web process start while making Aspire health reflect the real readiness chain. Graph tests verify each runnable app has its HTTP health-check annotation, while Web has no API/database wait gate.
- [ ] T021 [US1] Run the US1 selections in `tests\SpikeTime.UnitTests\SpikeTime.UnitTests.csproj` and `tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj`, including three warm clean-checkout startup trials and three isolated ordinary restart cycles; record timings, intended Red/Green outcomes and retained-value checks in ignored `TestResults\`, and do not mark complete when suitable checkouts or required runtime dependencies are unavailable. Unit tests (16) and acceptance tests (23) pass, including one complete readiness trial and three isolated restart cycles. The three warm clean-checkout startup trials were not run because no additional clean checkouts were available; this validation task remains incomplete.
- [X] T022 [US1] Write the startup/configuration/shutdown section of `README.md` from `specs\001-apphost-infrastructure\quickstart.md`: prerequisites, secure generated-secret setup, exact AppHost path, start/wait/summary commands, stable SQL credentials/volume, and normal non-destructive stop without per-service source edits. README documents prerequisites, AppHost commands, retained local credentials/volume, safe output handling, and ordinary shutdown.

**Checkpoint**: US1 is demonstrable as the infrastructure MVP through readiness endpoints.
The anonymous product heading/status page is deliberately deferred to US2, not required to
prove the developer-facing connection chain.

---

## Phase 4: User Story 2 - Open the Public Portal Foundation (Priority: P2)

**Goal**: Display an identifiable anonymous initial page with accurate, generic availability.

**Independent Test**: In a fresh browser context, open `/` without credentials and verify the
product heading/status region. With API down or SQL down while API remains live, the page
stays HTTP 200 with the unavailable message; refresh after recovery shows available.

### Tests for User Story 2

- [ ] T023 [US2] Implement `tests\SpikeTime.AcceptanceTests\Fixtures\BrowserFixture.cs` with Playwright Chromium, fresh credential-free contexts, endpoint URLs from the distributed fixture, and explicit missing-browser errors; share only the owned application fixture and dispose browser resources deterministically.
- [ ] T024 [P] [US2] Write and run failing page tests in `tests\SpikeTime.AcceptanceTests\Browser\PortalPageTests.cs` for product heading `spiketime-speckit`, Italian document language, accessible `role="status"`, exact runtime-contract messages, HTTP 200 during API/SQL failure, and fresh available status after recovery, using semantic selectors and test-owned resource controls.
- [ ] T025 [P] [US2] Establish browser privacy regression coverage in `tests\SpikeTime.AcceptanceTests\Browser\PortalPrivacyTests.cs`: no account/login/credential prompt or authentication redirect, no database configuration or dashboard/management details in HTML/traffic, and no raw failure details; inspect secrets only in memory through safe assertions and preserve already-green foundational protections.

### Implementation for User Story 2

- [ ] T026 [US2] Implement `src\SpikeTime.Web\Components\Pages\Home.razor` and `src\SpikeTime.Web\Components\App.razor` with static SSR, the shared server-side availability client, one main heading, Italian language, and status text `Servizio disponibile` or `Servizio temporaneamente non disponibile. Riprova piu tardi.`; render safely without authentication, interactivity/polling promises, dependency details, or backend business logic.
- [ ] T027 [US2] Run US2 browser tests and the impacted US1 HTTP/client tests through `tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj` and `tests\SpikeTime.UnitTests\SpikeTime.UnitTests.csproj`; verify an unavailable database cannot be masked by a responding API and inspect the same page after recovery without source changes.
- [ ] T028 [US2] Update `README.md` with the discovered portal HTTPS entry point, anonymous expected experience, both generic status messages, refresh-based recovery behavior, and the boundary that proposal forms/submission and production hosting remain outside this feature.

**Checkpoint**: US2 independently demonstrates the public experience using the completed
US1 infrastructure; an infrastructure test failure must not be reported as a successful page test.

---

## Phase 5: User Story 3 - Diagnose and Recover from Environment Failures (Priority: P3)

**Goal**: Make missing prerequisites/configuration and failed dependencies actionable while
protecting secrets and retaining local data through recovery.

**Independent Test**: In a fixture-owned environment, inject a startup/dependency failure,
identify it from sanitized contributor messages, restore only the failed dependency, and
confirm readiness plus retained verification data without source edits or destructive reset.

### Tests for User Story 3

- [ ] T029 [P] [US3] Write startup-failure scenarios in `tests\SpikeTime.AcceptanceTests\Connectivity\StartupFailureTests.cs` for missing API connection configuration, missing Web discovery, invalid test identity, occupied endpoints, and unavailable container-runtime discovery; isolate child-process settings/owned port reservations, require actionable bounded failures, and never stop or reconfigure the machine's shared runtime to simulate a prerequisite failure.
- [ ] T030 [P] [US3] Write failure/recovery tests in `tests\SpikeTime.AcceptanceTests\Connectivity\RecoveryTests.cs` that stop/start only fixture-owned SQL or API, use process-up waits during an outage, require API `/alive` 200 with SQL down but readiness 503, distinguish storage rejection/unreachability from API unreachability in contributor diagnostics, and retain the T014 payload through one failure/recovery cycle.
- [ ] T031 [P] [US3] Write sanitization regressions in `tests\SpikeTime.AcceptanceTests\Connectivity\SanitizationTests.cs` and extend `tests\SpikeTime.UnitTests\HostingDefaultsTests.cs` where needed: exercise wrong credentials/catalog and unexpected exceptions, inspect responses/logs/telemetry in memory, require logical category/event identifiers without raw messages, server/catalog names, connection attributes or secrets, and ensure failing test reports cannot print captured sensitive values.
- [ ] T032 [P] [US3] Write boundary tests in `tests\SpikeTime.AcceptanceTests\Connectivity\NetworkBoundaryTests.cs` for actual SQL/dashboard loopback binding and absence of an application route/proxy to either; inspect only owned endpoint metadata, not raw environment dumps, and preserve the anonymous public application contract.

### Implementation for User Story 3

- [ ] T033 [US3] Complete the diagnosed failure behavior in `src\SpikeTime.Infrastructure\Availability\SqlStorageAvailabilityProbe.cs`, `src\SpikeTime.Web\Services\ApiAvailabilityClient.cs`, and `src\SpikeTime.ServiceDefaults\SanitizedExceptionHandler.cs` to satisfy new failing T030/T031 cases: use stable event IDs, logical dependency/category and safe corrective actions, optional numeric SQL codes, no raw framework exception output, and no swallowed unexpected failures or false success.
- [ ] T034 [US3] Complete actionable startup handling in `src\SpikeTime.AppHost\AppHost.cs`, `src\SpikeTime.Api\Program.cs`, and `src\SpikeTime.Web\Program.cs` for any failing T029 cases; preserve native Aspire prerequisite/endpoint errors, identify missing configuration keys and corrective steps without values, validate identity before resource allocation, and avoid broad catches, global runtime changes, or invented fallback settings.
- [ ] T035 [US3] Satisfy T032's actual binding/management boundaries in `src\SpikeTime.AppHost\AppHost.cs` and the relevant `src\SpikeTime.Api\Properties\launchSettings.json` or `src\SpikeTime.Web\Properties\launchSettings.json`; keep management/storage machine-local without adding application authentication or public diagnostics, and retain already-correct framework defaults rather than make unnecessary changes.
- [ ] T036 [US3] Run the US3 selection in `tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj` and affected unit tests, proving explicit startup failures, safe diagnostics, actual binding scope, restored readiness, and unchanged isolated payload; dispose only test-owned resources and record sanitized results under ignored `TestResults\`.
- [ ] T037 [US3] Complete `README.md` troubleshooting/recovery instructions for missing prerequisites, key-only configuration errors, occupied endpoints, API versus storage failure, and retained-volume credential mismatch; document exact-target resource stop/start and readiness rechecks without source edits, password rotation, force cleanup, volume deletion, or captured secret-bearing environment output.

**Checkpoint**: All three stories are complete; diagnostics remain private and recovery is
non-destructive. If a new regression test already passes, retain its evidence and do not invent
an unrelated production change just to justify an implementation task.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Confirm the integrated solution and contributor guide satisfy all acceptance goals.

- [ ] T038 Verify project references, centrally pinned dependencies, ignored artifacts, absence of product/authentication scaffolding, and tracked configuration in `SpikeTime.slnx`, `Directory.Packages.props`, `.gitignore`, and `src\SpikeTime.Web\SpikeTime.Web.csproj`; inspect only in-scope tracked configuration, never local secret files, and correct only deviations introduced by these tasks.
- [ ] T039 Run `dotnet format .\SpikeTime.slnx --verify-no-changes`, the build, and the complete existing suites in `tests\SpikeTime.UnitTests\SpikeTime.UnitTests.csproj` and `tests\SpikeTime.AcceptanceTests\SpikeTime.AcceptanceTests.csproj`; require explicit success with no silent SQL/browser skips, preserving test-owned resource isolation and sanitized output.
- [ ] T040 Execute the full `specs\001-apphost-infrastructure\quickstart.md` against the implemented solution and reconcile `README.md`; confirm the earlier three warm-start timings and persistence evidence remain valid, rerun checks invalidated by later changes, record the resolved SQL image digest and all FR/SC outcomes in ignored `TestResults\`, and leave no validation processes or test-owned resources running.

---

## Dependencies & Execution Order

### Phase Dependencies

```text
Phase 1: T001 -> T002 -> T003 -> T004 (net11.0 compatibility gate)
                                      |
Phase 2:                       T005 + T006 + T007
                                            |
                                           T008
                                            |
                                           T009
                                            |
Phase 3:                              US1 (T010-T022)
                                            |
Phase 4:                              US2 (T023-T028)
                                            |
Phase 5:                              US3 (T029-T037)
                                            |
Phase 6:                              T038 -> T039 -> T040
```

T009 also requires T005/T006 to be ready for the phase checkpoint; T008 requires T007's
intended Red. All story work waits for every foundational task, not just graph composition.

### User Story Dependencies

- **US1** depends on Phases 1-2, not on another story. It supplies the complete connection chain.
- **US2** depends on US1's real readiness contract and runtime, but has its own browser criterion.
- **US3** depends on US1's connection chain; the complete integrated acceptance pass also requires
  US2 so visitor-visible failure/recovery can be checked. Do not claim all stories can finish
  independently of their shared infrastructure or run all story implementations concurrently.
- The default delivery order is US1, then US2, then US3. US3 test drafting may overlap US2
  after US1, but shared `Program.cs`, client, handler, AppHost, and `README.md` edits stay serialized.

### Within Each User Story

- **US1**: After T010-T014 are authored and their applicable Red/baseline results recorded,
  T015 and T018 may proceed independently. T016 requires T015; T017 requires T016;
  T019 requires T018. T020 requires T017/T019, then T021 verifies the complete story.
  T022 finishes the documented contributor journey.
- **US2**: T023 prepares the browser helper; T024/T025 can then run in parallel.
  T026 waits for both tests/baselines, followed by T027 and T028.
- **US3**: T029-T032 can be authored against separate fixtures in parallel. T033 follows
  T030/T031; T034 follows T029 and T033 because of shared composition behavior; T035 follows
  T032 and T034 because of shared AppHost settings. T036 waits for all implementations and
  T037 completes recovery documentation.
- Tests inspecting existing protections may remain green. Every newly implemented behavior
  still requires an observed failing assertion first.

### Parallel Opportunities

- T005/T006/T007 use independent fixture/test files after Setup.
- T010-T014 use separate files; each runtime test group owns its environment.
- T015's application types and T018's HTTP client share only the agreed wire contract.
- T024/T025 can execute after the shared browser helper is ready; contexts remain separate.
- T029-T032 use independent test files and environments; never inject two outages into one
  shared live fixture concurrently.
- T038's audit and any resulting corrections precede T039's integrated validation; do not
  mutate project files while format/build/test commands are running.
- Expensive runtime trials may be scheduled sequentially on a constrained development machine.
  Measure five-minute startup trials without parallel test contention.

---

## Parallel Example: User Story 1

```text
After Phase 2:
  T011: tests\SpikeTime.UnitTests\AvailabilityUseCaseTests.cs
  T012: tests\SpikeTime.UnitTests\ApiAvailabilityClientTests.cs
After the US1 Red/baseline batch:
  T015: src\SpikeTime.Application\Availability\AvailabilityResult.cs
  T018: src\SpikeTime.Web\Services\ApiAvailabilityClient.cs
```

## Parallel Example: User Story 2

```text
After T023:
  T024: tests\SpikeTime.AcceptanceTests\Browser\PortalPageTests.cs
  T025: tests\SpikeTime.AcceptanceTests\Browser\PortalPrivacyTests.cs
```

## Parallel Example: User Story 3

```text
After US1/US2, with separate owned environments:
  T029: tests\SpikeTime.AcceptanceTests\Connectivity\StartupFailureTests.cs
  T030: tests\SpikeTime.AcceptanceTests\Connectivity\RecoveryTests.cs
  T031: tests\SpikeTime.AcceptanceTests\Connectivity\SanitizationTests.cs
  T032: tests\SpikeTime.AcceptanceTests\Connectivity\NetworkBoundaryTests.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete scaffolding and the net11.0 compatibility gate, stopping on real blockers.
2. Complete shared test isolation, safe hosting, and the basic resource graph.
3. Deliver US1 readiness/persistence behavior through test-first slices.
4. Demonstrate the full local startup/connection chain and ordinary data-preserving restart.
   This is a developer-facing infrastructure MVP, not yet the public-page feature.

### Incremental Delivery

1. Add US2's anonymous page and browser coverage without changing the backend contract.
2. Add US3's actionable failure/recovery guarantees, reusing already-green safeguards.
3. Complete cross-cutting validation and the runnable guide. No production deployment is included.

### Parallel Team Strategy

Parallelize only the batches listed above. Assign one owner to composition files and one
fixture owner per runtime test group. No task author is authorized to stop another developer's
AppHost or manipulate the shared container runtime to make a test pass.

---

## Requirement Coverage

| Requirements/outcomes | Primary tasks |
|-----------------------|---------------|
| FR-001, FR-002, FR-011; SC-001 | T007, T009, T010, T018, T020, T021, T022, T028, T037, T040 |
| FR-003, FR-009; SC-002 | T011, T012, T013, T014, T015, T016, T017, T019, T021 |
| FR-004, FR-005; SC-003 | T013, T017, T019, T023, T024, T025, T026, T027, T030 |
| FR-006, FR-007; SC-004 | T006, T007, T008, T029, T030, T031, T033, T034, T037 |
| FR-008, FR-012; SC-005 | T009, T014, T021, T030, T036, T037, T040 |
| FR-010; SC-006 | T006, T007, T008, T025, T031, T032, T033, T035, T038, T039 |

## Notes

- All 40 tasks start unchecked: this command generates work; it does not implement it.
- Counts: Setup 4, Foundational 5, US1 13, US2 6, US3 9, Polish 3.
- Keep signatures, diagnostics, timeout budgets, configuration keys, and public schemas
  consistent with the design; do not broaden the feature while filling missing behavior.
- Mark a task complete only after its deliverable and applicable evidence exist.
- Runtime prerequisites or compatibility failures block affected tasks; they are not grounds
  for silent skipping, false success, or weakening the constitution.
