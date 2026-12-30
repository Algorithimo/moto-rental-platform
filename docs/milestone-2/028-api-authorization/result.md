# Result of #28: protect the API with tokens and roles

2026-12-29. The API believes only a token signed by the identity provider. It is closed by default, each endpoint says which role may call it, and the log says who called. Which driver owns which record is #29.

## Acceptance criteria

| Criterion | State | Evidence |
|---|---|---|
| The authorisation matrix is covered by integration tests | Met | `AuthorizationMatrixTests`: one row for each endpoint, by no token, driver and administrator. The status of each cell is written in the test. An endpoint with no row or with no mark, and policies closed to everybody, turn the suite red ([suite](evidence/02-suite.txt), [breaks](evidence/03-deliberate-breaks.txt)). The same table by `curl`, with tokens of Keycloak: [05](evidence/05-matrix.txt) |
| `/health` stays anonymous | Met | `PublicAddressesTests`; [05](evidence/05-matrix.txt); the smoke test asks it with no token ([04](evidence/04-smoke.txt)) |
| Swagger can call a protected endpoint after signing in locally | Met | [07](evidence/07-swagger.png): signed in through the page of Keycloak as the test administrator, the list of motorcycles answers 200 (the token is covered in the image). With a token pasted in, too |

## Verification

V3 to V8 ran on a separate copy of the stack ([local-copy.sh](evidence/local-copy.sh), [checks.sh](evidence/checks.sh)), erased at the end.

| # | Result | Evidence |
|---|---|---|
| V1 | Passed, after one change: the package brought a vulnerable one (below) | [01](evidence/01-restore.txt) |
| V2 | Green: 606 unit and 616 integration (598 and 540 before). Each break made on purpose is red | [02](evidence/02-suite.txt), [03](evidence/03-deliberate-breaks.txt) |
| V3 | `SMOKE TEST PASSED` | [04](evidence/04-smoke.txt) |
| V4 | Every row is as the matrix | [05](evidence/05-matrix.txt) |
| V5 | Provider down with the keys in memory: 200. API restarted with no provider: 500 with a token, 401 without, readiness 200. Provider back: 200, with no restart of the API | [06](evidence/06-provider-down.txt) |
| V6 | Passed | [07](evidence/07-swagger.png) |
| V7 | The `sub` of each person in the entries, and no e-mail, name or token | [08](evidence/08-log.txt) |
| V8 | **In part**: every script ran and ended well but one. The characterization (`docs/issues/004-dotnet10/run.sh`) was not run, because the lock it shares with other sessions does not open in this kind of session. Its two files changed, and only their syntax was checked | [09](evidence/09-scripts.txt) |
| V9 | Every checker with 0 problems | [10](evidence/10-pages.txt) |

The items of "Not confirmed" were all seen. The main one: a check of our own of the issuer **takes the place** of the comparison of the library, and is not added to it (`TokenTests.The_issuer_of_the_setting_decides_and_not_the_one_of_the_document`). Without it, a wrong setting refused nobody.

## What it costs in time

| | Before | After |
|---|---|---|
| Integration suite on this machine | 2 min 12 s, 540 tests | from 2 min 22 s to 2 min 47 s in several runs, 616 tests |

The smoke test took about three minutes on this machine, with the build of the images and the download of Keycloak in it, so it does not compare with a run that has them.

## What differs from the plan

- **An advisory.** The plan found none. `JwtBearer` 10.0.16 brings `Microsoft.Bcl.Cryptography` 10.0.2, with a high one (GHSA-jhxf-6qff-p2jg), and the restore failed. The fixed version, 10.0.16, is asked for directly in the project of the API, with the reason beside it.
- **415 before or after 403.** The plan said that a content type nobody takes is told with none of the marks. It is so only for the photo. On the actions that take JSON, who has the wrong role gets 403 first. The test says both.
- **The order of the clock.** `AddAuthentication` registers a clock of the system when there is none, and 61 tests failed with two. The clock of the business is registered before it.
- **The test of the limits counted calls to the provider** and failed only in the whole suite: after a token of another issuer, the library may read the keys again in the background. It now uses no such token.
- **The published environment.** With no issuer the API does not start, and the template of the cloud gives none. It is off, and was left to the migration (PA-100).

## What the review and the gate found

- **The test of the matrix agreed with the API.** The status of a "yes" was asked of the API itself, with both roles, so an API that refused everybody passed all 20 rows. The reviewer showed it by closing the three policies. The status of each cell is now written in the test, and the same break turns the 17 protected rows red ([03](evidence/03-deliberate-breaks.txt), the last two breaks).
- **The gate of the pull request was red.** The scanner took `password="TEST_${person^^}_PASSWORD"`, in `MotorcycleRental/client-agent/entrypoint.sh`, for a password: it is the name of the variable that holds one. Every commit counts, so changing the line would not help. On 2026-12-30 the owner accepted an exception in `.gitleaks.toml` for that file and that value alone; a real password in the same file is still refused ([11](evidence/11-gate.txt)). The commits were not rewritten.
- **`main` moved during the work.** #87 took D199 to D201, PA-98 and PA-99, so the ones of #28 became D202, D203 and PA-100.

## Records of closed issues that were not changed

`docs/milestone-1/212-one-conversion/measure.mjs`, `docs/milestone-1/180-business-day/container-check.sh` and `docs/milestone-2/027-local-identity-provider/evidence/checks.sh` call the API with no token. They are evidence of their day and would now receive 401. The ones the guides tell to run again were changed.

## What was learned about the practice

- **The matrix as the specification** was read by people and run by the test from the same table. Comparing it with the endpoints the API really has is what makes it worth keeping: a list that nobody compares would be right only on its first day.
- **The deliberate breaks showed which line each test keeps**: without the check of our own the setting of the issuer refuses nobody, and a limit of time given only to the line, or only to the wait, looks right and is not.
- **A provider made by the tests** can be silent, fail half way and change its key. The real one was needed for two things only: the browser, and the addresses inside Compose.

## Open

- A driver who signed in reads and changes the record of another one: #29 (RK-01).
- The prototype of #87 still marks two choices of #28 as not decided. They are: the available motorcycles ask for a sign-in, and keys that cannot be read answer 500. No screen changes.
- PA-97: the sign-up tells who signed in that a company number or a licence is registered.
- PA-100: the measurement workflow has no token, and the template of the cloud has no issuer.
- The owner was not asked about the tolerance of 30 seconds between clocks (D202).
