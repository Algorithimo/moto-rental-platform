# Plan of #38: End-to-end happy path test in the pipeline

Approach: bdd+tdd

Issue: [#38](https://github.com/Algorithimo/moto-rental-platform/issues/38). Written on 2027-01-02 against `a1830a8`. What the issue calls the Compose stack is the local one; nothing runs on Azure.

## Practice

BDD, specification by example: the five steps of the path are the scenario, and one browser test follows them. The triage agrees with the label, with one remark: the behaviour exists already, so the test starts green. As `CLAUDE.md` says for that case, it is then shown failing by breaking each step on purpose (section "The breaks").

**No C# change, and no change of a screen.** If one seems necessary, the coder stops and tells the caller.

### How it is today

- `.github/workflows/ci.yml` has three jobs: "Build and test", "Front end" and "Container smoke test". No job opens a browser. `web/` has no Playwright.
- The screens were checked by hand with `docs/tools/local-browser.mjs`, on a disposable copy of the stack.
- The passwords of the two test people reach Keycloak as variables of its container (`TEST_ADMIN_PASSWORD` and `TEST_DRIVER_PASSWORD` in the Compose file), and the realm file has `${TEST_ADMIN_PASSWORD}` in the place of the value. Keycloak reads it only when the realm does not exist.
- The test driver can sign up once in each stack, because one person is one driver. So each run needs a new stack.

### How it will be

```
web/e2e/package.json, package-lock.json   one package, @playwright/test, exactly 1.66.1
web/e2e/playwright.config.ts
web/e2e/happy-path.spec.ts                the scenario, in two tests that run in order
MotorcycleRental/end-to-end.sh            makes the passwords, starts the stack, runs the test, removes the stack
.github/workflows/ci.yml                  one more job, "End-to-end test"
```

**`end-to-end.sh`**, written like `smoke-test.sh` and with a Compose project of its own, `-p motorcycle-rental-e2e`:

1. It makes two random passwords of letters and digits, as `init-env.sh` does, and exports them as `TEST_ADMIN_PASSWORD` and `TEST_DRIVER_PASSWORD`. A variable of the shell wins over `.env` in Compose, so Keycloak and the browser test get the same values. The script never opens `.env` and prints no password.
2. `bash init-env.sh` (the other variables are required), then `compose down --volumes --remove-orphans` of its own project: what a killed run left would have the old passwords.
3. `compose up --detach --build --wait api worker keycloak web`. The payment simulator is not started: nothing of the path shows a payment before #70. The worker then logs that the charge could not be asked, which is expected.
4. It waits for `/health/ready`, as the smoke test does, and runs `npx playwright test` in `web/e2e`.
5. At its end, always: on a failure the last lines of the logs of `api`, `worker`, `keycloak` and `web`; then `compose down --volumes`; and the exit code of the test.

**`playwright.config.ts`**: Chromium only; `retries: 0`; one worker; `forbidOnly` in the pipeline; reporter `list`; 3 minutes for each test, 20 seconds for each action and each expectation; `baseURL` `http://localhost:4200`; `trace: 'retain-on-failure'` and `screenshot: 'only-on-failure'`, in `test-results/`; `locale: 'en-US'`; `timezoneId: 'America/Sao_Paulo'`, the zone of the business; and, in `launchOptions`, the argument `--lang=en-US` and `env: { ...process.env, LANGUAGE: 'en-US' }`. The last two fix the order of the parts of a date field, which `locale` does not change (issue 3934 of Playwright): Windows follows the argument and ignores the variable, and Linux does the opposite.

**The job** "End-to-end test": checkout and setup-node with the commits already pinned in the file; in `web/e2e`, `npm ci` and `npx playwright install --with-deps --only-shell chromium`; `bash MotorcycleRental/end-to-end.sh`, a step with `timeout-minutes: 12` of its own; with `if: failure()`, `actions/upload-artifact` (the commit already pinned) with `web/e2e/test-results/` only, kept for 7 days. The job has `timeout-minutes: 18`, `permissions: contents: read` and no path filter. The limit of the step is the smaller one on purpose: a step that reaches its limit counts as failed and the upload runs, while a job that reaches its own is cancelled and uploads nothing.

### What does not feel the new files

| Who | Why |
|---|---|
| `npm ci`, `npm audit` and the lock file of `web/` | Playwright is in a package of its own. Their files do not change |
| The image of `web/` | `e2e` enters `web/.dockerignore` |
| `npm test` (Vitest) | It looks for tests under `src/` only. The count stays 473 |
| `npm run lint` | `e2e/**/*.ts` enters `lintFilePatterns` of `angular.json`, so the same rules read the test. It needs no package of Playwright |
| `npm run build` | `tsconfig.app.json` includes `src/` only |
| The gate | `e2e/node_modules` and `e2e/test-results` enter `web/.gitignore`; the new lock file is read by the review of packages |

The lock file is written inside a container of Linux, as the hurdle of #31 in the [testing guide](../../guide/testing.md) says.

### Decisions

Taken under the standing instruction; they go to [milestones](../../milestones.md).

| Id | Decision | Why, and what was not chosen |
|---|---|---|
| D312 | The engine of D204 is Chromium, the one that the version of Playwright brings, in a package of its own in `web/e2e`. No retry | The browser changes only when the package does, and the checks by hand used the same engine (Edge). Not chosen: the Chrome of the runner, which changes by itself; Firefox or WebKit, never used here; Playwright among the packages of `web/`, which the image and "Front end" would install for nothing. A retry would find the driver already signed up, and would hide a failure that comes and goes |
| D313 | A job of its own, and a script of its own beside the smoke test | See "Alternatives considered" |
| D314 | The trace of a failure is public for 7 days, with what was typed | See "What a trace shows" |

### What a trace shows

Anyone signed in to GitHub can download the artifacts of a public repository. A trace has the pages, the requests and what was typed: **the passwords of the two test people, their tokens, and the invented data of the driver**. The log of the job may also show a typed value, in the message of an action that failed.

It is acceptable because each value is made by that run and opens only a stack at `localhost` of a runner, which is removed before the upload starts. No account of a person, no secret of the repository and no `.env` is in the folder that is uploaded. Cutting the sign-in out of the trace was not chosen: a broken sign-in would then have no trace, against the second criterion. This stops being true if the test ever runs against a published environment (#308): then it must be decided again.

## Alternatives considered

**Practice**

- **`verification`, as a smoke test**: it fits the pipeline part, but the path has expected results for a person at each step, which are scenarios.
- **Gherkin with a runner**: a separate decision with an ADR, by the rules. One scenario does not pay for it.
- **Page objects**: one path, so each screen is used once. `test.step` gives the names.

**Where it runs**

| | A job of its own (chosen) | Steps of "Container smoke test" |
|---|---|---|
| Time | An estimate of 3 to 5 minutes: the images and Keycloak again (the smoke job took 1 min 51 s in #27, before `web` and the simulator), the browser, and about one minute of test. It runs beside the others, so a pull request waits only for what passes the longest job | An estimate of 1 to 2 minutes more in a job that every pull request waits for. It saves one build of the images |
| Required checks | It is a new name: until the ruleset is applied, a red one is seen but does not block the merge in GitHub | Already required, nothing to change |
| State | Its own stack and its own passwords | The smoke test signs up the test driver and counts one notification, so the browser could not sign up after it, and would change that count before it. `get-token.sh` reads the password in `.env`, which an exported one would contradict |
| A failure | Says which of the two failed | One red name for two reasons; the smoke test removes the stack at its end |

The real times go to `result.md`. Above 10 minutes, stop and tell the caller.

**How the browser is driven**: `docs/tools/local-browser.mjs` has no package to add, but makes no trace, and the issue names Playwright.

## Behaviour (BDD)

The data is made by the run: a plate such as `QXJ4B17`, an identifier, a company number of 14 digits whose digits are not all equal, a licence number of 11 digits. The day is the real one; the example uses 2 January 2027. Amounts are of the plan of 7 days: R$ 30.00 a day.

**The path** (criterion 1). The first three lines are the test "the administrator registers a motorcycle and sees its notification"; the others are "a new driver signs up, rents and returns". They run in order, each in its own browser context, and the second is skipped when the first fails.

1. Given a new stack and nobody signed in, when the administrator opens the page, presses "Sign in" and types the account in the page of the provider, then they are on "Motorcycles", and the menu has "Motorcycles" and "Notifications" only.
2. When they register the motorcycle `QXJ4B17`, of 2024, then the list says "Motorcycle QXJ4B17 registered", its row is marked and has the four values typed, and the count is "Page 1 of 1, 1 motorcycle".
3. When they press "See the notifications", then the row of `QXJ4B17` is there, with its identifier, model and year, at once or after the list is read again within 60 seconds.
4. Given the test driver, never registered, when they sign in, then the form "Sign up as a driver" opens by itself, with its five fields and no identifier. When they type their data (the company number with punctuation, the birth date 15 May 1990 key by key) and press "Sign up", then the screen asks for the photo. When they choose a PNG of 1.2 MB, its name and "1.2 MB" are shown, and after "Send", "Photo received".
5. When they press "Choose a motorcycle", then "The rental starts tomorrow, 3 January 2027.", five plans with 7 days chosen, and `QXJ4B17` are shown. When they choose it, the plan, 3 January to 10 January, R$ 30.00 and R$ 210.00 are shown. When they confirm, "Rented. It starts tomorrow, 3 January 2027".
6. When they open "My rentals" and the rental, both say "Active", and the rental says R$ 210.00. When they open the return, type 6 January 2027 key by key and press "See the amount", then 3 days used, R$ 90.00, penalty R$ 24.00, extra R$ 0.00 and final R$ 114.00. When they press "Return this motorcycle", "Return on 6 January 2027 for R$ 114.00? It cannot be undone"; when they confirm, "Returned. R$ 114.00". In "Rent", `QXJ4B17` is free again.

The day of the return is the start shown by "Rented" plus three days, calculated from the screen and not from the clock of the test. Three days are what UT-081, UT-090 and UT-092 ask, and the day is always between today and the expected end, so the API accepts it.

**A broken step** (criterion 2)

7. Given any of these steps is broken, when the workflow runs, then the test stops at that step, whose name is in the log, the job is red, and its artifact has `trace.zip` and a screenshot of that moment.
8. Given the test passes, then no artifact is made.

**What the test leans on, when it fails**

| # | Given | Then |
|---|---|---|
| 9 | The notification is stored some seconds after the registration | The test opens "Motorcycles" and "Notifications" again until the row is there, and passes. Pressing the link of the open screen reads nothing (hurdle of #36) |
| 10 | The notification is never stored | After 60 seconds step 2 fails, with the trace; the log of the worker is printed. The motorcycle is stored and is removed with the stack |
| 11 | An answer takes more than 20 seconds, or is lost after the work was done | The step fails with what the screen says in the trace. Nothing is sent again, because a second try would hide it |
| 12 | The typed date does not become the day meant, because the browser has another order of the parts | The step fails at the value of the field, before anything is sent |
| 13 | The stack does not start, or the browser cannot be downloaded | The job is red with the logs and **no trace**: no step of the path began. Running the job again starts from nothing |
| 14 | The test hangs | The 3 minutes of the test end it, and its trace is kept and uploaded |
| 14b | The script hangs outside the test (a download of an image, the removal of the stack) | The 12 minutes of the step end it and the job is red. The upload runs, with a trace only if a test had failed before |
| 15 | The script was killed and is run again on the same machine | What it left is removed first, and the run starts with no person registered |
| 16 | The development stack is up in the same checkout | The names of the containers are taken: the script fails and removes only its own project. The containers and the data of the development stack are not touched |
| 17 | Two pull requests run at once | Each has its runner and its stack |
| 18 | The API answers 429, because a window had over 100 requests of one address | The step fails, with the 429 in the trace. The list of notifications is read each 5 seconds to stay far from the limit, and the coder writes in `result.md` how many requests the path makes in its busiest minute. The limit of the stack is not raised |

### The steps and the cases

| Step | Cases seen | What this path does not show, and where it is proved |
|---|---|---|
| 1 Registers a motorcycle | UT-001, UT-002, UT-017, UT-016, UT-010; FT-001, FT-019 | UT-010 and UT-016 with seven motorcycles, their order and the second page: a new stack has one motorcycle. Component tests of `motorcycle-list.spec.ts`. The state before the registration is the empty list |
| 2 Sees the notification | UT-023; FT-025 | Three notifications, newest first: the path has one. `NotificationListingTests` |
| 3 Signs up, sends the photo | UT-001, UT-002, UT-029, UT-037, UT-038, UT-040; FT-029, FT-041 | Creating an account at the provider (UT-002, "or an account is created"): the path types a test account. The BMP, the JPEG, the largest size and the name with folders of FT-041: `LicencePhotoUploadTests`, `RequestLimitTests` |
| 4 Rents | UT-052, UT-058, UT-060; FT-054 | The pages of six motorcycles of UT-052: `available.spec.ts` |
| 5 Returns | UT-071, UT-075, UT-079, UT-081, UT-090, UT-092; FT-089 | R0, the returned rental of UT-071: `rentals.spec.ts`. In FT-089, the return on the expected end for R$ 210.00, and the charge, which no screen shows before #70: `IdempotencyTests`, `ChargeRequestTests`. "Go back" of UT-090: `return.spec.ts` |

UT-001 and UT-002 are seen twice, once for each person. Every case is on the path; the third column is PA-160.

## Test plan (TDD)

One file, end to end, against the real stack; nothing is replaced. Each row is a `test.step` whose title names the step. Written and run in this order, each seen green and then red by its break.

| # | Step | Scenarios | Break that turns it red |
|---|---|---|---|
| 1 | `1. the administrator registers a motorcycle` | 1, 2 | B1 |
| 2 | `2. the administrator sees its notification` | 3, 9, 10 | B2 |
| 3 | `3. a new driver signs up and sends the photo` | 4, 12 | B3 |
| 4 | `4. the driver rents it` | 5 | B4 |
| 5 | `5. the driver returns it` | 6, 12 | B5 |

Notes for the code:

- Elements are found by role, label and sentence. For the page of the provider, `#username` and `#password`, as `docs/tools/local-browser.mjs` does.
- A date is typed with `pressSequentially`, month, day and year ("05151990"), and the next line checks the value of the field (`1990-05-15`). The field of the return comes filled, and the keys write over each part. `fill` is never used on a date.
- The wait of step 2 is `expect(async () => { ... }).toPass({ timeout: 60_000, intervals: [1_000, 5_000] })`, with a short limit for the row inside it. No `waitForTimeout` anywhere.
- The photo is a real PNG of one pixel followed by zeros up to 1.2 MB, made in memory and given to the window that "Choose the photo" opens.
- With no `TEST_ADMIN_PASSWORD` or `TEST_DRIVER_PASSWORD`, the test stops at once and says to use the script.

### The breaks

`evidence/breaks.sh <folder>` runs them on the disposable copy, where no edit can reach a commit. Each one changes one line of the copy, checks that the line changed, runs `end-to-end.sh` and puts the line back. It requires all four: exit code not 0; the title of the expected step as the failed one; a `trace.zip`; a screenshot.

| # | Broken in the copy | Expected to stop at |
|---|---|---|
| B1 | `web/src/app/api/api-client.ts`: the address of `registerMotorcycle` | 1, "registered" |
| B2 | `docker-compose.yml`: `Notifications__CutoffYear: "1999"` in the worker, so the event is handled and nothing is stored | 2, after 60 seconds |
| B3 | `api-client.ts`: the address of the photo | 3, "Photo received" |
| B4 | `api-client.ts`: the address of `rent` | 4, "Rented" |
| B5 | `api-client.ts`: the address of `returnMotorcycle` | 5, "Returned" |

**In the pipeline, one break only, B5**: the last step, so the same run shows that the four before it pass there. The other four are proved locally: what differs between them is the step, and the way from a failed test to a red job with its artifact is the same. This work pushes only to its own branch, so the break goes there and leaves again:

1. The pull request is a draft, before the review, and its check is green.
2. B5 is one commit alone at the tip of `claude/project-thread-xmdolu`, pushed. Nothing else is pushed until its run ends, because a new push cancels it.
3. The run is recorded in `evidence/`: the red check, the artifact listed, and its trace downloaded and opened at the failed step.
4. The commit is removed from the branch, which is pushed with `--force-with-lease`. `git log origin/main..HEAD` does not show it, and `git diff origin/main -- web/src` is empty.
5. The evidence is committed, the checks are green again, and only then the pull request leaves the draft. So the break is in no commit that reaches `main`.

### How it runs on this machine

The containers of the development stack stay up. From the root of the worktree, after a commit, because the copy is made from `HEAD`:

```
folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
(cd "$folder/web/e2e" && npm ci && npx playwright install --only-shell chromium)
bash "$folder/MotorcycleRental/end-to-end.sh"
bash docs/milestone-2/038-end-to-end-test/evidence/breaks.sh "$folder"
bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
```

The copy gives other names and ports to the database, the broker and the storage. The project name of the script is its own there too, and the script removes its volumes itself; `remove` then erases the images and compares what belongs to others with before. `local-copy.sh` is not changed. The ports 4200, 8080 and 8180 must be free, which `make` checks. The pipeline runs the same script in the checkout.

### Verification commands

| Check | Command | Expected |
|---|---|---|
| The path, locally | the block above | 2 passed, exit 0 |
| The breaks | `breaks.sh` | five times red at the expected step, each with a trace |
| `web/` as before | in `web/`: `npm ci`, `npm run lint`, `npm test`, `npm run build`, `npm audit --omit=dev` | exit 0, 473 tests |
| The new package | in `web/e2e`: `npm ci`, `npm audit` | 0 vulnerabilities |
| The image has no test | `docker build` of `web/` with its build stage, and list `/web/e2e` | it does not exist |
| The pipeline | `gh pr checks <number> --watch` | "End-to-end test" passes; time written in `result.md` |
| The pipeline, broken | the commit of B5 on the draft; `gh run download <run>`; `npx playwright show-trace <trace.zip>` | red, with the trace at step 5 |
| The break is gone | `git log origin/main..HEAD` and `git diff origin/main -- web/src`, after the push | no commit of the break, no difference |
| Pages | `check-artifacts.mjs`, `check-references.mjs`, `check-roadmap.mjs`, `check-plan.mjs`, `check-ui-cases.mjs`, `check-test-cases.mjs`, `check-architecture.mjs` | 0 problems |
| Secrets, also in the evidence | the command of the [pages guide](../../guide/pages.md); no path of the machine in `evidence/` | no leaks |

No trace is committed: it has the passwords of its run. The evidence is the output in text, and the name and size of the artifact.

### Criteria and proof

| Criterion | Proof |
|---|---|
| The workflow runs the scenario on pull requests and passes | The green check of the pull request of this issue |
| Breaking any step makes the job fail with a trace attached | B5 in the pipeline; B1 to B5 locally |
| The functional and UI cases | The table of the steps and the cases; in part as PA-160 says |

### Files the coder may touch

- New: `web/e2e/` (the four files), `MotorcycleRental/end-to-end.sh`, `result.md` and `evidence/` of this folder.
- Changed: `web/.dockerignore`, `web/.gitignore`, `web/angular.json` (`lintFilePatterns` only), `.github/workflows/ci.yml`, `.github/rulesets/main.json` (one line), `.github/dependabot.yml` (`/web/e2e` beside `/web`).
- Checker: `docs/milestone-2/088-ui-test-cases/evidence/check-ui-cases.mjs`. It asks a file of every test of a closed issue, and does not accept one after "end to end": it has to, and look there for the number of the case, which the comments of the steps have.
- The pages below. Nothing in `infra/`, `.claude/`, `MotorcycleRental/src`, `MotorcycleRental/tests` or `web/src`.

### Records, in the same pull request

- `docs/roadmap.html` (`SNAPSHOT`) and `docs/roadmap.md`: #38 closed. `docs/milestone-2/roadmap-andamento.md`: row T90, PA-159, PA-160. PA-149 and PA-99 stay as they are.
- `docs/milestones.md`: D312 to D314; NFR-05 where it says that the end-to-end test is #38.
- `docs/risk-analysis.md`: RK-89, the end-to-end test fails with nothing wrong in the product (a download, a slow start, the clock), and people learn to ignore it or it blocks every pull request. Proposed 2 x 2. Answer: no fixed wait, no retry, a limit for each step, the trace. And in RK-11, what a public trace holds (D314).
- `docs/test-plan.md`: the level, the engine (D312), section 6 (the pipeline runs it; this test makes its data and uses the real day), section 7 (the number of checks), version.
- `docs/ui-test-cases.md`: the file after "end to end (#38)" in the 19 rows, the sentence that the path is not automated, section 5, version. `docs/functional-test-cases.md`: the row of #38 leaves section 9, which lists open issues.
- `docs/architecture.md` (NFR-05) and `docs/architecture-target.md` (the drawing says the test is to come). The traces of `docs/requirements-specification.md` and `docs/scope.md` name #38 already: read them, and change only a state that became false.
- `CLAUDE.md`: "State", and a row in "Commands". `docs/guide/testing.md`: the command, and a pattern (who changes a screen of the path runs it; each run needs a new stack). `docs/guide/cloud.md`: the number of checks of the ruleset. `README.md`, in Portuguese and in UTF-8: the tool and the command.
- Search also for "seven" checks and for "end to end" in every page.

## Decisions for the owner

- **PA-159: should "End-to-end test" be a required check of `main`?** Recommended: yes. The pull request adds its line to `.github/rulesets/main.json`, and **after the merge**, with the word of the owner, the file is applied with the `PUT` of the [cloud guide](../../guide/cloud.md), as it was done with "Front end" in #31. The merge does not wait for it. Applied before the merge it would block every other open pull request, whose branches have no such job; after it, they are updated with `main`. The cost: a failure of a download or of GitHub also blocks. Other option: leave it out, and a red one depends on whoever merges reading it; then the line leaves the file.
- **PA-160: some cases are met with the data of one run and not with the ones written in the case** (third column of "The steps and the cases"). Recommended: accept, because each missing part has its test at a lower level. Other option: fill the stack with the seven motorcycles and a second rental before the path, which makes it slower and proves again what the component tests prove.

## Not confirmed

What the plan says of Compose, Playwright, Vitest and GitHub Actions was read on 2027-01-02 in their documentation or source, and not run. What only a run can tell:

- **The order of the parts of a date field**, with the argument and the variable, on this machine in Portuguese and on the runner. The check of the value after the typing tells.
- **The version 1.66.1 of Playwright**: no open advisory was found. `npm audit` and the gate tell.
- **ESLint**: the rules of `web/` accept the two new files. The lint tells.
- **Dependabot**: `directories` with two folders for npm. Its page has no such example and no restriction; the same file uses it for NuGet and Docker.
- **The times of the jobs** are estimates from #27, and so are the limits of 12 and 18 minutes; the first run measures them.
- **The requests of the busiest minute**, against the limit of 100 (scenario 18).
