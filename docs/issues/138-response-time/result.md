# Issue #138: result

## What was done

- The API answers every request with `Server-Timing: app;dur=<ms>`, the time spent in the application; it is the only change in the production code.
- `perf/response-time.js` (k6, one virtual user) walks the happy path; `perf/report.mjs` writes the 95th percentile of the server time of each endpoint next to the target, with the first request and one iteration of warm-up apart.
- `.github/workflows/response-time.yml` runs it on demand against the published API and fails when a target is missed. The choice of the tool and of the source of the time is ADR 0010.

## The measurement

Three runs of the workflow on `main`, 2026-12-26, image of commit 69747d5, 30 samples per endpoint, one virtual user. Server time, 95th percentile, in milliseconds; the whole reports are in `evidence/09` to `11`.

| Endpoint | Run 1, minutes after a deploy | Run 2, after a start from zero | Run 3, two minutes after run 2 |
|---|---|---|---|
| Register a motorcycle | 85.0 | 101.8 | 55.4 |
| Sign up a driver | 62.5 | 100.7 | 64.0 |
| Create a rental | 100.5 | 114.4 | 85.3 |
| Simulate the return | 69.6 | 58.9 | 19.5 |
| Return | 74.6 | 81.9 | 39.8 |

- **The target of 100 ms (NFR-16) is not met.** Create a rental missed it in both runs that compared with 100 ms; registration and sign-up missed it in the run that followed a start from zero. Run 3 compared with a target of 1 ms, to see the check fail; its numbers are all below 100 ms.
- Cold start, apart: 23.8 s from no replica to the first answer (run 2).
- First walk of the path after a start, apart: between 142 ms and 3.2 s per endpoint in runs 1 and 2; 15 to 43 ms in run 3, where the process had already served two runs.
- What the three runs suggest and do not prove: the time falls as the process stays up (run 3 against run 2, the same image, minutes apart). One iteration of warm-up does not make a process of 0.25 vCPU warm. Three runs of 30 samples are few; the numbers are what a run produced, not a distribution.

## Proof

| Criterion | Proof |
|---|---|
| One run of a workflow produces the 95th percentile of each endpoint of the happy path | `evidence/09-main-target-100.md`, `10-main-cold-start.md` |
| The report says, per endpoint, whether the target was met, and shows the cold start apart | the same reports: "met"/"missed" per row, "cold start: 23.8 s" in run 2 |
| The check was seen failing against a target set too low on purpose | `evidence/11-main-target-1.md`: the job failed, five rows "missed"; locally `evidence/08` |
| The numbers in the repository come from a recorded run, with its date | the three reports carry the run, the date and the commit of the image |

Whole suite, run by the orchestrator: 405 unit and 266 integration pass (baseline 404 and 262); the header renamed on purpose failed five tests. Characterization identical to `main`. The behaviour at the public URL is the measurement itself.

## Review

Rejected once, for two faults of the documents: the row of ADR 0010 outside the table of the index, and a wrong statement in the ADR about where the 95th percentile falls with 30 samples (it lies between the third and the second slowest: one slow request does not move it, two can miss). Approved at the second reading.

## Differences from the plan

- One iteration of warm-up was added after the review, outside the percentiles and reported apart: the reviewer saw a fresh process miss the target in its first iteration, and D20 reads the target "with the instance running". The owner confirms this reading (PA-38).
- The pull request that brought the workflow could not close the issue: a workflow that signs in to Azure runs on `main` only. The numbers came in a second pull request.

## Risk register

RK-27 was foreseen and happened: an endpoint answers slower than the target. Its row gains the reference; the rating is read again at the end of the milestone.

## Not done, by the scope of the issue

Tuning the code. A missed target becomes an issue of its own, with this measurement as evidence: proposed to the owner (open point PA-40).

## What was learned about the practice (performance check in the pipeline, first use)

- A check of time needs its conditions written next to the number: the same image answered 114 ms and 85 ms for the same endpoint minutes apart. Without the state of the process the number says little.
- The tool passes a threshold that has no sample; the report is what refuses an incomplete measurement.
- The first real run failed for a real reason, half a millisecond above the target. A check at the edge of its target will fail now and then: it informs, and must not gate a deploy.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-36 (k6 and the header), PA-37 (the header is public), PA-38 (warm-up and the size of the sample), PA-39 (rows left in the published database: three runs so far, 31 motorcycles, drivers and rentals each), PA-40 (the target is missed).
