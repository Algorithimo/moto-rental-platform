# Plan of #194: how long the oldest event has been waiting in the outbox

## Practice

TDD, as the issue names: code with logic and no business scenario. BDD was not considered worth its cost: there is one actor (who operates) and the cases are values of a read.

## Design

1. **Read.** A method of `IOutboxRepository` returns the state of the line in one command: the number of waiting events and, of the first one in the order of `Position`, its `OccurredAt` and `Attempts`. It takes no lock and is served by the partial index `IX_OutboxMessages_Pending`.
2. **Meaning, in the application.** `OutboxState`: `Waiting`, `OldestAge` (zero when nothing waits, never negative) and `OldestAttempts`, built from what was read and the clock (`TimeProvider`, UTC).
3. **API.** `GET /health/outbox` answers `{ waiting, oldestAgeSeconds, oldestAttempts }`, whole seconds rounded down. It is not a health check and not part of `/health/ready`; not limited, not in the Swagger document; 503 when the database does not answer.
4. **Worker.** Each round in which an event waits writes one line with the age of the oldest and its attempts, before sending. No query is added to the round, so the count is not in the line.
5. ADR 0008 gains a dated section; README says what the three values mean.

## Test list, in order

| # | Level | Test |
|---|---|---|
| 1 | unit, application | no waiting event: count 0, age 0, attempts 0 |
| 2 | unit, application | age is the clock minus `OccurredAt` of the first of the line, attempts are its own; a clock behind `OccurredAt` gives zero |
| 3 | integration, database | sent events are not counted; the first is by `Position`, not by date; the read is one trip and answers while the dispatcher holds its transaction |
| 4 | integration, API alone | `/health/outbox`: nothing waiting is zeros; with one motorcycle registered the age grows between two reads and attempts stay 0; `/health/ready` still 200; `Server-Timing` present |
| 5 | integration, API | not limited, not in the Swagger document, 503 with an unreachable database |
| 6 | integration, broker stopped | with the worker running, the attempts of the oldest event grow between two reads; `/health/ready` answers 503 as before, because of the broker |
| 7 | unit and integration, worker | a round writes the age and attempts of the oldest before sending; nothing when nothing waits |

Refined from the five of the issue: the clock-behind case, one trip, the answer while the dispatcher works, and the limiter, Swagger and 503 cases were added. The log is proved in unit tests (exact values) and once against the real database.

**Clock in test 4.** The clock of `ApiFixture` is fixed (2030) and `OccurredAt` is written with the system time, so it cannot show an age that grows. The test reads through a host of its own with a clock it moves by hand, starting at the real time: no sleep.

## What could be questioned in the design

- The age mixes two clocks: `OccurredAt` comes from the application that registered, the "now" from the one that answers (the API or the worker). A skew between machines shows in the age. Accepted: the delays that matter are of minutes; the clamp keeps it from being negative.
- `count(*)` reads every waiting row. The partial index keeps sent rows out, but a very long line makes this read longer. Accepted for the size of the project; the address is not limited by the rate limiter.
- `OccurredAt` is the time of the event, not of the commit; the difference is the time of one transaction.
