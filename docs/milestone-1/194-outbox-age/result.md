# Issue #194: result

## What was done

- `GET /health/outbox` answers the state of the line of the outbox: `waiting` (events not yet sent), `oldestAgeSeconds` (the age of the first one in the order of sending, zero when nothing waits) and `oldestAttempts`. The API answers it, so it works when no worker runs. It is not part of `/health/ready`: a late outbox does not make the API unready.
- One trip to the database, served by the index of the waiting events, with no lock: it answers while the dispatcher holds its transaction.
- The dispatcher logs, at each round in which something waits, the age and the attempts of the oldest event before it sends; the round already has the list, so no query is added.
- ADR 0008 gained a dated section: the events stay found by polling, why, and the measurable signs that would make change data capture worth its cost, with what it would add to operate. The accepted text is untouched.
- The README says how to read the three values.

## How to read it

| What is seen | What it means |
|---|---|
| waiting 0, age 0 | nothing waits |
| old, 0 attempts | nobody is trying: no worker (or a first long round still running) |
| old, many attempts | trying and failing: the broker, or an event that cannot be sent |
| many waiting, young | a burst being sent |

## Proof

| Criterion | Proof |
|---|---|
| No waiting event: count 0, age 0 | `OutboxStateEndpointTests.With_no_waiting_event_the_count_and_the_age_are_zero`, `OutboxStateTests` |
| Worker stopped, one motorcycle registered: the age grows, the attempts stay 0 | `With_no_worker_the_age_of_a_registration_grows_the_attempts_stay_zero_and_the_API_stays_ready`: the test reads the `OccurredAt` of the row, moves the clock and requires the exact seconds |
| Broker unreachable, worker running: the attempts grow | `MotorcycleNotificationTests.With_the_broker_stopped_the_attempts_of_the_oldest_event_grow_and_the_readiness_tells_only_of_the_broker`; born green, seen failing by the reviewer with the read forced to 0 attempts |
| `/health/ready` as before in the three cases | the same tests: 200, 200 and 503 (the broker, as before) |
| ADR 0008 names the measurable signs for change data capture | the section of 2026-12-27, four sources of PostgreSQL read by the reviewer |
| Verified at the public URL | `evidence/05-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator: 418 unit and 313 integration pass (baseline 412 and 303). With the order of the query inverted by the orchestrator, the test of the line failed. Characterization identical to `main`. No migration; `RentalCreationTripsTests` untouched.

## Review

Approved at the first reading. The reviewer held a transaction like the one of the dispatcher and saw the read answer in half a second with the committed state; ran the API in a zone other than UTC and found no shift of the age; fired 150 calls in a row and saw none limited.

## Differences from the plan

- The log of the round is proven by a unit test and once against the real database through the dispatcher, not through the host of the worker.

## Found and not changed

- The count walks every waiting row at each call, and the address is public and outside the limit of requests. Measured by the reviewer: 1.8 ms with 5,000 waiting, 16.7 ms with 50,000, 232 ms with 500,000. No harm at the size of this project; where no worker runs the line only grows (open point PA-45).
- Attempts are stored at the end of a round, so during a long first round "old with 0 attempts" looks like "no worker". Stated in the README and in the ADR.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-45 (the address is public and its count grows with the line; any failure of the read answers 503), PA-46 (the README of the ADRs says an accepted decision is never edited, and three ADRs now carry a dated section).
