Run 52047652723 of response-time.yml on main (workflow_dispatch, target 100), started right after the run before it, the same image and the same process. Job: success.

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 46.7 | 86.5 | 100 | met |
| Sign up a driver | 30 | 47.2 | 86.7 | 100 | met |
| Create a rental | 30 | 42.4 | 82.1 | 100 | met |
| Simulate the return | 30 | 18.4 | 71.5 | 100 | met |
| Return | 30 | 44.5 | 84.3 | 100 | met |

First request answered in 0.1 s; the instance was already running; cold start not measured in this run.

First iteration, not in the percentiles (server ms): Register a motorcycle 40.7; Sign up a driver 45.2; Create a rental 30.9; Simulate the return 14.0; Return 29.2.

- Date: 2026-12-27T03:02:01.960Z
- Image of the API (commit): 14db186fe5c76423ce5f26dd49ff7f155810ce25
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

