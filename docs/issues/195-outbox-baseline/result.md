# Issue #195: result

## What was done

- `bash perf/outbox-baseline.sh [report.md]` measures the outbox, as it is found by polling, under a small load, locally: a database and a virtual host of the broker of its own, the API and the worker in Release, three parts (2 registrations a second for a minute, 20 a second for a minute, a burst of 200) and an idle minute. It removes what it creates.
- `docs/outbox-baseline.md` holds the numbers of two runs side by side, a run with the interval of the dispatcher at 5 seconds, the conditions, how to repeat, and what the numbers say and do not.
- The numbers are made by a Node module with tests (`perf/outbox-baseline.mjs`): percentiles, and checks that fail the run (each event tried once, published once, with one stored notification, none dropped).
- No production code and no .NET test changed.

## The baseline, in one table

Delay from the registration until sent, in ms: median / 95th percentile / largest. Interval of the dispatcher of 1 second.

| Part | Run 1 | Run 2 |
|---|---|---|
| 2 a second | 534 / 998 / 1039 | 533 / 986 / 1041 |
| 20 a second | 518 / 977 / 1034 | 524 / 983 / 1177 |
| Burst of 200 | 229 / 296 / 307 | 247 / 273 / 278 |
| Idle minute: statements of the worker (rounds) | 295 (59) | 295 (59) |

At a steady rate the delay is the wait for the next round: about half of the interval in the median, one interval at most. With the interval at 5 seconds the 2 a second part became 2621 / 4805 / 5103 ms.

## Proof

| Criterion | Proof |
|---|---|
| One command makes the table | `perf/outbox-baseline.sh`; run by the coder three times and by the reviewer once, exit 0 |
| A page with the date, the conditions and how to repeat | `docs/outbox-baseline.md` |
| A second run next to the first | the table of the page; `evidence/run1.*`, `evidence/run2.*` |
| A longer interval shows a difference | `evidence/run3-interval-5s.*` |

Whole suite, run by the orchestrator on the branch: 418 unit and 313 integration pass (the baseline, unchanged). `node --test perf/outbox-baseline.test.mjs`: 9 pass. `node docs/tools/check-artifacts.mjs`: 0 problems. No public URL in this issue: the measurement is local, and no worker runs in the published environment until #23.

## Review

Approved at the first reading. The reviewer made the three reports again from the stored data with no difference, computed the percentiles by another way, broke each rule of the module in a copy and saw a test fail for each, and ran the whole script: nothing left behind, no password in any output.

One finding of fact, corrected by the same coder: the page said the runs differed by up to 23 ms, and the run of the reviewer, made right after the test suite, gave the burst close to twice as slow (438 ms against about 230 ms in the median) with the steady parts stable. That run is `evidence/run4-after-test-suite.*`, and the page now says to compare a future change by the steady parts.

## Differences from the plan

- The script uses a virtual host of the broker of its own and the Release binaries, not the `api` and `worker` services of the Compose file, which use the development database.
- "Line empty after the burst" is read from the database (last `OccurredAt` to last `SentAt`), because the clock of k6 is the one of the virtual machine of Docker.

## Not measured

- How many events a second the dispatcher can send. The issue names it in its reason; the load here is small on purpose and never fills a round.
- Anything of the published environment.
- The script ran on Windows with Git Bash only.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-47 (the planning skill of the project was not invoked in most issues with code), PA-48 (the burst is not a stable measure, and the capacity of the dispatcher was not measured).
