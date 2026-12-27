## Outbox under a small load

| Part | Load | Events | Until sent (ms): median / p95 / largest | Until notified (ms): median / p95 / largest | Largest waiting | Largest age (s) | Line empty after the last registration (s) |
|---|---|---|---|---|---|---|---|
| Steady, low | 2 per second for 60 s | 120 | 520 / 980 / 1024 | 519 / 979 / 1023 | 2 | 0 | – |
| Steady, near the batch | 20 per second for 60 s | 1201 | 515 / 977 / 1035 | 514 / 976 / 1034 | 22 | 1 | – |
| Burst | 200, one user, one after the other | 200 | 438 / 473 / 474 | 437 / 472 / 472 | 140 | 0 | 0.47 |

Idle: the database logged 300 statements of the worker, 60 rounds of polling, in 60 s with no load.

Checks: 1521 events, each tried once, published once and with one stored notification.

Conditions:

- Date: 2026-12-27 04:21 UTC
- Commit: 393eb9e
- Machine: AMD Ryzen 5 5600 6-Core Processor, 12 logical processors, 32 GB of memory, Windows_NT 10.0.26300
- Docker (PostgreSQL, RabbitMQ and k6 run in it): 28.3.2 with 6 processors and 7.8 GiB
- API and worker: Release build, .NET SDK 10.0.405, on the machine, outside Docker
- PostgreSQL: 16.16
- RabbitMQ: 3.13.7
- k6: grafana/k6:2.4.0
- Outbox: PollingIntervalSeconds 1, BatchSize 20, MaxRetryDelaySeconds default
- Limit of requests of the API, raised for the run: 1000000 per minute

