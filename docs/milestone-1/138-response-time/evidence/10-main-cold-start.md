Run 52024515671 of response-time.yml on main (workflow_dispatch, target 100, wait_for_zero=true). Job: failure (k6 exit 99: thresholds of server_create_rental, server_register_motorcycle and server_sign_up crossed).

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 101.8 | 159.7 | 100 | missed |
| Sign up a driver | 30 | 100.7 | 159.5 | 100 | missed |
| Create a rental | 30 | 114.4 | 183.7 | 100 | missed |
| Simulate the return | 30 | 58.9 | 121.5 | 100 | met |
| Return | 30 | 81.9 | 192.9 | 100 | met |

No replica was running before the first request. cold start: 23.8 s.

First iteration, not in the percentiles (server ms): Register a motorcycle 658.5; Sign up a driver 925.6; Create a rental 1417.4; Simulate the return 237.5; Return 142.1.

- Date: 2026-12-26T23:34:32.295Z
- Image of the API (commit): 69747d52c2c0732a2b0552379ace7b20f8234f7d
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

