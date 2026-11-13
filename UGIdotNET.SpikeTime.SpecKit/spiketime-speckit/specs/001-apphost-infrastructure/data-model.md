# Data Model: Application Infrastructure Foundation

**Source**: [spec.md](spec.md), especially FR-003, FR-008, FR-009, and FR-010.

## Product data

No product entities, proposal attributes, identity records, or business tables are introduced.
The Domain project remains free of invented rules. This feature provisions the database and
verifies connectivity; a later proposal specification owns its product model and migrations.

## Runtime configuration

Configuration is supplied by the AppHost/environment, not stored in product tables.

| Concept | Fields or key | Relationship and validation |
|---------|---------------|-----------------------------|
| Database resource | Resource name `spiketime`; development database name `spiketime` | Child of `sql`; referenced by `api` only |
| API connection | `ConnectionStrings:spiketime` | Required nonempty SQL connection configuration; validate without echoing its value |
| API discovery | Logical service `api`; named endpoint `http` | Supplied to `web`; absence is an actionable configuration error |
| SQL credential | Secret parameter `sql-password` | Generated/persisted by the AppHost secret store; never a model field or browser value |
| Local storage | Checkout-scoped named data volume | Stable across normal restart; credential must remain consistent with initialized storage |
| Test identity | Optional `Infrastructure:TestRunId` | Lowercase letters/digits/hyphens, 1-32 characters; absent during normal development |

With a test identity, keep resource names unchanged but use an isolated database
`spiketime_test_` plus the test identity and volume `spiketime-tests-` plus that identity.
Each fixture owns one identity and retains it, its credential, and its volume for the
duration of its persistence trials. Tests must not discover and reuse a developer volume.

## Application availability result

This transient Application-layer result is not persisted and is not serialized wholesale.

| Field | Allowed values | Purpose |
|-------|----------------|---------|
| Availability | `available`, `unavailable` | Logical outcome used by the endpoint |
| Failure category | Absent on success; `storage_unreachable`, `storage_rejected`, `storage_timeout` on expected failure | Internal sanitized diagnostic category only |
| SQL error number | Optional integer on SQL failure | Internal numeric diagnostic, never raw exception text |

Validation rules:

- `available` requires a successful connection to the configured catalog and scalar
  `SELECT 1` result within the two-second overall budget.
- A failed probe cannot produce `available`; failure categories never enter public DTOs.
- Caller cancellation is propagated, not represented as a successful or failed store probe.
- Connection strings, credentials, exception objects, and server/catalog names are not
  members of availability responses or diagnostic payloads.

## Public response models

- Readiness response: exactly one required string `status`, with `available` for HTTP 200
  or `unavailable` for HTTP 503.
- Liveness response: exactly one required string `status`, with value `alive` for HTTP 200.
- Unexpected error response: exactly one required string `status`, with value `error`
  for HTTP 500.
- All status/error responses prohibit extra fields and require `Cache-Control: no-store`.

The precise HTTP schemas are in
[contracts\availability.openapi.json](contracts\availability.openapi.json).

## State transitions

1. A started API is alive, but it is ready only when its configured database probe succeeds.
2. A started portal can render its page while API/storage are unavailable.
3. Every explicit check recomputes availability: successful checks yield available; failed
   checks yield unavailable, regardless of earlier successful results.
4. After a dependency recovers, the next successful check returns available. No persisted
   health record, cached success, automatic destructive reset, or manual data repair is required.

Portal states are presentation outcomes from the latest check, not a second persisted model.
Refreshing the page requests a new result; live polling is outside scope.

## Isolated persistence-verification fixture

Only the test harness creates this data, inside its run-specific database:

| Field | Type/constraint | Purpose |
|-------|-----------------|---------|
| ProbeId | Nonempty UUID, primary key | Unique fixture identity |
| Payload | Nonempty generated text, at most 128 characters | Exact value compared after restart/recovery |

The harness owns the `verification.PersistenceProbe` table and its lifecycle. It creates
the fixture before trials, compares the same values after three restarts and a dependency
recovery, and cleans up only its own resolved database/volume. Health checks never write to
this table. No production migration or application endpoint creates verification data.
