# Issue #138: plan

Approach of the issue: **verification** (performance check in the pipeline). The deliverable is a measurement that runs by itself and a number compared with a target. The design was closed by the orchestrator with the recommended options, to be confirmed by the owner; the tool and the source of the time are [ADR 0010](../../adr/0010-response-time-measurement.md).

## What is built

1. The API states `Server-Timing: app;dur=<ms>` in every answer that passes its request log. The only change of production code; test first.
2. `perf/response-time.js` (k6, one virtual user): one warm-up iteration, then 30 iterations of register, sign up, rent, simulate, return; p95 of the server time of each endpoint below `TARGET_MS` (100); a wrong status or a missing header fails the run. The first request (`GET /health/ready`) is timed apart, and the server times of the warm-up iteration are reported apart, in no percentile and no threshold (D20: "with the instance running"; the owner confirms this reading).
3. `perf/report.mjs`: the table and the cold start line, from the summary of k6.
4. `.github/workflows/response-time.yml`: on demand, on `main`.

## Verification list

### Proven on the branch (local; evidence in `evidence/`)

| # | Command | Expected | Kept in |
|---|---|---|---|
| 1 | `dotnet test ... --filter FullyQualifiedName~ServerTimingTests`, before and after the change | Red with no header, then green | `01-header-red.txt`, `02-header-green.txt` |
| 2 | `dotnet test MotorcycleRental/MotorcycleRental.sln` | All pass | `03-suite.txt` |
| 3 | `run.sh net10.0` with the middleware before and after | Identical | `04-characterization.txt` |
| 4 | `node --test perf/report.test.mjs` | Red against a stub, then pass; the warm-up tests red before the change, then 11 pass | `05-report-tests.txt` |
| 5 | `actionlint` on the workflow | No finding | `06-actionlint.txt` |
| 6 | k6 against an API on this machine, target 100 | Exit 0, a table with the samples of each endpoint and the first iteration apart. Kept: a run of 5 iterations on a just started API | `07-local-target-100.txt` |
| 7 | The same with `TARGET_MS=1` | Exit other than 0, "missed" | `08-local-target-1.txt` |

The numbers of 6 and 7 are **local**: an API and a database on one machine, no network and no scale to zero. They show that the check works. They are not the measurement of NFR-16 and no page states them as a result.

### Only a run on `main` proves (after the merge)

The sign-in trusts `main` only, so the workflow has not run. These are completed after the merge, with the evidence added then:

| # | Command | Expected | Kept in |
|---|---|---|---|
| 8 | `gh workflow run response-time.yml --ref main -f wait_for_zero=true` | A report with the p95 of each endpoint, met or missed, and the cold start in seconds | The summary and the artifact of the run; copied to `evidence/` with its date |
| 9 | `gh workflow run response-time.yml --ref main -f target_ms=1` | The job fails and the report says "missed" | `evidence/`, with the link of the run |

## Acceptance criteria

| Criterion of the issue | Proven by |
|---|---|
| One command or one run produces the p95 of each endpoint | 6 locally; 8 for the published API |
| The report says met or not per endpoint, and shows the cold start apart | 4, 6, 7; the cold start itself only by 8 |
| The check was seen failing against a target set too low | 7 locally; 9 in the pipeline |
| The numbers in the repository come from a recorded run, with its date | 8, after the merge. No number of NFR-16 is written before it |

## Data left in the published database

Each iteration, the warm-up included, leaves a motorcycle, a driver and a rental, marked `perf-`. The API cannot delete drivers or rentals, and no cleanup is added. **Open point for the owner.**

## Questions about the design, for the owner

1. The header tells any client how long the server worked. Keep it public, or send it only under a setting?
2. With 30 samples the p95 lies between the third and the second slowest time: one slow request does not move it, two can miss the target. The warm-up iteration was added after the review, where a freshly started local API missed the target in its first iteration only. Confirm that reading of D20, and whether 30 samples are enough.
3. `wait_for_zero` waits 15 minutes; the scale to zero was seen between 7 and 12 minutes after the last request. When it does not happen, the run goes on and says that the cold start was not measured.
4. The replicas are read before the first request. A request of somebody else between the two would make a warm start be reported as cold.
5. A deploy during a run would disturb it. The workflow does not share the concurrency group of the deploy, because GitHub cancels a waiting run of a group when another arrives.
