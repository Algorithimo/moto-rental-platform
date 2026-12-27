## Outbox under a small load

| Part | Load | Events | Until sent (ms): median / p95 / largest | Until notified (ms): median / p95 / largest | Largest waiting | Largest age (s) | Line empty after the last registration (s) |
|---|---|---|---|---|---|---|---|
| Steady, low | 2 per second for 60 s | 121 | 2621 / 4805 / 5103 | 2620 / 4801 / 5094 | 11 | 5 | – |
| Steady, near the batch | 20 per second for 60 s | 1201 | 2534 / 4792 / 5072 | 2533 / 4790 / 5071 | 103 | 5 | – |
| Burst | 200, one user, one after the other | 200 | 1275 / 1289 / 1303 | 1274 / 1288 / 1300 | 200 | 1 | 1.27 |

Idle: the database logged 60 statements of the worker, 12 rounds of polling, in 60 s with no load.

Checks: 1522 events, each tried once, published once and with one stored notification.

Conditions:

- Date: 2026-12-27 04:09 UTC
- Commit: 98d0ff7
- Machine: AMD Ryzen 5 5600 6-Core Processor, 12 logical processors, 32 GB of memory, Windows_NT 10.0.26300
- Docker (PostgreSQL, RabbitMQ and k6 run in it): 28.3.2 with 6 processors and 7.8 GiB
- API and worker: Release build, .NET SDK 10.0.405, on the machine, outside Docker
- PostgreSQL: 16.16
- RabbitMQ: 3.13.7
- k6: grafana/k6:2.4.0
- Outbox: PollingIntervalSeconds 5, BatchSize 20, MaxRetryDelaySeconds default
- Limit of requests of the API, raised for the run: 1000000 per minute

