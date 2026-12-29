# 0010. The response time is measured by k6, from the time the API states in each answer

- Status: accepted under the owner's standing instruction; to be confirmed at the gate of the phase
- Date: 2026-12-26
- Decided by: the recommended options were taken without waiting for the owner; the other options and their cost are below
- Issue: #138

## Context and problem

NFR-16 asks for 100 ms of server time, 95th percentile, for each endpoint of the happy path of the published API, with the instance running; the first request after a scale to zero is reported apart (decision D20). Nothing measures it. What sends the requests, and where does the server time come from?

## Decision drivers

- The path is chained: the rental needs the identifiers of the motorcycle and of the driver, the return needs the one of the rental.
- One run gives the numbers and fails when the target is missed.
- It runs on demand, in the pipeline, with no new service to pay for ([ADR 0002](0002-azure-services-and-cost.md)).
- It stays under the limit of requests of the API: one virtual user, about 150 requests, no load test.

## Decision

**[k6](https://k6.io), one virtual user** (`perf/response-time.js`), run by the workflow `.github/workflows/response-time.yml`, on demand only. **The server time is read from the header `Server-Timing: app;dur=<milliseconds>`**, which the API now sends with every answer that passes its request log (`RequestLoggingMiddleware`), set as the answer starts.

| # | Question | Chosen | Left, and what it costs to change |
|---|---|---|---|
| 1 | Tool | k6 | See below. To change: rewrite one script of about 150 lines; the report reads a JSON file |
| 2 | Source of the server time | The `Server-Timing` header | The logs of the ingress, or the time the client sees. See below |
| 3 | What the time covers | From the request log of the application to the start of the answer | The whole answer sent: a header cannot state what happens after it left. The answers of this path are one small JSON body |
| 4 | Who gets the header | Every client, on every answer of the pipeline of the application (Swagger was served before it and had none; since #256, 2026-12-28, the document and its page pass the pipeline and have it) | Only with a key or a setting: hides the number from strangers, and is one more thing to configure. To change: one condition |
| 5 | When it runs | By hand | On a schedule: spends the free allowance and leaves records in the published database at each run |
| 6 | The first request | Timed apart (`/health/ready`), called a cold start only when no replica was running before it | Always called a cold start: would be false when the app was already up |
| 7 | What the percentiles leave out | One warm-up iteration of the path, reported apart. D20 reads the target "with the instance running": an instance that has not yet answered each endpoint is still starting. In a freshly started local API the first iteration was far above the target and the next ones far below ([evidence](../milestone-1/138-response-time/evidence/07-local-target-100.txt)) | No warm-up: one slow sample in 30 does not move the p95, but the first request would sit among the samples of a run with few iterations. More warm-up iterations: more records left. To change: one call in the setup of the script. **The owner confirms this reading** |

## Pros and cons of the options for the tool

### k6

- Good: a script with variables chains the requests; custom trends keep one series for each endpoint; a threshold on a percentile makes the run exit with another code than zero.
- Good: an official action installs it.
- Bad: one more tool, with its own JavaScript runtime (not Node), and the report is written by a second script.
- Cost: no money. License AGPL-3.0; it is run, not changed or distributed.

### A plain script in Node

- Good: Node is already on the runner and there is nothing to install; the scenario of the characterization already chains this path with `fetch`; one language for the script and the report.
- Bad: the percentile, the threshold and the exit code are code of ours, with tests of ours. For about 150 requests from one user that is some tens of lines.
- Cost: no money, no dependency.

This option is close to the chosen one at this size. k6 was kept because percentiles and thresholds are not written by us, and because a later load test (out of scope today) would use the same tool.

### hey, oha, vegeta

- Good: one command for a percentile of one address.
- Bad: their documentation describes addresses and bodies given in advance, not a value of one answer used in the next request, which this path needs.
- Cost: no money.

### NBomber

- Good: scenarios in C#, the language of the project.
- Bad: not free for use by an organization: it needs a paid license.

## Pros and cons of the options for the server time

### The `Server-Timing` header

- Good: the number arrives with the answer it describes; a standard header, also shown by the tools of a browser; no access to Azure to read it.
- Bad: it is a change in the product, and it tells anyone how long the server worked, which helps whoever studies the server by its times.
- Bad: it does not include what the ingress and the server spend before the application sees the request.

### The table `ContainerAppHTTPLogs` of the ingress

- Good: no change in the API; `RequestDuration` is measured outside the application, by the ingress.
- Bad: it has to be queried in the workspace after the run, and resource logs of Azure usually take 3 to 10 minutes to arrive; the run would wait, and each request would have to be found again.

### The time of the client

- Good: nothing to change.
- Bad: it includes the network between the runner and the region, which is not what D20 says. It is kept next to the server time, for information.

## Consequences

- Good: one run of a workflow gives the table and fails on a missed target.
- Bad: each run leaves in the published database one motorcycle, one driver and one rental for each iteration, marked `perf-`; the API cannot delete drivers or rentals.
- Bad: 30 samples of each endpoint: k6 takes the 95th percentile at position 0.95 × 29 = 27.55 of the sorted times, between the third and the second slowest. One slow request does not move it; two can miss the target.
- Neutral: what the application does only once (compiled code, first connection to the database) is paid by the warm-up iteration, so the percentiles say nothing about the first request of each endpoint after a start; the report shows those times apart.
- Bad: the warm-up leaves one motorcycle, one driver and one rental more.

## Sources

Read on 2026-12-26.

- k6, a failed threshold ends the run with a code other than zero, and `p(N)` on a trend: https://grafana.com/docs/k6/latest/using-k6/thresholds/
- k6, how a percentile of a trend is computed (`TrendSink.P`, linear interpolation), read at version 2.4.0: https://github.com/grafana/k6/blob/v2.4.0/metrics/sink.go
- k6 license: https://github.com/grafana/k6/blob/master/LICENSE.md
- The action that installs it: https://github.com/grafana/setup-k6-action
- hey: https://github.com/rakyll/hey ; oha: https://github.com/hatoo/oha ; vegeta: https://github.com/tsenart/vegeta
- NBomber license: https://nbomber.com/docs/getting-started/license/
- `Server-Timing`: https://www.w3.org/TR/server-timing/
- `ContainerAppHTTPLogs`: https://learn.microsoft.com/en-us/azure/azure-monitor/reference/tables/containerapphttplogs
- Time for logs of Azure to arrive: https://learn.microsoft.com/en-us/azure/azure-monitor/logs/data-ingestion-time
- What was run here: [the local runs](../milestone-1/138-response-time/evidence/) named in the [plan](../milestone-1/138-response-time/plan.md).
