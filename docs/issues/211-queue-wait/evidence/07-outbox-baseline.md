Baseline of the outbox (perf/outbox-baseline.sh) on the branch, 2026-12-28, from a copy that names containers made for the run.

## Outbox under a small load

| Part | Load | Events | Until sent (ms): median / p95 / largest | Until notified (ms): median / p95 / largest | Largest waiting | Largest age (s) | Line empty after the last registration (s) |
|---|---|---|---|---|---|---|---|
| Steady, low | 2 per second for 60 s | 121 | 541 / 1001 / 1037 | 540 / 989 / 1036 | 2 | 0 | – |
| Steady, near the batch | 20 per second for 60 s | 1201 | 539 / 994 / 1322 | 539 / 993 / 1321 | 28 | 1 | – |
| Burst | 200, one user, one after the other | 200 | 768 / 833 / 846 | 767 / 832 / 845 | 135 | 0 | 0.71 |

Idle: the database logged 295 statements of the worker, 59 rounds of polling, in 60 s with no load.

Checks: 1522 events, each tried once, published once and with one stored notification.

Conditions:

- Date: 2026-12-28 04:45 UTC
- Commit: 2324a98
- Machine: AMD Ryzen 5 5600 6-Core Processor, 12 logical processors, 32 GB of memory, Windows_NT 10.0.26300
- Docker (PostgreSQL, RabbitMQ and k6 run in it): 28.3.2 with 6 processors and 7.8 GiB
- API and worker: Release build, .NET SDK 10.0.405, on the machine, outside Docker
- PostgreSQL: 16.16
- RabbitMQ: 3.13.7
- k6: grafana/k6:2.4.0
- Outbox: PollingIntervalSeconds 1, BatchSize 20, MaxRetryDelaySeconds default
- Limit of requests of the API, raised for the run: 1000000 per minute


## The burst, main against the branch, in turns

Same containers, the other parts reduced to 5 s. Milliseconds: median / 95th percentile / largest, until notified. The sixth
run, of the branch, was cut by a time limit of the command.

| Round | main | branch |
|---|---|---|
| 1 | 427 / 541 / 543 | 520 / 545 / 550 |
| 2 | 528 / 584 / 587 | 191 / 219 / 222 |
| 3 | 659 / 704 / 711 | not run |
