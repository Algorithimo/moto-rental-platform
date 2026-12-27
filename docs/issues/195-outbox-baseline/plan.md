# Issue #195: plan

Approach: `verification` (performance baseline). The deliverable is a measurement that can be run again and a short page with its numbers. No production code changes, so there is no BDD scenario; the module that computes the numbers has logic and gets its tests first.

## Where it runs

Locally only, never against a public URL. The API and the worker are started from their Release binaries, as `docs/issues/004-dotnet10/run.sh` does, against the `postgres` and `rabbitmq` of the Compose file. The Compose services `api` and `worker` were not used: they point at the development database, and running them would rebuild the images and take the container names of the development stack.

The run has a database of its own (`motorcycle_rental_outbox_baseline`) and a virtual host of its own in RabbitMQ (`outbox-baseline`), both created and removed by the script. The virtual host was added to the design: the queue of the development stack may hold messages, and a worker of the run would store notifications for them.

## Sizes and why

With the polling interval at 1 s and the batch at 20, a round sends at most 20 events, and a full batch is followed by the next round with no wait.

| Part | Size | Why |
|---|---|---|
| Warm-up | 10 registrations, not in the table | the first request pays what the processes do only once |
| Steady, low | 2 per second for 60 s | well below what a round sends: each round carries about 2 |
| Steady, near the batch | 20 per second for 60 s | about one full batch per polling interval |
| Burst | 200 registrations, one user, one after the other | ten batches, as fast as one user sends them |
| Idle | 60 s with no load | the cost of the polling |

The limit of requests of the API is raised for the run (`RateLimit__PermitsPerMinute`), by environment variable. No setting file changes.

## What is measured, and how

- Delay of each event: `SentAt - OccurredAt` of the row of `OutboxMessages`. End to end: `ProcessedAt` of the row of `MotorcycleEvents` minus the same `OccurredAt`. Median, 95th percentile (nearest rank) and largest.
- Largest `waiting` and `oldestAgeSeconds` of `GET /health/outbox`, read by k6 five times a second during each part (the burst is too short for once a second).
- Burst: from the last registration stored (`OccurredAt`) to the last event sent (`SentAt`). Both are read on the clock of one machine; the time of the answer as k6 sees it is on the clock of the virtual machine of Docker, and was not mixed with it.
- Idle: statements the database logs in 60 s, with `log_statement=all` set on the database of the run only, and a worker started after it. The API is stopped. `pg_stat_statements` is not loaded in the container and loading it would restart the server.

## Verification list

| Check | Command | Expected | Kept in |
|---|---|---|---|
| The module | `node --test perf/outbox-baseline.test.mjs` | all pass; seen failing before the module exists | `evidence/01-module-red.txt` |
| First run | `bash perf/outbox-baseline.sh <report>` | exit 0, checks pass, a table | `evidence/run1.md`, `evidence/run1.json` |
| Second run, same code | the same | exit 0, a table next to the first | `evidence/run2.*` |
| Tells a difference | `POLLING_INTERVAL_SECONDS=5 bash perf/outbox-baseline.sh <report>` | the delay grows | `evidence/run3-interval-5s.*` |
| Nothing changed | `dotnet test MotorcycleRental/MotorcycleRental.sln` | 418 unit, 313 integration | `evidence/02-checks.txt` |
| Artifacts | `node docs/tools/check-artifacts.mjs` | 0 problems | `evidence/02-checks.txt` |

A run fails (exit code other than 0) when: a registration is not answered with 201; an accepted registration has no event; an event is not sent, was tried more than once or was not published exactly once (lines of the log of the worker); an event has not exactly one stored notification; a part has no events.
