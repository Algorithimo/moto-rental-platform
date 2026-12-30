# Baseline of the outbox under a small load

What it is for: to compare a change to how the events of the outbox are found or sent (change data capture, for example, see [ADR 0008](adr/0008-transactional-outbox.md)) with a number. The numbers of this page are of 2026-12-27. It is not a target and it says nothing about capacity. Issue #195.

## Run it

From the repository root, with Docker running, the .NET 10 SDK, Node, `MotorcycleRental/.env` written (`bash MotorcycleRental/init-env.sh`) and `postgres` and `rabbitmq` of the Compose file up:

```bash
bash perf/outbox-baseline.sh my-run.md
```

It takes about five minutes. It builds the API and the worker, runs them against a database and a RabbitMQ virtual host of their own, removes both at the end, and exits with an error when a check fails (an event lost, not sent, sent twice or not notified once). Settings are at the top of [the script](../perf/outbox-baseline.sh); compare runs made with the same ones, on the same machine, with nothing else busy.

## Recorded runs

2026-12-27, two runs of the same code (commit `03ee8b0`). Full reports with their conditions: [run 1](milestone-1/195-outbox-baseline/evidence/run1.md), [run 2](milestone-1/195-outbox-baseline/evidence/run2.md).

Conditions: AMD Ryzen 5 5600 (6 cores, 12 logical processors), 32 GB of memory, Windows 11; Docker 28.3.2 with 6 processors and 7.8 GiB, running PostgreSQL 16.16, RabbitMQ 3.13.7 and k6 2.4.0; API and worker in Release with .NET SDK 10.0.405, outside Docker. Outbox: polling interval 1 s, batch of 20, default largest wait between retries. The limit of requests of the API was raised to 1,000,000 a minute for the run.

Times in milliseconds are median / 95th percentile / largest. "Sent" is from `OccurredAt` of the event to `SentAt`; "notified", from `OccurredAt` to the stored notification.

| Part and measure | Run 1 | Run 2 |
|---|---|---|
| **2 per second for 60 s** (events) | 121 | 121 |
| Sent | 534 / 998 / 1039 | 533 / 986 / 1041 |
| Notified | 532 / 987 / 1038 | 532 / 982 / 1039 |
| Largest number waiting; largest age (s) | 3; 1 | 2; 0 |
| **20 per second for 60 s** (events) | 1201 | 1200 |
| Sent | 518 / 977 / 1034 | 524 / 983 / 1177 |
| Notified | 517 / 976 / 1032 | 521 / 982 / 1175 |
| Largest number waiting; largest age (s) | 22; 1 | 26; 1 |
| **Burst of 200, one user** (events) | 200 | 200 |
| Sent | 229 / 296 / 307 | 247 / 273 / 278 |
| Notified | 227 / 295 / 305 | 246 / 272 / 277 |
| Largest number waiting; largest age (s) | 68; 0 | 78; 0 |
| Line empty after the last registration (s) | 0.24 | 0.25 |
| **Idle, 60 s**: statements of the worker (rounds) | 295 (59) | 295 (59) |

It tells a difference: with `POLLING_INTERVAL_SECONDS=5` the delay of the 2 per second part became 2621 / 4805 / 5103 ms, the burst left 200 waiting, and the idle minute had 60 statements in 12 rounds ([run 3](milestone-1/195-outbox-baseline/evidence/run3-interval-5s.md)).

## What the numbers say, and do not

- At a steady rate the delay is the wait for the next round: the median is about half of the interval and the largest about one interval. A change that does not poll should move these.
- The steady rates repeat within a few tens of milliseconds. A third run of the same code, made right after the test suite ([run 4](milestone-1/195-outbox-baseline/evidence/run4-after-test-suite.md), commit `e884f3b`, which changes no code of `03ee8b0`), gave 520 / 980 / 1024 and 515 / 977 / 1035 ms until sent. Across the three, medians and 95th percentiles differed by up to 18 ms and the largest by up to 143 ms.
- The burst does not repeat as well: in that third run it gave 438 / 473 / 474 ms and 0.47 s until the line was empty, against 229 to 247 ms (median) and 0.24 to 0.25 s in the two runs of the table, close to twice. Compare a future change (change data capture, for example) by the steady parts, or repeat the burst several times. Why it differed was not measured.
- "Notified" can be a millisecond or two shorter than "sent": `SentAt` is taken after the broker confirmed the message, and the consumer may already have it by then.
- The burst has its own length, which depends on how fast the API answers one user; its times are not comparable with those of the steady parts. "Line empty" is read from the database, from the last `OccurredAt` of the burst to its last `SentAt`.
- "Waiting" and "age" are samples of `GET /health/outbox`, five a second, in whole seconds; an event sent by a round that has not ended still counts as waiting.
- Each idle round is five statements: the reset of the pooled connection, begin, the lock, the query and commit.
- Local, on one machine shared by the load, the API, the worker, the database and the broker. Nothing here is about the published environment, where no worker runs until #23. How many events a second the dispatcher can send was not measured.
