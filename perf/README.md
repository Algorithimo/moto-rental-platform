# Response time of the happy path

Measures NFR-16: 100 ms of server time, 95th percentile, for each endpoint of the happy path (register a motorcycle, sign up a driver, create a rental, simulate the return, return). The decision is [ADR 0010](../docs/adr/0010-response-time-measurement.md). One virtual user; it is not a load test.

| File | What it is |
|---|---|
| `response-time.js` | The k6 script: walks the path, reads `Server-Timing`, fails on a missed target, on an unexpected status and on a missing header |
| `endpoints.json` | The endpoints and the status each must answer |
| `report.mjs` | Writes the report in Markdown from the summary of k6; exit code 1 when the measurement is not complete |
| `report.test.mjs` | `node --test perf/report.test.mjs` |

**Warm-up.** Before the iterations that count, the script walks the path once. Those requests are no sample and judge nothing; their server times are in the report on their own line. With 30 iterations the p95 lies between the third and the second slowest time: one slow request does not move it, two can.

**Every run leaves data behind.** Each iteration, the warm-up included, registers a motorcycle, a driver and a rental, and sends a licence photo (a rental asks for it; it is no endpoint measured), and the API cannot delete drivers or rentals. The identifiers of the motorcycles start with `perf-`; the drivers are named `perf driver`.

**A person for each iteration.** Since #29 one person is one driver, and each iteration signs a driver up. So the script asks the [test issuer](../docs/tools/test-issuer.mjs) for the tokens, at the address in `ISSUER_URL`, and stops when it is missing. The two test people of the Compose stack are not enough: the API measured has to be started with the test issuer, whose header says how. The workflow does not give an address yet (PA-100).

## The outbox under a small load (local only)

Another measurement, in this folder too: how long an event of the outbox takes until it is sent and notified. One command, `bash perf/outbox-baseline.sh`; what it measures and the recorded numbers are in [the baseline of the outbox](../docs/outbox-baseline.md). Its files are `outbox-baseline.sh` (runs it), `outbox-baseline.js` (the load, k6), `outbox-baseline.mjs` (the numbers and the report) and `outbox-baseline.test.mjs` (`node --test perf/outbox-baseline.test.mjs`).

## By the workflow (published API)

The published environment is off since 2026-12-29: this does not run until it is back (#308). The local measurement below still does.

```bash
gh workflow run response-time.yml --ref main                          # 30 iterations, target 100 ms
gh workflow run response-time.yml --ref main -f wait_for_zero=true    # waits for the scale to zero and reports the cold start
gh workflow run response-time.yml --ref main -f target_ms=1           # to see the job fail
```

The report is in the summary of the run and, with the summary of k6, in the artifact `response-time`.

## Locally

With the test issuer running and the API started outside a container with it, from the repository root, with k6 from its image:

```bash
docker run --rm -v "$(pwd):/work" -w /work --user "$(id -u)" -e BASE_URL=http://host.docker.internal:<port of the API> -e ISSUER_URL=http://host.docker.internal:<port of the issuer> grafana/k6:2.4.0 run perf/response-time.js
node perf/report.mjs summary.json
```

Run on Windows with Docker Desktop (2026-12-30, [evidence](../docs/milestone-2/029-driver-identity/evidence/05-scripts.txt)). `localhost` in the k6 container is the container itself. On Linux `host.docker.internal` does not reach what listens on the loopback address only, as the issuer does: use `--network host` with `http://127.0.0.1:<port>` in both (not run on Linux or macOS). In Git Bash on Windows, prefix with `MSYS_NO_PATHCONV=1`, use `$(pwd -W)` and leave out `--user`. A local number says nothing about NFR-16, which is about the published API.

Settings, by environment variable of k6 (`-e`): `BASE_URL` and `ISSUER_URL` (required), `TARGET_MS` (100), `ITERATIONS` (30), `PERMITS_PER_MINUTE` (100, the limit of the API; the pause between iterations is computed from it), `SUMMARY_PATH` (`summary.json`), `REPLICAS_BEFORE` and `IMAGE_COMMIT` (stated in the report). The `/health/ready` request of the setup also counts against the limit of the address (#209), and fits in the margin of 20% that the pause leaves.
