# Issue #73: result

## What was done

- `POST /api/rentals` and `POST /api/rentals/{id}/return` take an optional header `Idempotency-Key`. A request repeated with the same key and the same body receives the first answer again (status, body byte for byte, `Content-Type`, `Location`) with `Idempotency-Replayed: true`, and the operation is applied once. That holds for a success and for an answer 4xx; an answer 5xx is not stored and the key is released.
- The same key with another body answers 422; the same key while the first request runs answers 409 with `Retry-After`; a malformed key answers 400 naming the header. All in the one shape of ADR 0007.
- One request takes a key, decided by the database: one `INSERT ... ON CONFLICT` over a unique index (ADR 0006). Keys are kept 24 hours; a claim whose process died is given to the next request after 60 seconds.
- Implemented once: the attribute `[Idempotent]` on an action and one middleware (`Api/Idempotency`), with the store behind `IIdempotencyStore`. Described in the document of the API. Decisions in [ADR 0009](../../adr/0009-idempotency-key.md). One migration, one table.
- A defect found by a test of the task itself: when the client closed the connection, the framework stopped writing and an empty 201 was stored and replayed. The first version of the test passed for the wrong reason (the in-memory server does not end the call); on the real web server it failed, and the answer is now written whole whatever the client does.

## Proof

| Criterion | Proof |
|---|---|
| The options were compared and the decision is in an ADR | ADR 0009, ten decisions with the other options and their cost, accepted under the owner's standing instruction (the owner chose on 2026-12-24 to follow the recommended options and review them later; D93 in `docs/milestones.md`) |
| A repeated request gets the same status and body, applied once | `IdempotencyTests.A_repeated_rental_gets_the_first_answer_and_there_is_one_rental`, `A_repeated_return_gets_the_first_settlement`, `The_first_request_with_a_key_is_answered_as_today_and_its_answer_is_stored` (stored bytes equal to the received ones) |
| The same key with another body is refused | `A_key_used_with_another_body_is_refused_and_the_first_answer_is_kept` |
| The same key while the first runs does not apply twice | `One_rental_asked_many_times_...`, `One_return_sent_many_times_...` (twelve together against the real database), `While_the_first_request_runs_a_repeated_one_is_told_to_wait` |
| Without a key, as today | `Without_a_key_nothing_is_stored_...`; the characterization: answers, rows and the start with no broker identical to `main` |
| Verified at the public URL | `evidence/09-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator on the branch over `main`: 319 unit and 221 integration pass (baseline 296 and 190). The tests of the key ran five times in a row for the coding agent and five for the reviewer with no failure.

## Review

Approved at the first reading; eight deliberate breaks of the reviewer, each caught. It found two references to a wrong line in the pages (FR-23 and one line of the diagnosis, both wrong before this issue); corrected at the integration.

## Differences from the plan

- The work was interrupted once when the session ended, and resumed by the same agent from what was on disk.
- The scenarios over HTTP were written together and implemented in steps, not one test at a time; the unit tests of the middleware were born green and proven by the deliberate breaks.
- A scenario was added: the client that gives up.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-26 (the choices of ADR 0009 that weigh most), PA-27 (the edge of a process that dies between saving and storing the answer), PA-28 (headers the browser cannot read yet).
