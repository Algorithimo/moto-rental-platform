# Response time of the happy path

Measures NFR-16: 100 ms of server time, 95th percentile, for each endpoint of the happy path (register a motorcycle, sign up a driver, create a rental, simulate the return, return). The decision is [ADR 0010](../docs/adr/0010-response-time-measurement.md). One virtual user; it is not a load test.

| File | What it is |
|---|---|
| `response-time.js` | The k6 script: walks the path, reads `Server-Timing`, fails on a missed target, on an unexpected status and on a missing header |
| `endpoints.json` | The endpoints and the status each must answer |
| `report.mjs` | Writes the report in Markdown from the summary of k6; exit code 1 when the measurement is not complete |
| `report.test.mjs` | `node --test perf/report.test.mjs` |

**Warm-up.** Before the iterations that count, the script walks the path once. Those requests are no sample and judge nothing; their server times are in the report on their own line. With 30 iterations the p95 lies between the third and the second slowest time: one slow request does not move it, two can.

**Every run leaves data behind.** Each iteration, the warm-up included, registers a motorcycle, a driver and a rental, and the API cannot delete drivers or rentals. Their identifiers start with `perf-`.

**Two tokens.** Since #28 the API asks who is calling: the script reads `ADMIN_TOKEN` (the registration of the motorcycle) and `DRIVER_TOKEN` (the rest) and stops when one is missing. They have to live longer than the run, and a run of 30 iterations takes about two minutes with the limit of requests of the API: the tokens of `get-token.sh`, of five minutes, are enough for it. For a longer one, start the API with the [test issuer](../docs/tools/test-issuer.mjs), whose tokens live as long as you say. The workflow does not give them yet (PA-100).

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

With the Compose stack up, from the repository root, with k6 from its image. k6 joins the network of the API container, because the stack publishes its ports on the loopback address only, which `host.docker.internal` does not reach on Linux:

```bash
export ADMIN_TOKEN="$(bash MotorcycleRental/get-token.sh admin)" DRIVER_TOKEN="$(bash MotorcycleRental/get-token.sh driver)"
docker run --rm -v "$(pwd):/work" -w /work --user "$(id -u)" --network container:motorcycle_rental_api -e BASE_URL=http://localhost:8080 -e ADMIN_TOKEN -e DRIVER_TOKEN grafana/k6:2.4.0 run perf/response-time.js
node perf/report.mjs summary.json
```

Run on Windows with Docker Desktop (2026-12-29, [evidence](../docs/milestone-1/267-loopback-ports/evidence/08-k6-local.txt)); not run on Linux or macOS. For an API that is not a container, leave out `--network` and give in `BASE_URL` an address that reaches it from the k6 container, where `localhost` is the container itself: with Docker Desktop, `http://host.docker.internal:<port>`; on Linux, add also `--add-host=host.docker.internal:host-gateway`, and the API has to listen on an address that the container reaches, not on the loopback one only (not run on Linux). In Git Bash on Windows, prefix with `MSYS_NO_PATHCONV=1`, use `$(pwd -W)` and leave out `--user`. A local number says nothing about NFR-16, which is about the published API.

Settings, by environment variable of k6 (`-e`): `BASE_URL` (required), `TARGET_MS` (100), `ITERATIONS` (30), `PERMITS_PER_MINUTE` (100, the limit of the API; the pause between iterations is computed from it), `SUMMARY_PATH` (`summary.json`), `REPLICAS_BEFORE` and `IMAGE_COMMIT` (stated in the report). The `/health/ready` request of the setup also counts against the limit of the address (#209), and fits in the margin of 20% that the pause leaves.
