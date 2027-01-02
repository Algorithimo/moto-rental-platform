# Test plan

Version 1.27, 2027-01-02 (1.27 names the component tests of the screens that ask again, #70; 1.26 says that the eighth check was applied, #38; 1.25 has the end-to-end test in the pipeline, with its engine, its data and the eighth check, #38; 1.24 names the component tests of the screen of the return, #37; 1.23 names the component tests of the screens of the rental, #36; 1.22 names the component tests of the screens of the driver, #35; 1.21 adds the two checks of the C# code to the quality gate, #344; 1.20 names the component tests of the notifications, #34; 1.19 says in RK-14 what proves the confirmation of a payment, #68; 1.18 names the component tests of the fleet and looks again at finding 1, #33; 1.17 names the tests of the sign-in and of the menu, #32; 1.16 says in RK-10 what proves that the photo is asked before a rental, #57; 1.15 says that the component tests of the screens started with the page of #31 and looks again at finding 1; 1.14 says in RK-03 what proves the content, the storage and the reading of a photo, #24; 1.13 says in RK-01 what proves that a driver reaches only what is theirs, #29; 1.12 points to the UI test cases and keeps one browser engine, D204, #88; 1.11 points to the functional test cases and says which risks have tests and no case, #86; 1.10 answers the finding about the contract test, D189, #84; 1.8 says that the simulation refuses a date too far ahead, shows the exposure of RK-06 and RK-07 when they entered, counts 19 high risks and says that the performance check is run by hand, #281; 1.7 dates the sentence that no test existed and says where the tests of today are told, #273; 1.6 adds to RK-32 the date after the last day a return accepts, #266; 1.5 adds to RK-02 the first day of each plan, #257; 1.4 says that the ruleset of the file is applied, #204; 1.0 accepted at the LCO gate; 1.1 adds the response-time target; 1.2 names the check that measures it, #138; 1.3 names the gate of the pull requests and the ruleset that enforces it, #204; 1.9 moves the end-to-end test to the local Compose stack while the published environment is off, until Milestone 5). Steps 13 and 14 of the method ([scope.md](scope.md)). Derived from the [risk analysis](risk-analysis.md) v1.0. Accepted under the owner's standing instruction; confirmed by the owner with the go of the LCO gate on 2026-12-22.

## 1. Objective and what is out

The plan says which kinds of test exist in this project, what each one proves, in what order they are written and what must be green for a milestone to close. The order is decided by risk.

Out of this plan: the test cases themselves (the functional ones are in [functional-test-cases.md](functional-test-cases.md), and the UI ones in [ui-test-cases.md](ui-test-cases.md)), and the choice of each test library, which is made in the first issue that needs it, with the options shown to the owner.

When this plan was written, on 2026-12-22, there was no automated test in the repository ([diagnosis.md](diagnosis.md)). Each line names the issue that makes it real; what exists today is told by requirement in [milestones.md](milestones.md).

## 2. Functional tests: the pyramid

Many fast tests at the base, few slow ones at the top.

| Level | What it proves | Runs against | Introduced by |
|---|---|---|---|
| Unit | A rule gives the right result for each case: pricing, dates, value objects, validators | Nothing outside the process; the clock is injected | #5, #6 |
| Integration | The parts work with the real thing: queries, unique indexes, concurrency, publishing and consuming an event | A real PostgreSQL and a real RabbitMQ in containers | #7, #8 |
| API | A request through the real HTTP pipeline gets the right status and body, including roles and refusals | The API in memory with real dependencies | #7, then every issue that adds an endpoint |
| End to end | Steps 1 to 5 of the happy path, in a browser: Chromium, the one of the version of Playwright (D312); step 6 is of the operator, not of a screen | A new local Compose stack for each run (`MotorcycleRental/end-to-end.sh`); the proof in the published environment is #308 | #38 |

Beside the pyramid:

| Kind | What it proves | Introduced by |
|---|---|---|
| Architecture tests | The direction of dependencies between layers holds | #58 |
| Smoke test | The image starts and answers, locally and after each deploy | #11, #17 |
| Exploratory testing in sessions | What no scripted case looked for, by a client agent in its own sandbox with a charter | #59 |
| Component tests of the screens | Each screen and state behaves as its UI test case says | #31 (the first, on the home page of `web/`, with Vitest) #32 (the sign-in and the menu) #33 (the fleet and the registration), #34 (the notifications) #35 (the sign-up, the photo and the registration of the driver) and #36 (the list, the confirmation and the rentals of the driver) and #37 (the return), and #70 (the payment, and the screens that ask again) |

## 3. Non-functional checks

| Kind | What is done | What is not done, and why |
|---|---|---|
| Security | Scanning of dependencies, code and secrets on every push (#10); a pull request that brings a secret, a file that `.gitignore` names or a package with a known vulnerability is refused before the merge (`.github/workflows/gate.yml`, #204); tests of roles and of data bound to the person (#28, #29); signature and age of a payment confirmation (#68); content and name of the photo, and who reads it (#24) | No penetration test: outside the size of this project |
| Performance | The smoke test has a time limit, so a start or an answer that hangs fails. Target of NFR-16: 100 ms of server time at the 95th percentile, instance running; measured by a performance check run on demand against the published API (`.github/workflows/response-time.yml`, #138, [ADR 0010](adr/0010-response-time-measurement.md)), which fails above the target. The published environment is off since 2026-12-29: no run until #308 | No load test for a volume of users: no requirement states a volume. No time is claimed before it is measured |
| Compatibility | The end-to-end test runs in one browser engine | Other browsers and screen sizes are a declared gap, kept as one engine when the [UI test cases](ui-test-cases.md) were written (D204) |
| Usability | The prototype is approved running by the owner before the screens are coded (#87); a visitor walks the demo alone (#49) | No test with outside users |

## 4. Planned tests for the high risks

One row per risk that was rated high when it entered the register; the ratings of today are in the [register](risk-analysis.md). A risk is not considered mitigated until these tests exist and pass.

| Risk | Exposure when it entered | What is tested | Level | Issue |
|---|---|---|---|---|
| RK-01 | 9 | Without a token, every protected route answers "not signed in"; a driver token is refused on administrator routes; a driver cannot read or change another driver. The first two are proved by `AuthorizationMatrixTests` (#28) and the third by `CrossDriverTests` (#29) | API (integration through HTTP); end to end for the sign-in | #28, #29, #38 |
| RK-02 | 9 | Each plan: on time, one day early, one day late, first day of each of the five plans, charged as one day, last day; penalty rates; extra-day charge | Unit | #5, #257 |
| RK-03 | 9 | A file whose content is not an image is refused whatever its name; a name with folder segments cannot leave the storage. Both are proved by `LicencePhotoFormatsTests` and `LicencePhotoUploadTests`, and the reading by `LicencePhotoReadingTests` (#24). A stored photo is read back after the containers are made again: checked by hand on the local stack | Unit for the checks; integration against the storage emulator | #24 |
| RK-04 | 9 | The image starts with the configuration of the cloud and answers the health endpoint; it starts with no broker configured | Smoke test of the container and after each deploy | #11, #15, #16, #17 |
| RK-05 | 6 | With the broker down, a registration succeeds and its event is delivered when the broker returns; with the database out for the worker, an event stays in the queue and its notification is stored once when the database returns | Integration with a real broker and a real database | #8, #56, #211 |
| RK-06 | 6 | Many requests for the same motorcycle at the same moment: exactly one rental; the same for one driver; the test is proven by removing the protection and seeing it fail | Integration with a real database | #7, #64 |
| RK-07 | 6 | Two returns of one rental at the same moment: one accepted | Integration with a real database | #64 |
| RK-08 | 6 | A simulation and a return dated before the start are refused | Unit | #5 |
| RK-09 | 6 | A rental created today starts tomorrow, whatever the client sends; the clock is injected | Unit | #5, #6 |
| RK-10 | 6 | A driver with no photo is refused; with a photo, accepted. Proved by `RentalCreationTests` (the rule and its place among the others), `RentalFlowTests`, `ConcurrencyTests`, `IdempotencyTests` and `LicencePhotoUploadTests` (#57) | Unit; API (integration through HTTP) | #57 |
| RK-11 | 6 | Secret scanning on every push; a pull request is refused when one of its commits brings a secret or a password in a form the scanner knows, a path of a user's folder, text in UTF-16 with a byte order mark or a file that `.gitignore` names; the image starts only with configuration from the environment | Scanner in the pipeline; smoke test | #10, #15, #204 |
| RK-12 | 6 | The budget alert exists; the teardown command leaves no resource | Infrastructure checks, by command | #13 |
| RK-13 | 6 | The solution builds and the whole suite passes on the supported runtime | Build and suite in the pipeline | #4, #9 |
| RK-14 | 6 | A confirmation with a wrong signature or too old is refused; the same confirmation twice is recorded once, also at the same moment. Proved by `WebhookVerifierTests`, `PaymentWebhookTests` and `PaymentWebhookFailureTests`, and against the real simulator by `PaymentWebhookWithSimulatorTests` (#68) | Unit; API (integration through HTTP); integration with the simulator | #68 |
| RK-15 | 6 | Every claim of the README maps to a file or a link that answers | Verification list of the issue | #3, #50 |
| RK-16 | 6 | Not a test: followed by the order of work and reviewed at each gate | Review at the gate | – |
| RK-27 | 6 | The server time of each endpoint of the happy path, 95th percentile, is within 100 ms with the instance running; the first request after a scale to zero is measured and reported apart | Performance check run by hand against the published API (`.github/workflows/response-time.yml`) | #138 |
| RK-28 | 6 | A sign-up without a licence category is refused; a return with no date is refused; the parts of a simulated return add up to its final amount. An exploratory session of the client agent is repeated before a milestone closes, because these were found by a stranger and not by a scripted test | Integration with a real database; exploratory session | #129, #130, #131, #59 |
| RK-32 | 6 | A return dated before the day it is registered, or after the last day accepted, is refused and nothing is recorded, with a date before and after the expected end; one instant in two time zones gets the answer of each; the simulation takes any date from the start on, except one so far ahead that the amount passes the largest a rental keeps | Unit; integration with a real database | #206, #266 |

Medium and low risks are tested by the acceptance criteria of their issues; their cases are in the [functional test cases](functional-test-cases.md), by risk in section 10. RK-17, RK-25 and RK-31 have tests and no case there, because their use cases are not detailed.

## 5. Order

1. By exposure: the tests of a higher risk are written first, when the backlog allows.
2. The backlog adds its dependencies: no integration test before the runtime upgrade (#4), no end-to-end test before the screens.
3. So the first tests written are the pricing and date rules (#5, #6: RK-02, RK-08, RK-09), then the database and the broker (#7, #8), then concurrency (#64: RK-06, RK-07), all in Milestone 0.
4. RK-01 (no authentication, until #28) and RK-03 (file storage) are the two highest risks whose tests come late, in Milestones 2 and 1. The interval is described in the risk analysis and is a decision for the owner.

## 6. Test data and environments

| Environment | What runs there | From |
|---|---|---|
| Local | Unit tests alone; integration and API tests with containers started by the tests | #5, #7 |
| Pipeline | The whole suite on every pull request; the end-to-end test in a job of its own, with a new stack | #9, #38 |
| Published (off since 2026-12-29) | Smoke test after each deploy; the check at the public URL | #17, #308 |

Test data is invented and fixed in the tests: plates, company and licence numbers that are valid by format and belong to nobody, and dates relative to an injected clock, never to the real day. The end-to-end test is the exception: it makes its data at each run, and its day is the real one, read from the screen. Demo users are named in the realm file of the local identity provider (`MotorcycleRental/keycloak/import/moto-rental-realm.json`, #27), created at its first start with random passwords kept in the `.env` of the machine, and reset by the demo walkthrough (#49). No real personal data is used anywhere.

## 7. Entry and exit criteria, and the quality gate

An issue of code:

- **Enters** when its dependencies are closed and its scenarios or test plan are written in `plan.md`.
- **Exits** when its acceptance criteria are met and the quality gate is green.

**The quality gate** is one check that can be run, not an opinion:

| When | The check | Green means |
|---|---|---|
| Before the pipeline exists (until #9) | `dotnet test MotorcycleRental/MotorcycleRental.sln`, output saved in `evidence/` | Every test passes, none skipped without a reason written beside it |
| From #9 | The required checks of the pull request, listed in the ruleset of `main` (`.github/rulesets/main.json`) | All green; a red check blocks the merge. Since 2026-12-28 (#204) the ruleset asks for the checks of the file (six then; seven since #31, "Front end" the seventh, applied right after its merge; since #38 the file asks for eight, "End-to-end test" the eighth, applied on 2027-01-02, PA-159) and a branch up to date with `main`, and refuses a direct push, with no exception for anybody |
| From #344 | "Build and test" also refuses any warning of the build (`-warnaserror`) and C# code out of format (`dotnet format --verify-no-changes`) | Both steps green, before the tests run. The rules are in `MotorcycleRental/.editorconfig`, each one turned off with its reason |
| From #17 | The smoke test after the deploy | The published environment answers. Suspended since 2026-12-29, while the environment is off, until Milestone 5 |

A GitHub milestone closes when the gate is green on `main`, the results are reported per requirement and the risk register was rated again. The IOC gate of the method (end of Milestone 2) needs, in addition, the end-to-end test green against the local Compose stack; the proof in the published environment is #308. A test that fails is never switched off to pass a gate; if it is wrong, it is corrected in its own pull request with the reason.

## 8. Defects

A defect is first reproduced by a test that fails, then the commit that introduced it is found with `git bisect`, then it is fixed ([CLAUDE.md](../CLAUDE.md), "Defects"). In the same pull request the defect is compared with the risk register: a foreseen risk that happened, or a new row.

## 9. Who does what

| Who | Does |
|---|---|
| The owner | Decides the gates; approves the prototype running; walks the demo |
| The assistant | Writes scenarios, tests and code; runs the gate; reports |
| The client agent | Explores the published or local application in its own sandbox (#59) |
| The pipeline | Runs the suite and the scanners on every pull request; the ruleset of `main` blocks the merge while a required check is red or running (#204; which checks are required today is in section 7) |

## 10. Reports

At the end of each GitHub milestone, one table in [milestones.md](milestones.md): each functional requirement touched in the milestone, the tests that cover it and their result; the risks whose rating changed; the defects found and whether the register had foreseen them. Only what was run is reported; a suite that was skipped is reported as skipped.

## 11. Findings

For the owner at the LCO gate; nothing was created or changed.

1. There is no separate level of contract test: the shape of the API is checked only by the API tests of each endpoint. Proposal: keep it so until the Angular screens exist; decide with the architecture overview (#84) whether the generated API description becomes a checked file. Answered on 2026-12-29 (D189): kept as it is. Since #133 `ApiDocumentTests` already fails when an operation or a field of an answer is added, removed or renamed; the fields inside `items` of the paged lists and the type of each field are not compared. Looked at again in the plan of #31, when a first client of the API exists: its only call is `/health`, which is not in the description, so the types are written by hand and no file is checked (D233); #33, the first to read a documented body, looks at it again. Looked at again in #33 (D248): kept. The difference it saw, the `data` of a success, passed every component test and was found by the browser check.
2. Answered at the LCO gate: the owner set a target of 100 ms (NFR-16, RK-27). It needed a performance check, which no issue of the backlog had; the issue is #138.
3. The end-to-end test covers one browser engine. Proposal: decide with the UI test cases (#88). Answered on 2026-12-29 (D204): one engine.

## 12. Traceability

| From | To | Result |
|---|---|---|
| Risks rated high when they entered the register | Planned tests | 19 of 19 have a row in section 4; 18 are tests or checks and 1 (RK-16) is a review at the gate |
| Levels of the pyramid | Issues | 4 of 4 name the issue that introduces them |
| Non-functional kinds | What is done | 4 of 4 say what is done and what is not |
| Quality gate | A command or a check | 3 moments, each with its check |
