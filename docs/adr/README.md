# Architecture decision records

One file per decision, in MADR format (context, options considered with the good and bad of each, decision, consequences). Start from [0000-template.md](0000-template.md). The accepted text of a record is not edited. What changed later, with the decision still standing, goes in a section at the end of the record, with its date; a decision that is replaced gets a new record. Additions made inside the text before this rule stay as they are: principles 7 and 8 of 0005 (2026-12-24), row 4 of 0010 (#256) and line 112 of 0002 (#16). Rule of 2026-12-29 (#281), confirmed by the owner on 2026-12-29 (D170 in [milestones.md](../milestones.md)).

| # | Decision | Status | Date |
|---|---|---|---|
| [0001](0001-plan-scope.md) | Evolve the challenge API into a published full-stack product, along one happy path | Accepted | 2026-12-22 |
| [0002](0002-azure-services-and-cost.md) | Azure: Container Apps, PostgreSQL flexible server, Service Bus Basic, Blob storage, Container Registry and Azure Monitor, in North Central US, with the database in Central US | Accepted | 2026-12-22 |
| [0003](0003-identity-provider.md) | The local identity provider is Keycloak, and the role reaches the API in the claim `roles` | Accepted | 2026-12-29 |
| [0005](0005-architecture-principles.md) | Four modules with dependencies pointing inward, enforced by tests | Accepted under the standing instruction; confirmed on 2026-12-29 | 2026-12-22 |
| [0006](0006-concurrency.md) | Rules that must hold under concurrent requests are kept by the database | Accepted | 2026-12-22 |
| [0007](0007-error-shape-and-status-codes.md) | Every refusal is problem details, with a status for each kind | Accepted under the standing instruction; confirmed on 2026-12-29 | 2026-12-24 |
| [0008](0008-transactional-outbox.md) | An event is stored with the fact it tells, and the worker sends it | Accepted under the standing instruction; confirmed on 2026-12-29 | 2026-12-24 |
| [0009](0009-idempotency-key.md) | A repeated request with the same key gets the first answer, kept in PostgreSQL | Accepted under the standing instruction; confirmed on 2026-12-29 | 2026-12-24 |
| [0010](0010-response-time-measurement.md) | The response time is measured by k6, from the time the API states in each answer | Accepted under the standing instruction; confirmed on 2026-12-29 | 2026-12-26 |
| [0011](0011-motorcycle-row-lock.md) | A rule about a motorcycle and its rentals is kept by a lock of its row | Accepted; changed on 2026-12-26 by #192, confirmed by the owner on 2026-12-29 | 2026-12-26 |
| [0012](0012-payment-events-and-live-updates.md) | A payment is confirmed by a signed event, and the screens are told over SignalR; the payment provider is a simulator | Accepted under the standing instruction; changed on 2026-12-30 by the owner: the screens ask first, and keep asking beside the channel | 2026-12-30 |

Number 0004 is taken by the title of issue #44 (infrastructure as code).
