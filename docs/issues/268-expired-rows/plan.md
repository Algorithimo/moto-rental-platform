# Plan of #268: remove expired idempotency keys and sent outbox events after a time

Approach: tdd

The label fits: which row may go, and when, is logic, and no client gets another answer. BDD is skipped for that reason. The issue is the specification; this page holds the choices and the tests.

## Practice

Test first, one test at a time, against the real PostgreSQL of the integration suite for every rule about a row, a time or a race. The order of two requests is forced by holding the commit of one (`HeldTransaction`), as `PlateChangeRaceTests` does; one more test fires them together. The settings, the loop of the worker and its failures are unit tests, beside the ones of the dispatcher.

### The design

| | Expired keys | Sent events |
|---|---|---|
| Where | The API, at the end of a request that took a key, **after its answer was sent** (`Response.OnCompleted`, registered by `IdempotencyMiddleware` right after the claim) | The worker, in a hosted service of its own (`SentEventsRemovalService`), registered by `AddOutboxDispatcher` |
| When a row may go | `ExpiresAt` is `Idempotency:RemoveAfterHours` in the past or more (default 24, so 48 hours after the first request) | `SentAt` is `Outbox:RemoveSentAfterDays` in the past or more (default 7) |
| One round | At most 100 rows, oldest first | At most 500 rows, oldest first; a full round is followed at once by another, otherwise the next is one hour later |
| A failure | A warning in the log; the next request with a new key tries again | A warning in the log; the next round, one hour later, tries again |
| Local stack | Same place as published | The worker of the Compose file |
| Published, until #23 | Works: needs no worker | No event is sent, so none is to be removed |

- `IIdempotencyStore.RemoveExpiredAsync(DateTime expiredUntil, int max, CancellationToken)` and `IOutboxRepository.RemoveSentAsync(DateTime sentUntil, int max, CancellationToken)` answer how many rows went. Each is one statement with no transaction around it:

  ```sql
  DELETE FROM "IdempotencyKeys" WHERE "Id" = ANY(ARRAY(
      SELECT "Id" FROM "IdempotencyKeys" WHERE "ExpiresAt" <= @until
      ORDER BY "ExpiresAt" LIMIT @max FOR UPDATE SKIP LOCKED))
  ```

  `FOR UPDATE` reads the condition again on the newest version of the row, so a key taken over or completed in between is left alone. `SKIP LOCKED` means that the removal waits for no request and that two removals take different rows. The array is computed once, so the limit holds. For the events the condition is on `"SentAt"`, which a waiting event does not have; the lock of the dispatcher is never asked.
- 100 and 500 are constants: nobody asked to change them. A request adds one row and removes up to 100, so the rows accumulated until now go down with use.
- The removal of keys has a limit of 5 seconds, given by a cancellation token that covers the connection and the command. Every exception is caught inside the callback. A success writes nothing to the log, because a request writes one entry (#210).
- One index is added, `IX_IdempotencyKeys_ExpiresAt`: the statement runs at each request that takes a key, and without it each one would read the whole table (the shape of RK-34). `OutboxMessages` gets none: it is read once an hour, outside any request.
- `IdempotencySettings` gains `RemoveAfter`, `OutboxSettings` gains `RemoveSentAfter`, both read by the `AboveZero` beside them.
- `CompleteAsync` can now also answer false because the row was removed. The warning of the middleware and the comment of the interface say "its key was taken by another request or removed".

### Trips to the database

| Request | Before the answer | After the answer |
|---|---|---|
| Rental without a key | 2, unchanged | 0, unchanged |
| Rental with a new key | 4, unchanged | 1, new |
| Repeated request, or a key refused | unchanged | 0 |

The new trip adds nothing to the time of that answer. It holds one database connection a little longer (about 14 ms published), and on HTTP/1.1 the next request of the same connection waits for it, 5 seconds at most.

### Decisions to record in `docs/milestones.md`

- **D142**: expired keys are removed by the API, after the answer of a request that took a key; 24 hours after the expiry.
- **D143**: sent events are removed by the worker, in a service apart from the dispatcher; 7 days after they were sent. Seven days leave time to read `Attempts` and `LastError` of an event after a problem.

D144 is not used.

## Alternatives considered

| Option for the keys | Why not |
|---|---|
| Inside the request, before the answer | Simplest to test, and costs one trip (about 14 ms) in each rental with a key, against a target of 100 ms that was already missed once (#192) |
| In the same statement as the claim | No trip more, but a removal that fails would fail the claim and answer 500 |
| Only in one of every N requests | A counter or a random number to save a trip that no client waits for |
| The migration job at each deploy | Removes only when there is a deploy; a failure there would stop a deploy or have to be hidden; the job works as the owner of the tables |
| The worker alone | Leaves the published keys until #23: criterion 11 is not met |
| The API **and** the worker | Two places for one rule. The one gain is the last keys when requests stop (PA-66) |
| A background service in the API | Refused by D91 |

| Option for the events | Why not |
|---|---|
| Inside the round of the dispatcher | A slow or failing removal would delay the events, and would share its transaction and lock |
| Delete the event when it is sent | Loses the attempts and the last error, and the setting the issue asks for |

Another practice: characterization alone would show that nothing changed for clients, not which row goes. It stays as the existing suite, which has to remain green.

## Test plan (TDD)

In this order. (U) unit, (I) integration with PostgreSQL, (B) integration with PostgreSQL and RabbitMQ. "Criterion" is the position in the list of the issue.

### 1. Settings

| # | Test | File | Criterion |
|---|---|---|---|
| 1 | (U) `With_no_setting_an_answer_is_kept_24_hours_and_a_claim_60_seconds` gains the 24 hours of the removal; `The_times_come_from_the_settings` and `A_time_that_is_not_above_zero_stops_the_start_and_names_the_setting` gain the new key, with 0 and -1 | `IdempotencyKeyTests` | 10 |
| 2 | (U) The same three for `Outbox:RemoveSentAfterDays` | `OutboxSettingTests` | 10 |
| 3 | (U) `The_versioned_settings_state_the_limits` gains `Idempotency:RemoveAfterHours` | `VersionedSettingsTests` | 10 |
| 4 | (I) `A_time_of_removal_of_zero_stops_the_API_and_names_the_setting`, as `BusinessDayTests` does for the time zone | `StartupTests` | 10 |
| 5 | `A_time_of_removal_of_zero_stops_the_worker_and_names_the_setting`, on `WorkerHost.CreateBuilder` (no container) | `WorkerTests` | 10 |

### 2. Which key goes (I, `IdempotencyStoreTests`)

| # | Test | Stored after it | Criterion |
|---|---|---|---|
| 6 | `A_key_goes_when_the_extra_time_after_its_expiry_has_passed_and_the_others_stay`: one past, one exactly at the limit, one a second after it, one valid | The first two are gone | 1 |
| 7 | `One_round_removes_no_more_than_its_limit_the_oldest_first_and_repeated_rounds_finish`: 5 rows, limit 2, rounds answer 2, 2, 1, 0 | None | 9 |
| 8 | `A_key_being_taken_over_is_left_alone_and_the_removal_does_not_wait`: the take-over is held before its commit; the removal answers 0; then the commit | The row of the new request | 4 |
| 9 | `A_request_that_meets_a_removal_waits_for_it_and_takes_the_key`: the removal is held, the claim is seen waiting (`UntilWaitingForALockAsync`), then the commit | One row, of that request, which was answered as the first | 4 |
| 10 | `Keys_taken_over_and_removed_at_the_same_moment_are_never_lost`: 20 keys past the time, claims and removals through `Together`, repeated 10 times | Every claim took its key and every key has its row | 4 |
| 11 | `An_answer_being_kept_during_a_removal_stays`: `CompleteAsync` of an old claim held before its commit, removal, commit | The answer, valid for its 24 hours | 3 |
| 12 | `Two_removals_at_once_take_different_rows_and_neither_waits`: the first is held, the second runs with a limit | None after the commit; the two counts add up | 7 of "What must hold" |
| 13 | `An_answer_that_comes_after_its_claim_was_removed_is_not_kept_and_the_key_is_free` | No row; `CompleteAsync` is false | the third rule of "What must hold" |

The migration of the index comes with test 6; `DatabaseTests` already refuses a model with no migration.

### 3. The removal in a request (I, `IdempotencyTests`, clock moved by the test)

The request that starts a removal is `{}` with another key: it is refused with 400, takes a key and creates no rental.

| # | Test | The client gets | Stored | Criterion |
|---|---|---|---|---|
| 14 | `With_no_worker_a_request_with_a_new_key_removes_the_expired_ones` | Its own answer | Expired row gone, by `Eventually` | 11 |
| 15 | `After_a_removal_a_valid_key_repeats_the_first_answer_and_an_expired_one_runs_again` | The replay, to the byte; after the key was removed, "Driver already has an active rental", with no `Idempotency-Replayed` | One rental | 2 |
| 16 | `An_operation_slower_than_its_claim_keeps_its_answer_when_a_removal_runs_in_between`: rental held, clock 61 seconds on, a removal seen done by an old row that goes, rental released | 201, and the repetition gets that 201 as a replay | One rental, answer kept | 3 |
| 17 | `When_the_removal_fails_the_answer_is_the_same_and_a_later_request_removes`: an interceptor fails the `DELETE` | The 201 as before, and its replay | The old row stays; it goes at the next new key once the failure ends | 8 |
| 18 | `A_removal_that_never_ends_holds_no_answer_and_gives_up_after_its_limit`: on the real web server (`OnTheWebServer()`), the `DELETE` waits until it is cancelled | The 201 while the removal is still waiting; the next request on the same client is answered too | The old row stays | 8 |
| 19 | (U) `IdempotencyMiddlewareTests`: the fake store gains the method. No new test: the default `HttpContext` does not run `OnCompleted` | | | |

`The_API_works_in_no_background_and_cannot_publish_even_with_a_broker_configured` (`StartupTests`) already proves the second half of criterion 11 and stays as it is.

### 4. The trips (I, `RentalCreationTripsTests`)

| # | Test | Criterion |
|---|---|---|
| 20 | `The_creation_of_a_rental_makes_exactly_these_trips_to_the_database`: not touched, green | 12 |
| 21 | `With_an_idempotency_key_it_makes_two_more_and_a_last_one_that_removes_expired_keys`: replaces the present test of the key. The list gains one entry at its end, which `DatabaseTrips` describes as `LOCK IdempotencyKeys` because the statement has `FOR UPDATE`. The last trip comes after the answer, so the test collects with `Eventually` until there are five and then compares. That no client waits for it is test 18 | 12 |

### 5. Which event goes (I, `OutboxTests`)

| # | Test | Criterion |
|---|---|---|
| 22 | `An_event_goes_when_the_time_after_it_was_sent_has_passed_and_one_that_waits_never_does`: sent before, exactly at and after the limit; waiting for years with 0 and with 50 attempts | 5 |
| 23 | `One_round_removes_no_more_events_than_its_limit_and_repeated_rounds_finish` | 9 |
| 24 | `With_removals_running_the_waiting_events_are_sent_in_the_order_they_were_stored`: as `Two_dispatchers_at_once...`, with a loop of removals whose limit is in the future, so that each event goes as soon as it is marked | 6 |
| 25 | `A_removal_works_while_a_dispatcher_holds_its_transaction_and_the_line_is_the_same`: inside `WithPendingAsync`, an old sent event goes and `ReadLineAsync` answers as before | 6 |
| 26 | `/health/outbox`: `A_removal_of_sent_events_changes_no_number` (`OutboxStateEndpointTests`) | 6 |

### 6. The service of the worker

| # | Test | Criterion |
|---|---|---|
| 27 | (U) `SentEventsRemovalServiceTests`: `A_full_round_is_followed_at_once_by_another_and_the_last_by_an_hour`; `A_removal_that_fails_is_tried_again_an_hour_later_and_removes` | 8, 9 |
| 28 | (U) Same class: `While_every_removal_fails_the_events_are_sent`: both services on the same fakes | 8 |
| 29 | `The_worker_hosts_the_dispatcher_of_the_outbox_and_the_consumer` (`WorkerTests`): the list gains `SentEventsRemovalService` | 5 |
| 30 | (B) `A_worker_that_starts_removes_the_events_sent_long_ago` (`MotorcycleNotificationTests`, `StartWorkerOfItsOwnAsync`) | 5 |
| 31 | (B) `An_event_delivered_again_after_its_row_was_removed_is_stored_as_one_notification`: register, wait for the notification and the mark, remove, publish the same event again, then a second motorcycle whose notification is awaited | 7 |
| 32 | (U) `Only_the_events_sent_longer_ago_than_the_setting_are_removed` (`SentEventsRemovalServiceTests`), with a setting that is not the default. Added after the review | 5 |
| 33 | (I) `A_request_removes_no_more_than_100_expired_keys_the_oldest_first_and_the_next_one_the_rest` (`IdempotencyTests`). Added after the review | 9 |

### Failures of the removal, in one place

| What happens | The client is answered | What is stored | Test |
|---|---|---|---|
| It waits and does not end | As before, before the removal; it is cancelled after 5 seconds | Rows stay until the next round | 18 |
| It fails, or the process stops half way | As before; one statement, so all of the round or nothing | The same | 17, 27 |
| It is repeated, or two run at once | As before | Each row goes once | 7, 12 |
| Its answer is lost after the rows went | As before; a warning is logged | Rows gone; the next round finds others | 17 covers the path: the code sees the same exception |
| A request needs the row it holds | The request waits for one statement and gets the key | The row of the request | 9 |

### Seen failing on purpose

After green, each break alone, with its red output in `evidence/`: the extra time left out (6, 16); `<=` turned round (6); no `LIMIT` (7, 23); `FOR UPDATE SKIP LOCKED` left out (8 or 12); the condition on `SentAt` replaced by `OccurredAt` (22); the `catch` of the callback and of the service removed (17, 27); the callback replaced by an `await` before the answer (18).

### Checks that are not tests

| Check | Expected | Criterion |
|---|---|---|
| `dotnet test MotorcycleRental/MotorcycleRental.sln` | All green | all |
| `node docs/issues/192-rental-creation-time/measure.mjs ... mode=run key=1 delay=14 pause=200`, on `main` and on the branch, and once without `key` | Same median time of the answer; one trip more with a key, none without. The pause keeps the trip after the answer out of the next request | 12 |
| `EXPLAIN` of the statement over 100,000 valid keys | Uses `IX_IdempotencyKeys_ExpiresAt` | supports the index |
| `bash docs/issues/162-migration-identity/local-transition-test.sh`, with "migrations in the history" changed from 8 to 9 (line 159). The number of tables, 7, does not change | PASS | the migration |
| `git diff --stat origin/main -- infra .github .claude` | Empty | 13 |
| `node docs/tools/check-artifacts.mjs` and `check-references.mjs` on the pages that cite changed files (`docs/diagnosis.md`, `docs/requirements-specification.md`, `docs/process.md`) | 0 problems, and the printed lines read | 14 |
| `result.md` states that no request to the public URL shows the change: the answers are the same, and nothing outside Azure reaches the published database. The proof is the tests, and the deploy after the merge has to pass, its migration included | Written | 15 |

### Files the coder may touch

- Code: `IIdempotencyStore.cs`, `IdempotencyStore.cs`, `IdempotencyMiddleware.cs`, `IdempotencySettings.cs`, `IOutboxRepository.cs`, `OutboxRepository.cs`, `OutboxSettings.cs`, `OutboxSetting.cs`, `Infrastructure/DependencyInjection.cs`, new `Infrastructure/Messaging/SentEventsRemovalService.cs`, `IdempotencyRecordConfiguration.cs`, one migration and the model snapshot (keep their line endings).
- Settings: `MotorcycleRental.Api/appsettings.json` (`RemoveAfterHours`). The worker states no `Outbox` value in its file today, so its default stays in code.
- Tests: the classes named above, new `SentEventsRemovalServiceTests.cs`, and `Support/Fakes.cs` (`FakeOutbox`).
- `docs/issues/162-migration-identity/local-transition-test.sh`, and the folder of this issue.

### Pages that change

| Page | Change |
|---|---|
| ADR 0008, ADR 0009 | A section "Addition of 2026-12-29" each: what is removed, when, where in each environment, the setting, the options left. ADR 0009 also states the trip after the answer and that the last keys wait for the next one |
| `README.md` | Table of settings (two rows); "As três chaves `Outbox`" becomes four and "As duas `Idempotency`" three; line 204 (sent events) and line 304 (expired keys) say what removes them, when and where; the row of `RemoveAfterHours` says it must be longer than the slowest operation |
| `docs/roadmap-andamento.md` | PA-22 CLOSED by #268; PA-28 CLOSED for the keys, OPEN for the two headers; the entry of the task; the rows of T11 and T15 in "Reviewer observations" say what #268 resolved; new PA-66 |
| `docs/milestones.md` | D142, D143 |
| `docs/risk-analysis.md` | One dated line in section 6: the growth was a cost written in the two ADRs, so no row is added and no rating changes. RK-42 is not used |
| `docs/roadmap.html`, `docs/roadmap.md` | #268 closed |

`docs/process.md`, `docs/requirements-specification.md` and `docs/architecture-review.md` do not say that rows stay, so their text does not change; only a line reference that moved.

**PA-66**, open: when no request with a new key arrives, the last expired keys stay. The table does not grow meanwhile, but those answers are kept longer than 48 hours. Chosen: leave. Other option: the worker removes them too, when #23 publishes it (cost: one more call in its service).

## Not confirmed

Answered before the code, from the source of aspnetcore release/10.0 and the documentation and source of PostgreSQL 16:

1. Kestrel and the server in memory run `OnCompleted` after the answer was delivered; in memory the client gets it before the callback ended, so a test waits for the effect (`Eventually`).
2. Callbacks run last registered first. The scope of the request is disposed by an `OnCompleted` registered at the first read of `RequestServices`, so a scoped service lives in a callback only if that read came before. `IdempotencyMiddleware` takes `IIdempotencyStore` as a parameter of `InvokeAsync`, which reads it: no scope of its own is needed.
3. The next request of the same HTTP/1.1 connection waits for the callback. In memory an exception of the callback aborts the answer: all are caught inside it.
4. `RequestAborted` is not used for the removal: whether it can already be cancelled there was not confirmed.
5. `FOR UPDATE SKIP LOCKED` reads the condition again on the new version; an uncorrelated `ARRAY(subquery)` is evaluated once; `INSERT ... ON CONFLICT` that waited for a removed row inserts.
