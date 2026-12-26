Run 52025706486 of response-time.yml on main (workflow_dispatch, target_ms=1, set too low on purpose), started about two minutes after the end of the run before it. Job: failure (k6 exit 99), as intended.

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 55.4 | 78.4 | 1 | missed |
| Sign up a driver | 30 | 64.0 | 98.7 | 1 | missed |
| Create a rental | 30 | 85.3 | 110.2 | 1 | missed |
| Simulate the return | 30 | 19.5 | 41.9 | 1 | missed |
| Return | 30 | 39.8 | 62.2 | 1 | missed |

First request answered in 0.1 s; the instance was already running; cold start not measured in this run.

First iteration, not in the percentiles (server ms): Register a motorcycle 41.2; Sign up a driver 39.9; Create a rental 42.7; Simulate the return 14.8; Return 29.4.

- Date: 2026-12-26T23:37:18.325Z
- Image of the API (commit): 69747d52c2c0732a2b0552379ace7b20f8234f7d
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

