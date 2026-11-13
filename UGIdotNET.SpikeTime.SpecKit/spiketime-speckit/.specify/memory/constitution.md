<!--
Sync Impact Report (temporary review material; remove before committing):
- Version change: unratified scaffold -> 1.0.0 (initial adoption).
- Principles defined from previously unnamed template slots:
  - I. Test-First Development
  - II. Layered Architecture and Frontend/Backend Separation
  - III. Public Access Without Authentication
  - IV. Mandatory Technology Stack
  - V. Aspire Orchestration
- Added sections: Technology and Product Constraints; Development Workflow and Quality Gates;
  populated Governance.
- Removed sections: none.
- Deferred placeholders and follow-up TODOs: none.
- Scope: constitution only; dependent templates and commands remain unchanged.
-->
# spiketime-speckit Constitution

## Core Principles

### I. Test-First Development

Every new behavior and bug fix MUST begin with an automated test expressing the expected
outcome. The test MUST be run and observed failing for the intended behavioral reason before
production code is added or changed. Implementation MUST follow Red-Green-Refactor: make
the failing test pass, then refactor while keeping the relevant suite green. Tests MUST
assert observable behavior rather than duplicate implementation details. This sequence makes
requirements executable and protects against regressions.

### II. Layered Architecture and Frontend/Backend Separation

The solution MUST separate the Blazor frontend from the backend into distinct projects.
The backend MUST separate API presentation, application use cases, domain rules, and
infrastructure responsibilities. Application code MUST depend on domain abstractions;
infrastructure MUST implement application or domain abstractions without introducing
outward dependencies into the domain. Composition code MAY wire these layers together.
Minimal API handlers MUST delegate use cases to the application layer, and Blazor components
MUST remain responsible for presentation and interaction rather than backend business rules.
The frontend MUST access backend capabilities through HTTP API contracts, never through
direct database access or backend implementation references. Shared contracts MUST NOT expose
persistence entities. These boundaries keep business behavior independently testable.

### III. Public Access Without Authentication

The portal and its content-proposal submission API MUST be publicly accessible without
registration, sign-in, user accounts, or credentials. The application MUST NOT introduce
authentication, identity providers, or user-based authorization gates. Anonymous access
MUST be covered by acceptance tests. Public access MUST NOT imply public database access
or disclosure of operational secrets. Backend input validation, safe rendering of submitted
content, and explicit error responses remain mandatory because anonymous input is untrusted.

### IV. Mandatory Technology Stack

Application projects MUST target .NET 11 (`net11.0`). The frontend MUST use Blazor, the backend
MUST expose ASP.NET Core Minimal APIs, and persistent application data MUST use SQL Server.
Dependencies MUST be compatible with .NET 11. Replacing these technologies or changing the
.NET major version requires a constitutional amendment; routine compatible updates do not.
The explicit .NET 11 requirement takes precedence over an ambiguous interpretation of
"latest .NET". A single required stack prevents incompatible implementation choices.

### V. Aspire Orchestration

The solution MUST use an Aspire AppHost as the orchestration entry point for the frontend,
backend, and SQL Server resource. The AppHost MUST declare service references and database
dependencies, and applications MUST consume configuration through those declared connections
rather than hard-coded service addresses or database credentials. Aspire packages and tooling
MUST be compatible with the selected .NET 11 SDK. A documented AppHost startup flow MUST
bring up the application and its dependencies in a reproducible development environment.

## Technology and Product Constraints

- The product is a public web portal for submitting content proposals. Feature specifications
  MUST define proposal fields, validation rules, and submission outcomes before implementation;
  this constitution does not invent those details.
- Backend use cases MUST own proposal validation and persistence decisions. Frontend validation
  MAY improve usability but MUST NOT replace backend enforcement.
- SQL Server MUST remain behind the backend infrastructure boundary. Persistence integration
  tests MUST exercise SQL Server rather than rely solely on an in-memory substitute.
- API contracts MUST define request, success, and error behavior. Contract changes MUST keep
  frontend consumers consistent and include corresponding tests.
- Secrets MUST NOT be committed or delivered to browser clients. Public access applies to
  product functionality, not to Aspire dashboards or infrastructure management endpoints.

## Development Workflow and Quality Gates

1. Specifications MUST describe observable acceptance criteria. Plans MUST map the work to
   the required layers, stack, anonymous access model, and Aspire resource graph.
2. Tasks MUST order behavioral tests before their implementations. Each behavior change MUST
   have recorded evidence of the intended failing test followed by a passing result.
3. Domain and application rules MUST have focused unit tests. Changes crossing API or database
   boundaries MUST have integration tests for affected contracts and SQL Server behavior.
   Frontend changes MUST have appropriate component or end-to-end coverage; submission-flow
   changes MUST cover anonymous submission and rejected invalid input.
4. Before merge, affected projects MUST build and relevant automated tests MUST pass.
   Orchestration or connectivity changes MUST also demonstrate that the AppHost starts the
   affected resources and that the frontend can reach the backend and the backend SQL Server.
5. Every pull request MUST identify applicable constitutional requirements and provide evidence
   of compliance. A conflicting change MUST NOT merge until the constitution is amended.

## Governance

This constitution takes precedence over conflicting project specifications, plans, tasks,
and implementation conventions. Compliance MUST be checked during planning and pull-request
review, not deferred until release.

Amendments MUST document the proposed text, rationale, affected requirements, and any migration
or artifact-alignment work. A project maintainer MUST approve the amendment before conflicting
implementation work is merged. Dependent artifacts MUST be reviewed for consistency as a
separate follow-up; this constitution update does not modify them automatically.

Constitution versions MUST follow semantic versioning: MAJOR for incompatible principle
removals or redefinitions, MINOR for new principles or materially expanded guidance, and PATCH
for clarifications that do not change obligations. Every amendment MUST update the version
and last-amended date while preserving the original ratification date. Review-only sync
reports MUST be removed before the amended constitution is committed.

**Version**: 1.0.0 | **Ratified**: 2026-11-13 | **Last Amended**: 2026-11-13
