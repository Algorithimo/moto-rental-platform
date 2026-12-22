# Issue #9: plan

## Triage

Label `verification`, practice smoke test: the deliverable is a pipeline. No scenarios and no unit tests; the plan is a list of checks, each with a command and the expected result.

## What is built

`.github/workflows/ci.yml`: on every pull request and every push to `main`, one job on a Linux runner restores, builds in Release, runs the unit and architecture tests, runs the integration tests (which start PostgreSQL and RabbitMQ in containers on the runner), and writes a coverage report to the job summary and to an artifact. NuGet packages are cached; actions are pinned to a commit.

## Verification list

| # | Check | Command or place | Expected |
|---|---|---|---|
| 1 | The steps work before the first push | The commands of the workflow, run locally in order | Every command exits 0; 99 and 18 tests pass; a coverage summary is written |
| 2 | A pull request shows the workflow result | `gh pr checks <number>` on the pull request of this issue | The check "Build and test" appears and passes |
| 3 | A failing test makes the check fail | A second pull request, not to be merged, with one assertion changed on purpose; `gh pr checks` | The check fails at the test step; the pull request is closed and its branch deleted |
| 4 | The coverage report is in the job summary and in an artifact | `gh run view` and the list of artifacts of the run | A summary with line and branch coverage; an artifact `coverage-and-test-results` |
| 5 | The badge reflects main | After the merge: the run of the push to `main`, and the badge image | The run passes; the badge says passing |
| 6 | The cache is used | The log of the cache step in a second run | "Cache restored" |

## Learning note

- **Practice:** smoke test of a pipeline: each claim about it is checked by running it, including the claim that it can fail.
- **Alternative: service containers of the workflow for PostgreSQL and RabbitMQ.** Not chosen: the tests already start their own containers; a second definition of the same dependencies would drift.
- **Alternative: separate jobs for unit and integration tests.** Not chosen now: one job is simpler and the whole run is short; splitting is cheap later if the suite grows.
- **Alternative: a coverage service outside GitHub.** Not chosen: an artifact and the job summary need no account and no token.
