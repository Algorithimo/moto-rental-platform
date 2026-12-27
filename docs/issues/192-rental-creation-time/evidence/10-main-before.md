Run 52046479184 of response-time.yml on main (workflow_dispatch, target 100), before the merge of #192: the image of 55d194f, with the lock of #188 in the creation of a rental (7 trips to the database). Job: failure (the threshold of the creation of a rental crossed).

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 94.9 | 113.9 | 100 | met |
| Sign up a driver | 30 | 71.5 | 90.0 | 100 | met |
| Create a rental | 30 | 174.3 | 212.5 | 100 | missed |
| Simulate the return | 30 | 39.0 | 67.4 | 100 | met |
| Return | 30 | 94.1 | 129.0 | 100 | met |

No replica was running before the first request. cold start: 46.4 s.

First iteration, not in the percentiles (server ms): Register a motorcycle 620.1; Sign up a driver 204.3; Create a rental 400.7; Simulate the return 64.1; Return 63.0.

- Date: 2026-12-27T02:50:53.028Z
- Image of the API (commit): 55d194fc3daab2f40c14f73c6f69c3a9e03a4bfe
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

