# Result of #268: expired idempotency keys and sent outbox events are removed

## What was done

- **Keys:** the API removes, after the answer of a request that took a key, at most 100 keys that expired `Idempotency:RemoveAfterHours` (24) ago or more, the oldest first, with a limit of 5 seconds. Index `IX_IdempotencyKeys_ExpiresAt` and its migration.
- **Sent events:** `SentEventsRemovalService`, in the worker, removes at most 500 events sent `Outbox:RemoveSentAfterDays` (7) ago or more; a full round is followed at once by another, otherwise the next is one hour later.
- Both are one `DELETE` with `FOR UPDATE SKIP LOCKED`, with no transaction around it and without the lock of the dispatcher.

## Acceptance criteria

The numbers of the tests are the ones of `plan.md`. Red before the code: `evidence/01-red.txt`; each rule broken on purpose: `evidence/02-seen-failing.txt`; whole suite, 548 unit and 523 integration, 0 failures: `evidence/07-suite.txt`.

| Criterion | State | Proof |
|---|---|---|
| A key past its expiry and the extra time goes; a valid one and a more recent one stay | Met | 6; the extra time in the request: 16 |
| A valid key repeats the first answer after a removal, an expired one is used again | Met | 15 |
| An operation slower than its claim has its answer kept | Met | 16 |
| A key taken over during the removal is not lost | Met | 8, 9, 10, 11 |
| Events: the old sent go, recent and waiting stay | Met | 22; that the time is the one of the setting, in the service: 32 |
| With removals running the order and `/health/outbox` are the same | Met | 24, 25, 26 |
| An event delivered again is one notification | Met | 31 |
| A failing removal changes no answer, stops no event, and is tried again | Met | 17, 27, 28 |
| One round is bounded and repeated rounds finish | Met | 7, 23, 27; the 100 keys of a round, through the API: 33 |
| A time of zero or less stops the start, with the name of the setting | Met | 1 to 5 |
| With no worker the API removes the keys, with no background service | Met | 14 and `StartupTests` |
| Without a key the commands do not change; with one the change is stated and measured | Met | 20, 21; `evidence/03`: one statement more for each request with a key (80 in 80), none without; median of the server with a key 72.89 ms on `main` and 72.25 ms on the branch |
| `infra/` declares no new resource | Met | `git diff --stat origin/main -- infra .github .claude` is empty |
| The two ADRs, the README and the open points say what, when and where | Met | ADR 0008 and 0009 (additions of 2026-12-29), README, PA-22, PA-28, PA-66 |
| `result.md` says how the removal is confirmed | Met | below |
| Pipeline green | See the pull request | its checks |

## The public URL

No request to it can show the change: every answer is the same, and nothing outside Azure reaches the published database, so the rows cannot be counted from here. The proof is the tests against a real PostgreSQL, `evidence/04-explain.txt` (the statement uses the index over 100,000 valid keys), and the deploy after the merge has to pass, its migration included. No event is sent there until #23.

## Other checks

- `evidence/05`: the characterization of `main` and of the branch differs only by the new index in the schema.
- `evidence/06`: the local transition of #162 passes; its count of migrations in the history is 9 (8 and the one of the test).
- Checkers of the pages: 0 problems and 0 broken references; two line references that moved were corrected.

## What differed from the plan

- The plan had a gap, found by the reviewer: no test failed when the service of the worker ignored `Outbox:RemoveSentAfterDays`, or when a round of keys had no limit (the tests of the limit gave it themselves). Tests 32 and 33 were added and seen failing with those two breaks (`evidence/02`); the production code did not change.
- The tests were written and seen red by section (settings, store, request, outbox, service), not one at a time, and the commits follow the sections.
- Test 6 stays green when the extra time is left out: the store receives the instant, and the extra time is in the middleware, where 16 catches it.
- Removing the `catch` of the callback changed no answer in memory, so test 17 did not fail as planned. It now also asks for the warning of the middleware in the log.
- The measurement was run twice. The first run gave 71.45 (`main`) and 77.61 ms (branch) with a key, and 38.33 and 41.58 ms without one, a path that did not change; the second is the one kept, from a copy of `measure.mjs` that also counts the statements that come after the answer.
- `docs/diagnosis.md` and `docs/requirements-specification.md`: one line reference each. `docs/guide/testing.md`: one pattern.

## What was learned

A callback of `Response.OnCompleted` that throws is only logged by the server, so a `catch` there is proven by the log and not by the answer.
