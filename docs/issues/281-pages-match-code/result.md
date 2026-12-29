# Result of #281

## What was done

- The pages outside the folders of the issues were corrected from the code, or say of which day they are.
- The guide of the API was rewritten: 51 requests, each with its answer. `run-guide.sh` sends all of them to the API and the worker of the build, on containers of its own, and compares status, headers and body in both directions.
- The handover to Milestone 2 is at the start of [the progress page](../../roadmap-andamento.md).
- D170 to D172 are recorded as to be confirmed by the owner; PA-35, PA-41 and PA-46 are closed; PA-82 is new. No new risk: RK-15 was foreseen.

## Items of the plan

| Items | State |
|---|---|
| R1 to R7 | Corrected |
| R8 | Dismissed: the diagram lacks `OutboxMessages` and `IdempotencyKeys`, and the README already says so |
| R9 to R11 | Dismissed, with the reason in the plan |
| C1 to C4 | Corrected (C2 in the commit of the observations; C4: 160 references) |
| C5 | Dismissed: 598 and 540 are right |
| D1 to D14, D16 to D23, D25 to D36 | Corrected |
| D15 | Dismissed: `node docs/process/build.mjs` changes no file |
| D24, D37 to D41 | Dismissed, with the reason in the plan (D40: the start of `outbox-baseline.md` now tells the date) |
| G1 to G18 | Corrected |
| G19 | Dismissed: run by the guide |

## Verification

| # | Result |
|---|---|
| V1 | The table above |
| V2 | 51 requests in the guide, 51 sent, 0 differences ([02](evidence/02-guide-run.txt)) |
| V3 | A status and an amount changed in a copy: 2 differences, exit 1 ([03](evidence/03-seen-failing.txt)) |
| V4 | The development containers have the same ids, start times and restart counts; none of the run is left ([04](evidence/04-stack-untouched.txt)) |
| V5 | Interrupted by a signal to its group, with 49 requests sent (later than step 9 of the plan): exit 130, no container left, evidence unchanged ([05](evidence/05-interrupted.txt)) |
| V6 | No drawing changed |
| V7 | UC 10, 2, 3; FR 24, 2, 8; high risks 19 = 18 + 1; 134 issues ([06](evidence/06-counts.txt)) |
| V8, V9 | The pages that record a moment say their date at the start; of `docs/adr/` only the index changed |
| V10 to V13 | Artifacts 0 problems; 160 references, 0 broken; roadmap 0 problems, and the page opened ([09](evidence/09-roadmap-page.txt)); plan 0 problems |
| V14 | Nothing in `.github/`, `src`, `tests` or the folder of another issue |
| V15 | 598 unit and 540 integration, 0 failures ([08](evidence/08-suite.txt)) |
| V16 | Not done here: the sample of ten statements belongs to the review, and is recorded as a comment on the pull request |
| V17 | No page links to a heading of the guide; its two links to the README have their headings |

No request to the public URL can show this change: only texts change. The deploy after the merge still has to pass.

## What differs from the plan

- The list of what the owner has not confirmed gives the earlier decisions as ranges of numbers, with their lines in `milestones.md`, and one line each from D148 on and for each open point: a second copy of some hundred lines would go stale.
- The guide registers a third motorcycle: the one of step 18 cannot be the rented one, which answers 409, nor the one removed in step 17.
- `run-guide.sh` chooses the port of the API, because as Production the log does not say it, and does not wait for a line of the worker: the request of the notifications proves it.
- The command of the guide is recorded in [the testing guide](../../guide/testing.md).

## After the delivery

- The guides of the areas had not been read whole before the first push. Read after it, one sentence of [the pages guide](../../guide/pages.md) told of a check that the repository does not have, and was corrected (commit `37ac915`).
- The review refused the branch at `37ac915`, for the list of what the owner has not confirmed: decisions and open points that mix a confirmed part with a pending one were classified by their first words. The rows and the states were read whole, D106, D108, D121, PA-28 and PA-45 entered, D47 left, and the cut lines were written in full.
- The reason of D171 was false as written and was rewritten.

## Not confirmed

- That Docker may give another port to a container that starts again: the script uses a fixed port.

## What was learned about the practice

A page that shows requests can be run. In the first run every status was the expected one, and every difference was in the shape of the bodies, which reading had not found: the envelope, the dates of the record, the fields of a notification.
