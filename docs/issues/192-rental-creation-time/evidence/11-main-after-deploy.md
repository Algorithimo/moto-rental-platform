Run 52047398413 of response-time.yml on main (workflow_dispatch, target 100), minutes after the deploy of 14db186 (the merge of #192; 2 trips). Job: failure (the threshold of the return crossed).

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 95.9 | 147.9 | 100 | met |
| Sign up a driver | 30 | 84.9 | 131.5 | 100 | met |
| Create a rental | 30 | 85.7 | 140.5 | 100 | met |
| Simulate the return | 30 | 34.3 | 115.1 | 100 | met |
| Return | 30 | 109.4 | 205.7 | 100 | missed |

First request answered in 0.2 s; the instance was already running; cold start not measured in this run.

First iteration, not in the percentiles (server ms): Register a motorcycle 3747.6; Sign up a driver 463.3; Create a rental 1544.0; Simulate the return 239.2; Return 95.2.

- Date: 2026-12-27T02:59:27.802Z
- Image of the API (commit): 14db186fe5c76423ce5f26dd49ff7f155810ce25
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

