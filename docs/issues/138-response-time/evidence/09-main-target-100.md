Run 52024187620 of response-time.yml on main (workflow_dispatch, target 100), right after the deploy of 69747d5. Job: failure (k6 exit 99: threshold of server_create_rental crossed).

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 85.0 | 118.1 | 100 | met |
| Sign up a driver | 30 | 62.5 | 88.5 | 100 | met |
| Create a rental | 30 | 100.5 | 153.9 | 100 | missed |
| Simulate the return | 30 | 69.6 | 98.8 | 100 | met |
| Return | 30 | 74.6 | 112.5 | 100 | met |

First request answered in 0.2 s; the instance was already running; cold start not measured in this run.

First iteration, not in the percentiles (server ms): Register a motorcycle 3189.2; Sign up a driver 491.2; Create a rental 1462.1; Simulate the return 265.7; Return 176.3.

- Date: 2026-12-26T23:23:55.596Z
- Image of the API (commit): 69747d52c2c0732a2b0552379ace7b20f8234f7d
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

