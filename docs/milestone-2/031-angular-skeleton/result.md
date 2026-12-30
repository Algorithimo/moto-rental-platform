# Result of #31: Angular skeleton

2026-12-30. Plan: [plan.md](plan.md).

## What was done

`web/` is an Angular 21 application (standalone components, signals, routing): a home page that asks `GET /health` and says whether the API answers, with "Try again", and a page for an unknown address. It reads `/config.json` before it starts. The service `web` of the Compose file serves it with nginx at `http://localhost:4200`, the API accepts that origin and no other, the pipeline has the job "Front end", and `.github/rulesets/main.json` asks for it. No C# file changed.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| The front end opens on the local Compose stack and shows the API status | met | [c1-c2-c4-browser.txt](evidence/c1-c2-c4-browser.txt), the four screenshots, [smoke-red-green.txt](evidence/smoke-red-green.txt) |
| CI runs lint, tests and build for `web/` on pull requests | met by the run of the pull request | the job "Front end" of the pull request; [c5-front-end-red.txt](evidence/c5-front-end-red.txt), run locally |
| The API no longer allows any origin | met | the tests of #159, in the whole suite; check 23 in [smoke-red-green.txt](evidence/smoke-red-green.txt) |

## Checks

| # | Result |
|---|---|
| C1 | "The API is available". The only violations of the policy in the console are of the script and the style that the antivirus of the machine adds to every page; the header read with `curl` is the one of the template |
| C2 | Unavailable with the API stopped; available after "Try again" |
| C3 | No `API_URL`: nginx stops with `unknown "api_url" variable`. Empty: unhealthy. Folder of the configuration not writable: unhealthy. Each time `up --wait` ends with 1 ([output](evidence/c3-web-without-its-address.txt)) |
| C4 | `http://127.0.0.1:4200`: unavailable, with the refusal of the origin in the console. The known limit (RK-67) |
| C5 | Lint error, red test, type error: each command ends with 1. With no test file, `npm test` ends with 1 too |
| C6 | `npm audit`: 0, after the changes below ([web-verification.txt](evidence/web-verification.txt)) |
| C7 | 752 unit and 755 integration pass, 0 failures; smoke test passes |
| C8 | 0 problems, 0 differences ([output](evidence/c8-checkers.txt)) |

Unit tests of `web/`: 25 pass ([red and green](evidence/unit-red-green.txt)).

## What differs from the plan

- **The image does not hold `public/config.json`** (`web/.dockerignore`). The plan said that with the template not written "`/config.json` is not ours" and the container unhealthy. It was not so: the default of nginx served the file of `ng serve`, healthy, with the address of the SDK. Seen in C3; a check of the smoke test keeps it.
- **C3, the folder not writable:** the container runs as user and group 1000. As user 1000 alone it keeps group 0, which may write there.
- **C5 was run locally**, not in a sample branch: only the branch of the issue is pushed, and a commit that breaks the build does not enter it. The red of the job on GitHub was not seen.
- **C6 needed `overrides`** in `web/package.json`: `npm audit` named 27 packages of the build tools (`tar`, `semver`, `minimatch`, `glob` and the ones of `beasties`), all with fixed versions, some of them a major ahead of what Angular CLI 21 asks. `typescript-eslint` went to 8.79.0. Lint, tests and build pass with them; `ng add` and `ng update`, which use `tar` and `pacote`, were not run after the change.
- **RK-67 points to NFR-07**, not to FR-32: with a functional requirement the checker of the functional cases asks for a case, and none proves this risk.
- **Red of test 1** was the module that did not exist (a compile error). Test 9, of the other statuses, started green and was seen failing with the rule broken on purpose.
- `typescript-eslint`, `eslint` and `@eslint/js` came with `ng add angular-eslint`; `prettier`, `@angular/forms`, `.vscode/` and the README of the CLI were removed.

## The required check

The owner decided on 2026-12-30 that "Front end" is required (PA-117). The file `.github/rulesets/main.json` has it. **The ruleset on GitHub is applied right after the merge, not by this pull request.** Until then the pages that count the checks say what the file asks.

## The gate of the pull request, beyond the plan

The plan did not list `.gitleaks.toml`. "Secrets, files and packages" refused 6 lines of the pull request, all false positives: the folder of the home page is named `home`, and the rule `machine-user-path` read its import and the name of its file as the folder of a user. Every commit counts, so renaming the folder would not be enough without rewriting the branch. The owner chose an exception instead of a rewrite. It names one rule, three files (`README.md`, `web/src/app/app.routes.ts` and the plan of this issue) and one value, the folder `home` in a folder `home`, with or without `.ts`; the reason is in its comment. What it lets pass: that same value in those three files, also if it one day were the folder of a user of that name. Proved with gitleaks 8.30.1 and the options of the workflow: 0 findings over the range, the 6 without the exception, and another name in one of the three files, or the same value in another file, still refused ([output](evidence/c9-gate-exception.txt)).

## What was not checked

- The front end by `npm start` against the API run by the SDK.
- The time of the first connection to `localhost:8080` in a browser.
- The browser was Chromium only, on a machine whose antivirus adds content to the pages.

## What was learned about the practice

The unit tests found nothing that the plan had not foreseen. The defect of the image was found by the check outside the tests (C3), which the plan had listed: a failure that depends on how the container is built is not seen by a test of the code.
