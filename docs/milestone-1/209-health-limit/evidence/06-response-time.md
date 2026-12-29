Workflow "Response time" on `main`, run 52187225925, about three minutes after the deploy: it ran to the end, with 30 samples of each endpoint and no request refused by the limit. The sign-up of a driver missed the target of NFR-16 in this run; a run right after a deploy answers slower (`CLAUDE.md`, "Commands"), and this issue does not touch that endpoint.

## Response time of the happy path (NFR-16)

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 30 | 81.0 | 116.6 | 100 | met |
| Sign up a driver | 30 | 135.6 | 174.1 | 100 | missed |
| Create a rental | 30 | 85.4 | 111.6 | 100 | met |
| Simulate the return | 30 | 39.1 | 94.9 | 100 | met |
| Return | 30 | 90.9 | 117.2 | 100 | met |

First request answered in 0.2 s; the instance was already running; cold start not measured in this run.

First iteration, not in the percentiles (server ms): Register a motorcycle 3169.7; Sign up a driver 474.3; Create a rental 1672.9; Simulate the return 191.5; Return 132.4.

- Date: 2026-12-27T23:22:27.267Z
- Image of the API (commit): 9c9d86195f90f9d2f6ca6a2912aef8589d5613bc
- Load: one virtual user, 30 iterations, 3.75 s of pause after each, to stay under 100 requests per minute; before them, one warm-up iteration that is not sampled
- Server time is the `Server-Timing` header of the API; client time adds the network and is for information. Where the machine that sends the requests is, relative to the API, is not known.

