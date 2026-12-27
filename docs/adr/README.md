# Architecture decision records

One file per decision, in MADR format (context, options considered with the good and bad of each, decision, consequences). Start from [0000-template.md](0000-template.md). A decision is never edited after it is accepted: a new record supersedes it.

| # | Decision | Status | Date |
|---|---|---|---|
| [0001](0001-plan-scope.md) | Evolve the challenge API into a published full-stack product, along one happy path | Accepted | 2026-12-22 |
| [0002](0002-azure-services-and-cost.md) | Azure: Container Apps, PostgreSQL flexible server, Service Bus Basic, Blob storage, Container Registry and Azure Monitor, in East US 2 | Accepted | 2026-12-22 |
| [0005](0005-architecture-principles.md) | Four modules with dependencies pointing inward, enforced by tests | Accepted | 2026-12-22 |
| [0006](0006-concurrency.md) | Rules that must hold under concurrent requests are kept by the database | Accepted | 2026-12-22 |
| [0007](0007-error-shape-and-status-codes.md) | Every refusal is problem details, with a status for each kind | Accepted under the standing instruction | 2026-12-24 |
| [0008](0008-transactional-outbox.md) | An event is stored with the fact it tells, and the worker sends it | Accepted under the standing instruction | 2026-12-24 |
| [0009](0009-idempotency-key.md) | A repeated request with the same key gets the first answer, kept in PostgreSQL | Accepted under the standing instruction | 2026-12-24 |
| [0010](0010-response-time-measurement.md) | The response time is measured by k6, from the time the API states in each answer | Accepted under the standing instruction | 2026-12-26 |
| [0011](0011-motorcycle-row-lock.md) | A rule about a motorcycle and its rentals is kept by a lock of its row | Accepted; changed on 2026-12-26 by #192, to be confirmed by the owner | 2026-12-26 |

Numbers 0003 and 0004 are taken by the titles of issues #26 (identity provider) and #44 (infrastructure as code).
