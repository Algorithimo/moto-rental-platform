# 0009. A repeated request with the same key gets the first answer, kept in PostgreSQL

- Status: accepted under the owner's standing instruction; confirmed by the owner on 2026-12-29
- Date: 2026-12-24
- Decided by: the recommended options were taken without waiting for the owner; the other options and their cost are below
- Issue: #73

## Context and problem

A driver starts a rental, the answer is lost on the way, and the application sends the request again. Since #64 nothing is written twice, but the client is told "Driver already has an active rental" about an operation that succeeded; for a return it is told "Rental is not active" and never learns the amount. How does a repeated request get the answer of the first one, whatever happened to the connection?

## Decision drivers

- FR-22: the same answer, and no second effect.
- The rule holds with more than one replica of the API ([ADR 0006](0006-concurrency.md)).
- A client that sends no key sees no change.
- No new service to pay for ([ADR 0002](0002-azure-services-and-cost.md)).
- One piece, not a copy in each endpoint.

## Decision

The client may send the header `Idempotency-Key`: one value of 1 to 255 characters, with no control character (another value is 400). On an endpoint marked `[Idempotent]`, the API claims the key, runs the operation, keeps the answer and then sends it.

| A request arrives with a key that | It gets |
|---|---|
| nobody used, or that expired | the operation, answered as without a key |
| was used with the same body, and the first request ended | the first answer: status, bytes, `Content-Type`, `Location`, plus `Idempotency-Replayed: true` |
| was used with the same body, and the first request is still running | 409 that says so, with `Retry-After: 1` |
| was used with another body | 422 that says so |

422 joins the statuses of [ADR 0007](0007-error-shape-and-status-codes.md), in the same shape and written by the same class.

Each choice, with the options that were left:

| # | Question | Chosen | Left, and what it costs to change |
|---|---|---|---|
| 1 | Which endpoints | Start of a rental and return | Registration of motorcycles and drivers: a repetition is already refused by a unique index with a clear message. To add one: the mark on the action |
| 2 | Is the key required | No | Required: every client breaks today. To change: one condition |
| 3 | Where the answers live | A table of PostgreSQL | Redis with expiry: removes old keys by itself, and is one more service that charges by the hour. To change: another implementation of `IIdempotencyStore` |
| 4 | For how long | 24 hours from the first request (setting) | Longer protects a client that was off for days, and keeps more |
| 5 | Where a key counts | The method and the address | Anywhere: one key by mistake on two rentals would mix them. **There is no caller in it, because there is no sign-in yet**: two clients that choose the same key on the same address share it. When sign-in exists (Milestone 2), the caller joins the scope, which is stored as a hash, so the table does not change |
| 6 | Which answers are kept | Every answer below 500, refusals too | Only successes: a repeated refusal would run again and could then succeed, so one key would have two answers |
| 7 | The same key with another body | 422 | Answering the first one: hides a mistake of the client |
| 8 | A copy while the first runs | 409 with `Retry-After` | Waiting for the first: holds a connection for each copy |
| 9 | The guard | One statement that inserts the row or takes over an expired one, over a unique index on scope and key | A lock in memory: does not see the other replica |
| 10 | A process that dies holding a key | The claim lasts 60 seconds (setting); then the next request runs as the first | Without an end to the claim the key is blocked for 24 hours |

**What a request is.** The SHA-256 of the bytes of its body. The same data written in another order is another request.

**Where the code is.** The middleware is in the API, because a key, a status and a header are matters of HTTP. The store is an interface of the application (`ExternalServices`) and not a repository of the domain: a key is not a concept of the business, and its row must be written even when the unit of work of the operation failed (principle 8 of [ADR 0005](0005-architecture-principles.md)). The middleware runs after the limits of requests and size and after the authorization, so a replay counts for the limit and, when there is a sign-in, nobody is replayed an answer before being authorized.

**A client that leaves.** The framework stops writing an answer when the connection is closed. That is the case this exists for, so on a marked endpoint the operation is not told: it ends, and its whole answer is kept.

### Consequences

- Good: a repeated rental or return gets the first answer, with one effect, also when twelve copies arrive together. Kept by `IdempotencyTests` and `IdempotencyStoreTests`.
- Good: a new endpoint needs one attribute, and its document describes the header by itself.
- Bad: **a refusal is repeated for 24 hours**, even after its cause is gone. A client that corrected the cause must send a new key; the document says so.
- Bad: **an edge stays open.** If the process dies after the operation was saved and before its answer was kept, the retry after 60 seconds runs again, and the rule of the business answers it ("Driver already has an active rental"), as without a key. The same when the answer cannot be written (the client still gets it). Never a second effect, but not the first answer.
- Bad: an operation slower than the claim lets a second one start. The rules of ADR 0006 keep one effect, and the answer of the slow one is not kept.
- Bad: the table grows by one row for each new key, and nothing removes the expired ones yet. The row of a rental is 832 bytes, 548 of them the answer ([measured](../milestone-1/073-idempotency-key/evidence/05-on-the-web-server.txt)), without its two indexes; 1,000 requests with a key a day would be some 300 MB a year.
- Bad: the table holds, beside each key, what the client was sent: ids, dates and amounts of a rental. No name, document number or credential is in those answers. An endpoint whose answer holds more than that has to be looked at before it is marked.
- Bad: a request with a key costs two more statements, and a repeated one two and no operation.
- What it costs: no money. One migration.

### Closing the edge

The answer could be saved in the transaction of the operation: a claim, an operation and an answer that exist together or not at all. The cost: the answer has to be known before the commit, so the service (and not the middleware) would build and store it, or the middleware would open a transaction around the whole request and hold a connection until the answer is written; and what the operation raises at the commit would have to be translated inside. Not built; an open point.

## Pros and cons of the options for the store

### PostgreSQL

- Good: already there, with no password, and the unique index is the guard.
- Bad: expired rows need somebody to remove them.

### Redis

- Good: expiry and "set if absent" are its own operations.
- Bad: a service, a secret or a role, a failure of its own, and a monthly charge, for one table.

## Sources

- The behaviour was observed, not read: [red first](../milestone-1/073-idempotency-key/evidence/01-red.txt), [deliberate breaks](../milestone-1/073-idempotency-key/evidence/02-deliberate-breaks.txt), and the tests named in the [plan](../milestone-1/073-idempotency-key/plan.md). That an answer is cut when the client leaves was seen on the real web server: an empty 201 was stored and replayed.

## Addition of 2026-12-29: expired keys are removed

Made in #268 (D142). The text above is left as it was accepted: its cost "nothing removes the expired ones yet" is what this section pays.

- **What:** a key that expired `Idempotency:RemoveAfterHours` ago or more (default 24, so 48 hours after the first request) is removed, the oldest first, at most 100 in one statement, through the index `IX_IdempotencyKeys_ExpiresAt`. The extra time keeps the claim of an operation still running, so its answer is kept. The setting must be longer than the slowest operation.
- **When and where:** by the API, in the local stack and published, after the answer of a request that took a key was sent (`Response.OnCompleted`). No worker and no background service of the API is needed. The statement waits for no row another request holds (`FOR UPDATE SKIP LOCKED`), is given 5 seconds, and a failure is a warning in the log: the next request with a new key tries again.
- **What it costs:** one more trip to the database after the answer of a request with a new key, none without a key. It holds one connection a little longer, and on HTTP/1.1 the next request of the same connection waits for it.
- **What stays:** when no request with a new key arrives, the last expired keys stay until one does (PA-66).
- **Left:** before the answer (one trip more that the client waits for); in the statement of the claim (a removal that fails would fail the claim); one request in N; the migration job (removes only at a deploy, and works as the owner of the tables); the worker (none published until #23); a background service in the API (refused by D91).

## Addition of 2026-12-30: the caller is in the scope

Made in #29 (D211), as question 5 of the table above asked for when a sign-in exists. The scope is now the hash of the `sub` of the token, a line break, the method and the address (`IdempotencyMiddleware.ScopeOf`), so a key counts for one person: two people that choose the same key at the same address have two keys, and neither sees the answer of the other. The table did not change. An answer stored before has a scope that no request reaches any more: it is given to nobody, the rules of the database refuse a second effect, and the row is removed when it expires.
