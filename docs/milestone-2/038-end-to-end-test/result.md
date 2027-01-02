# Result of #38: End-to-end happy path test in the pipeline

Pull request #354. Plan: [plan.md](plan.md). No C# and no screen changed.

## What was done

- `web/e2e` (Playwright 1.66.1, a package of its own): `happy-path.spec.ts` follows the five steps in two tests, each step a `test.step`.
- `MotorcycleRental/end-to-end.sh`: new passwords, a stack of its own (`api`, `worker`, `keycloak`, `web`), the test, and the removal of the stack.
- The job "End-to-end test" of `.github/workflows/ci.yml`; its line in `.github/rulesets/main.json`, **not applied** (PA-159); `/web/e2e` in Dependabot.
- The checker of the UI test cases accepts and asks for the file after "end to end".

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| The workflow runs the scenario on pull requests and passes | met | Green on #354, job of 1 min 58 s and 2 min 5 s ([pipeline](evidence/03-pipeline.txt)) |
| Breaking any step makes the job fail with a trace attached | met | B5 in the pipeline, with the artifact and the trace opened at step 5 ([pipeline](evidence/03-pipeline.txt)); B1 to B5 on a disposable copy, each red at its step with a trace and a screenshot ([breaks](evidence/02-breaks.txt)) |
| The functional test cases of the issue | met through the path | [green](evidence/01-green.txt) |
| The UI test cases of the issue | met in part | The path goes through the 19; what the data of one run does not show is in the third column of "The steps and the cases" of the plan (PA-160) |

Gate: 473 tests of `web/` with lint, build and audit, and 901 unit and 901 integration tests of .NET ([gate](evidence/04-gate.txt)).

## What the pipeline found

The first run with the break of step 5 stopped at **step 1**. After a registration the screen shows "Motorcycle ... registered" and, while the list is read, "Loading the motorcycles": both are a `status`, and the test asked for the one `status` of the page. It had passed every time on this machine and once on the runner. Made on purpose with an answer 3 s late, it failed the same way; each notice is now read by its sentence, and the same delay passes. RK-89 says that it happened, and the [testing guide](../../guide/testing.md) has the hurdle.

## Against the plan

- The notices are read by their sentence, as above.
- `breaks.sh` also takes the names of the breaks, to run one at a time while the test was written, and prints the report of Playwright alone: the logs of the containers and the paths of the machine are left out.
- The break went to the pipeline twice, because of what the first run found. With the break, "Front end" is red too: its component tests read the same address.
- `docs/test-plan.md` said that the end-to-end level proves the six steps; the browser proves 1 to 5, and the page says so now.
- The count of qualities in the traceability of `docs/architecture.md` changed, with NFR-05 addressed.

## Measured

| What | Value |
|---|---|
| The job "End-to-end test" | 1 min 58 s and 2 min 5 s green, 3 min 1 s red at step 5; "Build and test" takes 4 to 5 min beside it |
| Requests to the API in one run, all in one minute, preflights and `/health/ready` included (scenario 18) | 39, of the 100 a window takes, counted in the log of the API before the correction, which changed no request |
| The five breaks on this machine | 553 s |

## What was not checked, and limits

- The log of a red job prints the last lines of nginx, which hold the address of the callback of the sign-in with the authorization code of that run. The code is of one use and opens only the removed stack, as D314 says of the trace; the plan did not say it of the log.
- The run again after a killed script (scenario 15), the development stack up in the same checkout (16), the limit of the step (14b) and a failure before the first step (13) were not provoked.
- Dependabot with two folders of npm was not seen running.
- The characterization of the API was not run: no file of the API changed.
- One integration test failed once on this machine for a broker that did not answer the connection, and the suite passed in the second run; no C# changed, and no cause was looked for.

## How the practice worked

BDD with one browser test. The behaviour existed, so each step started green and was shown failing by its break. The breaks prove that a broken step is seen; they do not prove that a green step will stay green. The race appeared only on the runner.
