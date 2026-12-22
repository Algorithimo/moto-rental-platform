# Issue #9: result

## What was done

- `.github/workflows/ci.yml`: on every pull request and every push to `main`, one job restores, builds in Release, runs the unit and architecture tests and the integration tests (PostgreSQL and RabbitMQ in containers started by the tests on the runner), and reports coverage in the job summary and as an artifact. NuGet packages are cached; the four actions are pinned to a commit, with the version in a comment.
- Coverage: `coverlet.collector` in both test projects and ReportGenerator as a local tool (`dotnet-tools.json`).
- The badge of the workflow in the README.

## Verification list

| # | Check | Result |
|---|---|---|
| 1 | The steps work before the first push | `evidence/01-local-run-of-the-steps.txt`: every command exits 0; 99 and 18 pass; line coverage 63.4%, branch 30.2% |
| 2 | A pull request shows the workflow result | `evidence/02-pull-request-check.txt`: "Build and test" passed on the pull request of this issue, about one minute; 99 and 18 tests passed on the runner |
| 3 | A failing test makes the check fail | `evidence/03-failing-test-fails-the-check.txt`: a second pull request with one assertion changed failed at the unit test step; closed without merging, branch deleted |
| 4 | Coverage in the summary and in an artifact | `evidence/02-...`: the report files were written and the artifact `coverage-and-test-results` exists |
| 5 | The badge reflects main | Can only be seen after the merge: the run of the push to `main` is checked then and recorded in `evidence/04-main-after-merge.txt` with the next pull request |
| 6 | The cache is used | The first run saved the cache; the second run of this pull request is checked for "Cache restored" and recorded with check 5 |

## What changed from the plan

- One architecture test changed. Running the commands of the workflow locally showed it failing only with coverage on: the coverage tool adds a reference to `netstandard` to the domain assembly it instruments. The test now accepts the facades of the base library, and its deliberate violation still fails it.
- The tool manifest is `dotnet-tools.json` at the root, where this SDK creates it, not under `.config`.

## For the owner (nothing changed)

1. **Nothing forces the check before a merge.** A branch protection rule on `main` that requires "Build and test" would; it is a setting of the repository, so it is yours to turn on.
2. Coverage today, for information only: 63.4% of lines, 30.2% of branches. The API project is the least covered (28.9%): the error middleware and the upload of the licence photo have no test.
3. The runner pulls three images from Docker Hub without an account; a pull limit would show as a failure of the integration step.

## Decisions taken under the standing instruction

D37 and D38 in `docs/milestones.md`.

## What was learned about the practice

- A smoke test of a pipeline includes the negative: the check was not trusted until it had been seen red.
- Running the steps locally first found a failure that would otherwise have cost a round trip to GitHub, and showed that a piped command had hidden its exit code.
- From this issue on, the finish line of the loop is the check on the pull request, not a local command.
