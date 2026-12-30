# Progress: close the open issues of Milestone 1 in the order set by the architecture review

Mode: recommended (asked by the owner on 2026-12-24) &nbsp; Baseline: 242 unit and 107 integration tests after #163 &nbsp; Proof of the goal: every issue below closed by a merged pull request with CI green, its criteria proven in `docs/milestone-1/NNN-*/evidence/`, and the behaviour verified at the public URL (where a request to it can show the change: `CLAUDE.md`, "Working in a loop").

The plan is the order of work in [roadmap.md](../roadmap.md) (timeline entry of 2026-12-24); each issue is its own specification, with `plan.md` and `result.md` in its folder. This page is where a session resumes from. Roles: the orchestrator plans, integrates and records; a coding agent builds one issue in its own worktree with the test first; a reviewing agent approves or rejects with proof.

## Handover to Milestone 2

For the session that starts Milestone 2. Only what no other page says; the rest is a link.

1. **State.** The issues of Milestone 1 that do not wait for the sign-in are done, #274 to #281 last. The owner approved Milestone 1 and ordered Milestone 2 to start on 2026-12-29.
2. **Baseline.** 598 unit and 540 integration tests. Start from the merge of the pull request of #281: `git log --merges --grep=issue/281`.
3. **Order.** #282 (threat model) before #26; then #26 to #30, the sign-in, which treat RK-01 ([risk analysis](../risk-analysis.md)).
4. **Left open in Milestone 1.** #23, #24, #25, #56, #57 and #166 until the sign-in (all open on GitHub on 2026-12-29, #56 too, although the outbox it asked for works, [`CLAUDE.md`](../../CLAUDE.md)); #253 and #254 after Milestone 2. PA-56 is read again before #23.
5. **For #28 and #29.** A resource of another driver is answered 404 (D150). The check of the owner covers also the reading of a driver and of a rental by id, and the simulation. The caller enters the scope of the idempotency key. The sign-up with the document of someone else is treated there.
6. **For #39.** A change of plate also invalidates the cache (D150).
7. **For the prototype, #87.** It is a stop. Doubts of the design with no answer: the photo of the licence is not served; a rental gives only `motorcycleId`; "no motorcycle registered" and "all rented" look the same; a refusal has no stable code to translate; a JPEG or HEIC photo is refused; the search of a driver by identifier gives personal data with no sign-in.
8. **Stops.** Those of [`CLAUDE.md`](../../CLAUDE.md). The permission of 2026-12-29 to change `.github/` was for #276 and #279 only.
9. **Audit.** The last whole security audit was at `2d79269` ([milestones](../milestones.md)); what came after, from #266 on, was reviewed task by task only.
10. **What changed in the way of working.** Line endings are LF ([known hurdles](../../CLAUDE.md#known-hurdles)). The pipeline fails on the checkers and on a vulnerable package ([pages](../guide/pages.md), [cloud](../guide/cloud.md)). The characterization has containers of its own (`issues/004-dotnet10/run.sh`). Refusals are in one place ([patterns](../../CLAUDE.md#patterns)). The proof at the public URL is a comment on the issue ([loop](../../CLAUDE.md#working-in-a-loop)).

### Confirmed by the owner on 2026-12-29

Decisions taken under the standing instruction and confirmed by the owner on 2026-12-29 (the open points below were not), each with its line in [milestones.md](../milestones.md): D20 to D40, D42 to D45, D48 to D59, D62, D65 to D66, D68 to D74, D79 to D81, D83 to D84, D86 to D91, D93 to D96, D98, D100, D103 to D105, D110 to D114, D118 to D120, D122 to D125, D127 to D131, D134, D138, D140 to D141.

The last ones, and the parts that were still to confirm of decisions that the owner took or that were replaced in part:

- D106: the guard of the planner lets the agent finish after three refusals and the checker does not read the content of a plan (taken under the standing instruction); nothing measured the quality of a plan yet, to confirm (PA-49, answered since by #203)
- D108: the choices of the gate of `main` were taken under the standing instruction, except NuGet Audit, replaced by D161
- D121: the warning of a refusal by the limit names no address, to confirm
- D148: The open risks are rated again at the end of Milestone 1
- D152: The new checks are steps at the end of the job "Build and test", not a job of their own
- D153: the whole roadmap is compared with GitHub each Monday and by hand, in a workflow of its own that is not a required check
- D154: the code references are checked in `README.md`, `CLAUDE.md`, `docs/*.md`, `docs/guide/*.md` and `docs/adr/*.md`, found at each run; the folders of the issues are left out
- D155: a plate in small letters or with spaces around it is accepted on both paths, registration and change of plate, and is kept in capitals
- D158: The characterization of the API brings its own database and broker, with the images read from the Compose file
- D161: the warnings of the package audit become errors only with the property that the step "Restore" of the pipeline passes, so a vulnerable package brought by another stops a merge (the owner decided to replace that part of D108)
- D162: A restore that could not read the advisories (`NU1900`, `NU1905`) fails in the pipeline
- D163: The build of the image restores without the property
- D164: Only the factory `ApiResponse.Failure` is removed
- D167: Each operation lists the refusals it expects, of four named kinds
- D168: A refusal returned without an exception stays outside the single place and unlogged
- D169: No architecture test forbids a `catch` in a service
- D170: a dated section may be added to an accepted ADR
- D171: a use case with its endpoints and no screen counts as existing
- D172: the guide of the API keeps paths that run; lists of errors are in the document of the API

Open points, each told below in this page:

- PA-28: the two headers `Idempotency-Replayed` and `Retry-After` are not exposed by CORS (the expired keys are removed since #268)
- PA-45: the address of the state of the outbox is public until #28, and its count grows with the line (the limit was settled by #209)
- PA-3: A commit that reaches the server while the client sees a timeout
- PA-4: The classifier of passing failures is a little wide
- PA-5: A message changed when two changes of plate race
- PA-1: The numbers of the limits
- PA-2: How the address of the client is read
- PA-6: No test proves that a photo of twice the limit is refused before it is read whole
- PA-7: How strict the test "the worker holds no rule" is
- PA-8: The settings file of the worker is not guarded by the test of versioned settings
- PA-11: The pipeline, as Contributor, can still reach the database through the Resource Manager
- PA-12: The migrator is built and run only by a deploy
- PA-13: Problem details or the envelope for a refusal
- PA-14: 409 for a refusal of a business rule, 201 for a creation
- PA-16: Smaller choices of the shape
- PA-17: A factory of the domain builds the rental
- PA-19: A driver or a motorcycle read without its rentals looks free to the factory
- PA-20: The worker hosts the dispatcher
- PA-21: One dispatcher at a time, and a failing event holds the ones after it
- PA-23: `/health/ready` of the API still asks the broker
- PA-24: The transaction of the dispatcher stays open during the publish
- PA-26: The choices of ADR 0009
- PA-27: A process that dies between saving and storing the answer
- PA-29: The zone of the business is a setting, and a date ending in Z is the day as written
- PA-33: The defect of the birth date is a new risk, RK-30, and not one more case of RK-22
- PA-36: The tool is k6 and the server time is a header of the answer
- PA-37: Every answer tells how long the application took
- PA-38: One iteration of warm-up is outside the percentiles, and the sample is 30 iterations
- PA-39: Each run leaves rows in the published database
- PA-42: The creation of a rental takes the lock of the motorcycle although BR-05 holds without it
- PA-43: What a wait that ends tells the client, and how many can wait
- PA-44: What still stands between the endpoints and the target
- PA-48: The burst is not a stable measure, and the capacity of the dispatcher was not measured
- PA-50: An issue created inside the loop makes the running milestone larger
- PA-51: Some rules of the document are text written by hand
- PA-56: A failure that is neither of the event nor passing sets good events aside
- PA-64: Criteria proven only in a copy of the stack
- PA-70: A refusal of GitHub for good leaves the pull requests green
- PA-71: Two numbers of the roadmap are still typed by hand
- PA-76: The .NET tools and the base images are not audited
- PA-74: Two moments of the characterization were not seen live
- PA-82: The issue template still asks for the sections of the plan in the issue

## Tasks

| Id | Issue | State | Tests | Open points |
|---|---|---|---|---|
| T1 | #158 name of the licence photo made by the server | done | +20 unit, +1 integration | none |
| T2 | #159 CORS with no origin by default | done | +3 unit, +3 integration | none |
| T3 | #160 retry only what can pass, one id for an event | done | +24 unit, +3 integration | PA-3, PA-4, PA-5 |
| T4 | #161 limits of rate and size | done | +12 unit, +12 integration | PA-1, PA-2, PA-6 |
| T5 | #162 identity of its own for the migration job | done | none (a local script proves the hand-over) | PA-11, PA-12 |
| T6 | #163 results carry the kind of error | done | +7 unit, +18 integration | PA-9, PA-10 |
| T7 | #132 one shape of error | done | +13 unit, +71 integration | PA-13, PA-14, PA-15, PA-16 |
| T8 | #164 rules back in the domain | done | +19 unit, +1 integration | PA-17, PA-18, PA-19 |
| T9 | #24 licence photo in Blob Storage | put off by the owner on 2026-12-26 until the sign-in of Milestone 2 is done; stops before Azure | | |
| T10 | #23 Service Bus | put off by the owner on 2026-12-26 until the sign-in of Milestone 2 is done; stops before Azure | | |
| T11 | #56 transactional outbox | in main; the issue stays open until the notification is seen at the public URL (needs the worker of T10) | +22 unit, +11 integration | PA-20, PA-21, PA-22, PA-23, PA-24, PA-25 |
| T12 | #165 the worker under the architecture tests | done (brought forward: it touches only tests, built next to T6) | +3 unit | PA-7, PA-8 |
| T13 | #166 alerts of the API and of the deploy | put off by the owner on 2026-12-26 until the sign-in of Milestone 2 is done; stops before Azure | | |
| T14 | #57 licence photo required to rent | done (2026-12-30), after T9; the PR is the one that closes #57 | +2 unit, +9 integration | D239, D240, D241 |
| T15 | #73 idempotency key | done | +23 unit, +31 integration | PA-26, PA-27, PA-28 |
| T16 | #138 response time against 100 ms | done; the target is missed (PA-40) | +1 unit, +4 integration, +11 of the report | PA-36, PA-37, PA-38, PA-39, PA-40 |
| T17 | #133 the API described in its OpenAPI document | done | +2 unit, +39 integration | PA-51 |
| T18 | #25 README of phase 1 | planned, last: after T9, T10 and T13 | | |
| T19 | #180 the day of the business does not depend on the clock of the machine | done | +19 unit, +19 integration | PA-29, PA-30 |
| T20 | #181 four generic refusals rewritten | done | +1 unit, +7 integration | PA-31, PA-32 |
| T21 | #185 a birth date with an hour on the 18th birthday (from PA-30) | done | +65 unit, +15 integration | PA-33, PA-34, PA-35 |
| T22 | #188 a change of plate passes when a rental is created at the same moment (from PA-31) | done | +13 integration | PA-32, PA-42, PA-43 |
| T23 | #189 the return answers the date with the hour sent (from PA-34) | done | +7 unit, +19 integration | PA-41 |
| T24 | #192 the creation of a rental answers above 100 ms (from PA-40) | done: 174.3 ms before, 85.7 and 42.4 ms after, at the published API | +5 integration | PA-42, PA-44 |
| T25 | #194 the age of the oldest event waiting in the outbox | done | +6 unit, +10 integration | PA-45, PA-46 |
| T26 | #195 the outbox under a small load, as a baseline | done | +9 Node | PA-47, PA-48 |
| T27 | #201 a planner agent, and the form of a plan checked by script | done | +21 Node | PA-49 |
| T28 | #203 the rules, the model and the new issues of the planner | done | none (two blind runs, marked against a key) | PA-50 |
| T29 | #204 a gate for what enters `main` | done | none (verification) | none |
| T30 | #206 refuse a return dated before the day it is registered (from the security audit) | done | +14 unit, +22 integration | none |
| T31 | #209 limit the health addresses that ask the database and the broker (from the security audit) | done | +5 integration | none |
| T32 | #210 bound what each request can write to the log (from the security audit) | done | +12 unit, +5 integration | none |
| T33 | #207 page the lists of motorcycles, available motorcycles and rentals of a driver (from the security audit) | done | +2 unit, +26 integration | none |
| T34 | #208 accept only the digits 0 to 9 in a company number and in a licence number (from the security audit) | done | +23 unit, +13 integration | none |
| T35 | #211 keep an event in the queue while the database is out for a moment (from the security audit) | done | +14 unit, +9 integration | PA-56 |
| T36 | #212 convert each field of a request body once (from the security audit) | done | +4 unit, +7 integration | PA-52, PA-53 |
| T37 | #221 split `CLAUDE.md` into guides by area | done | none (text only) | none |
| T38 | #228 a read-only property of a request must not make the API answer 500 | done | +9 unit | none |
| T39 | #231 an integration test of the notifications passes or fails depending on the folder of the checkout | done | +1 integration | none |
| T40 | #232 count a CORS preflight against the limit of requests | done | +13 integration | none |
| T41 | #255 read a driver or a motorcycle by its id without its rentals | done | +14 integration | PA-19 updated |
| T42 | #257 charge at least one day on a return made on the start date | done | +21 unit, +6 integration | none |
| T43 | #256 close the gaps of the request limit and of the log | done | +14 unit, +16 integration | PA-18 closed; PA-58, PA-59 |
| T44 | #262 the tests of the real web server listen on a port of their own | done | +2 integration | none |
| T45 | #264 seven statements that Milestone 1 left false, from the review of the milestone | done | none (documents only) | none |
| T46 | #266 a return dated after the expected end is refused, unless that day is today | done | +7 unit, +9 integration | none |
| T47 | #267 the local stack publishes its ports on the loopback address only | done | a check of the Compose file in the smoke test | PA-64, PA-65 |
| T48 | #268 remove expired idempotency keys and sent outbox events | done | +8 unit, +23 integration | PA-66 |
| T49 | #273 record the end of Milestone 1 | done | +1 integration | PA-64 updated |
| T50 | #274 normalize the line endings so that a small edit shows as a small diff | done | none (a setting and a mechanical commit) | none |
| T51 | #276 run the checkers in the pipeline and check the roadmap against GitHub | done | +44 Node | PA-70, PA-71 |
| T52 | #275 a plate is judged by one rule on both paths | done | +11 unit, +14 integration | none (D155 confirmed) |
| T53 | #279 fail the pipeline on a package with a known vulnerability, also a transitive one | done | none (a setting of the pipeline) | PA-76 |
| T54 | #278 remove from the interfaces the members nobody calls | done | none (removal) | none (D164 confirmed) |
| T55 | #277 the characterization of the API brings containers of its own | done | none (a script; its proofs are runs) | PA-74 |
| T56 | #280 answer and log the expected refusals of a use case in one place | done | +39 unit, +2 integration | none (D167 to D169 confirmed) |
| T57 | #281 bring the pages that no longer match the code up to date | done | none (text only; the guide is run by a script) | PA-82; PA-35, PA-41, PA-46 closed; D170 to D172 confirmed |

## T1 - #158

Entered: pull request #168 (merge 6676492). Review: by the orchestrator (whole suite, a deliberate break that failed 8 tests, characterization with the one intended difference); verified at the public URL (`milestone-1/158-photo-name/evidence/04-public-url.txt`).
Learned: the scenario of the characterization uploads a photo, so a change in the upload shows there. After the machine shut down, `bin/` and a git index were corrupt (recorded in the known hurdles).
Changed in the plan: nothing.
Open points: none.

## T2 - #159

Entered: pull request #169 (merge 583238e). Review: by the orchestrator (whole suite, characterization identical); verified at the public URL (`milestone-1/159-cors/evidence/04-public-url.txt`).
Learned: nothing that changes the next tasks.
Changed in the plan: nothing.
Open points: none.

## T3 - #160

Entered: pull request #171 (merge 73e2607). Review: REJECTED once, for a half-written evidence file left when the coding agent was stopped (no code); the orchestrator wrote it at the integration. Four fixes reverted on purpose by the reviewer, each caught. Verified at the public URL (`milestone-1/160-retry/evidence/07-public-url.txt`).
Learned: a commit message that starts with `#` breaks a rebase; a random value in an answer must be masked in the scenario of the characterization (both in the known hurdles).
Changed in the plan: nothing.

### PA-3 - A commit that reaches the server while the client sees a timeout
State: OPEN
Chosen: leave as it was before (the retry is refused by the unique index and the client is told "Plate already exists" although the row was stored), because #56 and #73 own it.
Other options: read the row again after a failed commit (cost: a query, and a rule of its own to test).
Where: `MotorcycleService.CreateAsync`.
If changed: one test and a few lines; T11 and T15 would then find it done.

### PA-4 - The classifier of passing failures is a little wide
State: OPEN
Chosen: keep `OperationInterruptedException` and `IOException` as passing, because the cost is three attempts in about two seconds before the same failure, and #23 changes the transport.
Other options: read the reply code of the broker (cost: code tied to RabbitMQ that #23 touches again).
Where: `Infrastructure/Services/TransientFailures.cs`.
If changed: the table of cases of its unit test.

### PA-5 - A message changed when two changes of plate race
State: OPEN
Chosen: accept "Plate already exists" in place of the generic message, because it follows ADR 0006; it has no test of its own.
Other options: keep the old message (cost: hide the reason again).
Where: `MotorcycleService.UpdatePlateAsync`, the catch of `BusinessRuleException`.
If changed: one line; T7 (#132) reviews every message anyway.

## T4 - #161

Entered: pull request of #161. Review: APPROVED, no return. Verified at the public URL (`milestone-1/161-limits/evidence/06-public-url.txt`).
Learned: the in-memory server of the tests has no limit of size of its own; a limit must be proven on the real server too.
Changed in the plan: a setting more, `RateLimit:WindowSeconds`; `Retry-After` is the whole window.

### PA-1 - The numbers of the limits
State: OPEN
Chosen: 100 requests a minute for each client address, 64 KB for a JSON body, 5 MB for a photo, because the issue asks the owner for the numbers and the instruction was to follow the recommended option; all three are settings.
Other options: lower numbers (a photo of 2 MB refuses pictures taken by a phone); higher numbers (cost of the database disk).
Where: `appsettings.json` (`RateLimit`, `RequestLimits`), `docs/milestone-1/161-limits/plan.md`.
If changed: one setting each; no task depends on the values.

### PA-2 - How the address of the client is read
State: OPEN
Chosen: the rightmost entry of `X-Forwarded-For`, the one the ingress of the platform appends, because it needs no change of infrastructure.
Other options: the forwarded-headers middleware turned on by an environment variable (a change in `infra/api.json`); the address of the connection (every client would share the address of the ingress).
Where: the Api project, the rate limiter.
If changed: the function that reads the address and its tests.

### PA-6 - No test proves that a photo of twice the limit is refused before it is read whole
State: OPEN
Chosen: leave it, because the criterion (413 and nothing stored) is proven and the second check is defence in depth.
Other options: a test on the real server that counts the bytes read (cost: a slower test of a new kind).
Where: `Api/Limits/RequestSizeMiddleware.cs`.
If changed: one test; nothing depends on it.

## T12 - #165

Entered: pull request of #165. Review: APPROVED, no return.
Learned: a second host referenced by a test project overwrites the settings file of the first; a deliberate violation must survive the compiler (both in the known hurdles).
Changed in the plan: three changes in the project file of the unit tests (see `milestone-1/165-worker-architecture/result.md`).

### PA-7 - How strict the test "the worker holds no rule" is
State: OPEN
Chosen: strict (no reference to the domain, only `Program` and `WorkerHost` declared), because a false alarm is cheap to answer and a missed rule is not.
Other options: allow types of the domain used only to register dependencies (cost: a longer rule that proves less).
Where: `tests/MotorcycleRental.UnitTests/Architecture/ArchitectureTests.cs`.
If changed: one test.

### PA-8 - The settings file of the worker is not guarded by the test of versioned settings
State: OPEN
Chosen: leave, it holds only logging and the issue forbids changing the worker.
Other options: extend `VersionedSettingsTests` to the worker (cost: a small issue).
Where: `MotorcycleRental/src/MotorcycleRental.Worker/appsettings.json`.
If changed: one test.

## T6 - #163

Entered: pull request of #163. Review: REJECTED once (four places that answer 404 with no test; a foreign key refusal changed from 400 to 500 unrecorded), APPROVED at the second reading.
Learned: the golden master does not protect a path its scenario does not take; each place classified by hand needs its own test (in the known hurdles and in the patterns).
Changed in the plan: the foreign key between a motorcycle and its rentals is translated into the answer of the sequential check (ADR 0006).

### PA-9 - Values only the database refuses answer 500
State: RESOLVED in T7 (#132), without a decision of the owner: validators refuse them with the name of the field
Chosen: leave 500 (a NUL character, a date that overflows a column) until #132 adds the validations, because a new validation is a new rule, out of the scope of #163.
Other options: validate now (cost: rules and messages that #132 decides).
Where: `milestone-1/163-error-kind/evidence/03-values-the-database-refuses.txt`, RK-28.
If changed: validators and their tests; T7 (#132) is where it belongs.

### PA-10 - The request log writes status 200 for an answer 500
State: RESOLVED in T7 (#132), without a decision of the owner: the order of the middlewares was changed, with a test
Chosen: leave, it existed before and is out of scope.
Other options: swap the two middlewares in `Program.cs` (cost: a few lines and a test; moves the line references of the docs).
Where: `Program.cs`, the order of `ErrorHandlingMiddleware` and `RequestLoggingMiddleware`.
If changed: one small issue or a task inside #132.

## T5 - #162

Entered: pull request of #162. Review: APPROVED before anything ran in Azure, no return. The owner approved the creation of the identity and the change of administrator on 2026-12-24 (no cost). The four steps of the runbook ran in Azure, each read before the next.
Learned: a research task before the design of a change in a managed service; the tables belong to whoever created them, and the service refuses to remove an administrator that owns something.
Changed in the plan: the hand-over of the ownership to a group role, which the issue had not foreseen.

### PA-11 - The pipeline, as Contributor, can still reach the database through the Resource Manager
State: OPEN
Chosen: accept for now and note it in RK-29, because the finding of the review (what runs inside the job holds the group) is closed, and a narrower role for the pipeline is a change of its own.
Other options: a custom role for the pipeline in place of Contributor (cost: an issue; every new kind of resource needs the role reviewed).
Where: `infra/github-identity.sh`, `docs/risk-analysis.md` RK-29.
If changed: a new issue; T9, T10 and T13 create resources and would need the role to allow them.

### PA-12 - The migrator is built and run only by a deploy
State: OPEN
Chosen: leave; the local script `milestone-1/162-migration-identity/local-transition-test.sh` is run by hand.
Other options: build the target `migrator` and run that script in the pipeline (cost: about a minute more in each run).
Where: `.github/workflows/ci.yml`.
If changed: one step in the workflow.

## T7 - #132

Entered: pull request of #132. Review: APPROVED at the first reading, no return; six breaks of the reviewer, each caught. Built by the coding agent on the larger model, by decision of the orchestrator (a large task).
Learned: the reader of the request of the framework stops at the first field it cannot convert, so answering every mistake together needs a reader of the project; a finished design handed to the agent (decisions, scenarios, the one translator) came back approved at once.
Changed in the plan: PA-9 and PA-10 of T6 were done here.

### PA-13 - Problem details or the envelope for a refusal
State: OPEN
Chosen: problem details (RFC 9457) for everything that is not a success, the envelope kept for a success, because the envelope had no place for the name of a field and would have to change anyway, and no screen reads the answers yet.
Other options: the envelope with fields added (cost: a shape of the project that every client and the OpenAPI document must learn; smaller change).
Where: `MotorcycleRental.Api/Errors/ErrorAnswer.cs`, ADR 0007.
If changed: that class and the helper of the tests `Support/Refusals.cs`; T17 (#133) describes the shape and Milestone 2 reads it.

### PA-14 - 409 for a refusal of a business rule, 201 for a creation
State: OPEN
Chosen: 409 and 201, because a refusal of a rule is not a mistake of the request and a client can then tell the two apart by the code.
Other options: 422 for a refusal; 400 for everything as before (cost: the client reads the body to tell them apart).
Where: `ErrorAnswer.cs`, `BaseController.HandleCreation`, ADR 0007.
If changed: two lines and the tests that read the code through the helper.

### PA-15 - Four generic sentences kept
State: CHANGE, decided by the owner on 2026-12-26: issue #181 (T20)
Chosen: keep "An error occurred while creating the driver" (repeated identifier), "...updating the CNH image", "...updating the plate" and "...deleting the motorcycle", now with 409, because the task was to keep the sentences of the refusals.
Other options: write what the customer can do in each (cost: four sentences and their tests). Recommended by the coding agent; it serves the title of the issue.
Where: the services of drivers and motorcycles.
If changed: a small task; nothing depends on it.

### PA-16 - Smaller choices of the shape
State: OPEN
Chosen: a return before the start is 409 in `detail` (not 400 on `returnDate`); an id of a route that is not an id is 400 with `errors.id` (not 404); `title` is the name of the status and there is no `type`; `/health` and `/health/ready` answer plain text; amounts are `R$ 18.00` with a point; a number sent as text (`"year": "2024"`) is accepted as before; a birth date of more than 100 years ago, an invalid new plate and a CNPJ of one repeated digit are 400 by field (they were refusals of the domain).
Other options: each has its alternative in the plan of the issue, all small.
Where: `docs/milestone-1/132-error-shape/plan.md`, ADR 0007.
If changed: one rule or one line each, with its test.

## T8 - #164

Entered: pull request of #164. Review: APPROVED at the first reading, no return.
Learned: a refactoring is held by the characterization and, where its scenario does not walk, by a test written green before the change and then seen failing (the order of the refusals).
Changed in the plan: nothing.

### PA-17 - A factory of the domain builds the rental
State: OPEN
Chosen: `Rental.Create` receives the driver and the motorcycle and asks them, because the rule then cannot be skipped by a new caller.
Other options: keep the checks in the service (cost: none now; the rule is held by the order of the lines).
Where: `Domain/Entities/Rental.cs`.
If changed: the service and the tests of the creation; T14 (#57) adds its rule to the same place.

### PA-18 - A refused rental is logged as a warning with the exception
State: CLOSED by #256: an expected refusal is logged by its message, without the exception; the entities still throw
Chosen: leave; the refusals of the rental travel as the exception of the domain that other rules already use, and the answer is the same.
Other options: the entity returns the reason instead of throwing (cost: small, in `Driver`, `Motorcycle` and `RentalService`), or log without the stack.
Where: `RentalService.CreateAsync`.
If changed: a few lines and their tests.

### PA-19 - A driver or a motorcycle read without its rentals looks free to the factory
State: OPEN
Chosen: leave, with no new guard (kept in #255); the only path that rents (`RentalService`, inside `WithPartiesAsync`) reads both with their active rentals and has a test for it, and the unique indexes of ADR 0006 refuse a second active rental. Since #255 the readings by id and by identifier bring no rental; `WithLockedAsync` brings the active one of the motorcycle.
Other options: the factory receives the facts as parameters (cost: the caller may state a wrong fact), or a test that a repository method without the rentals is not used to rent.
Where: `Rental.Create`, `plan.md` of the issue.
If changed: the signature of the factory and its tests.

## T11 - #56

Entered: pull request of #56. Review: APPROVED at the first reading, no return; seven breaks of the reviewer, each caught.
Learned: an outbox moves the publishing to whoever hosts the dispatcher, and that changes how the worker can scale (T10); a design decision handed to the agent (SKIP LOCKED) was replaced by a better one with its reason, which is what the instruction "stop and report" is for.
Changed in the plan: T10 (#23) must wake the worker by the outbox too, or keep one replica on; the criterion of the public URL of this task is checked in T10.

### PA-20 - The worker hosts the dispatcher
State: OPEN
Chosen: the worker, because the API scales to zero and must hold no background work.
Other options: the API hosts it (cost: works with no worker published; stops when the API sleeps, so an event may wait for the next request).
Where: `WorkerHost`, ADR 0008.
If changed: one registration of a hosted service and its tests. T10 depends on it: with the dispatcher in the worker, a scale rule by the length of the queue alone never wakes it.

### PA-21 - One dispatcher at a time, and a failing event holds the ones after it
State: OPEN
Chosen: an advisory lock and no limit of attempts, because the order is kept and nothing is abandoned in silence.
Other options: `FOR UPDATE SKIP LOCKED` (cost: order lost; two workers send faster); a limit of attempts with a place for abandoned events (cost: a second table or state, and somebody to look at it).
Where: `OutboxRepository`, `OutboxDispatcher`.
If changed: the repository and its tests.

### PA-22 - Sent rows are never removed
State: CLOSED by #268: the worker removes an event 7 days after it was sent (`Outbox:RemoveSentAfterDays`, D143).
Chosen: leave; one row for each motorcycle registered.
Other options: remove rows sent more than some days ago (cost: a small job and a setting).
Where: table `OutboxMessages`.
If changed: a small task.

### PA-23 - `/health/ready` of the API still asks the broker
State: OPEN
Chosen: leave as it was, to change no answer in this task.
Other options: the API stops asking the broker, which it no longer uses (cost: a few lines, tests of the start, and the smoke tests that read it).
Where: the health checks of the API.
If changed: a small task; T10 touches the same place for Service Bus.

### PA-24 - The transaction of the dispatcher stays open during the publish
State: OPEN
Chosen: leave and record the cost in ADR 0008 (found by the review, not measured).
Other options: a short connection timeout of the publisher and a smaller batch (cost: two settings and a test); mark each row in its own transaction (cost: the lock must then be of the session).
Where: `OutboxDispatcher`, `RabbitMQPublisher`.
If changed: small; worth doing with T10, when the transport of the published environment is written.

### PA-25 - The day of the business is the day of the machine
State: CHANGE, decided by the owner on 2026-12-26: issue #180 (T19)
Chosen: leave; found while checking T11 and not a defect of it. "Today" is `TimeProvider.GetLocalNow().Date`; a container runs in UTC, so in the published environment a rental created after 21:00 of Brasilia starts, for the customer, two days later and not on the next day.
Other options: a setting with the time zone of the business, used by `Today()` (cost: one setting, the tests of the clock, a note in the requirements); set the time zone of the containers (cost: a line in the image and in the deploy; the rule then depends on the environment).
Where: `Application/Common/ClockExtensions.cs`.
If changed: a small issue of its own, with a test first; the characterization script counts its dates in UTC and would follow.

## Decisions of the owner on 2026-12-26

- The resources of Azure of T9 (#24), T10 (#23) and T13 (#166) are not created now. The work goes on with what needs none (T15, T19, T20, T16, T17), then Milestone 2 from the sign-in (#26 to #30), which treats the largest risk of the published API (no authentication), and comes back to Azure after it. The question of what each resource creates and costs is asked again at that moment, with the choice PA-20 asks of #23.
- #56 went into `main` with its last criterion not met and stays open: accepted as done; the reason (a branch of 80 files not left waiting) is in its result.
- Milestone 1 is therefore not closed before Milestone 2 starts: its review happens when T9, T10, T13, T14 and T18 are done. Changed on 2026-12-29: the owner had the record of the work that does not wait for the sign-in made now (#273, T49); closing the milestone stays his decision.

## T15 - #73

Entered: pull request of #73. Review: APPROVED at the first reading, no return; eight breaks of the reviewer, each caught. The coding agent was resumed once after the session ended.
Learned: the in-memory test server does not behave as the web server when a client disconnects; a test of that kind runs on the real server. A coding agent adds the offset to line references instead of reading the printed lines: the reviewer is asked to read them.
Changed in the plan: nothing.

### PA-26 - The choices of ADR 0009
State: OPEN
Chosen: the key on the rental and the return only; a PostgreSQL table; 24 hours; the scope is the method and the path (no caller until there is a sign-in); answers 4xx are replayed like a success; 422 for another body and 409 while the first runs.
Other options: in the table of the ADR, each with its cost. The ones that weigh most: the registrations too (cost: the attribute on the action, after looking at what the stored answer holds, since the one of a driver has personal data); only successes stored (cost: two answers for one key); the caller in the scope (comes with the sign-in of Milestone 2; the table does not change).
Where: `docs/adr/0009-idempotency-key.md`, `Api/Idempotency`.
If changed: settings or one line each; the screens #36 and #37 will send the key.

### PA-27 - A process that dies between saving and storing the answer
State: OPEN
Chosen: leave; the repeated request is then answered by the business rule ("Driver already has an active rental"), never by a second effect. The same happens when a request runs longer than its claim and another takes it.
Other options: store the answer in the transaction of the operation (cost: the service builds the answer before the commit, or one transaction around the whole request holding a connection).
Where: `IdempotencyMiddleware`, ADR 0009.
If changed: a task of its own, delicate.

### PA-28 - Expired keys are never removed, and two headers are not readable by a browser
State: CLOSED by #268 for the expired keys (the API removes them 24 hours after the expiry, D142); OPEN for the two headers.
Chosen: leave both. Expired rows stay (832 bytes measured for a rental, about 300 MB a year at 1,000 requests with a key a day). `Idempotency-Replayed` and `Retry-After` are not exposed by CORS.
Other options: a small job that removes expired rows (it could be the one of PA-22); one line in the CORS policy when the screens need to read the headers.
Where: table `IdempotencyKeys`; `Api/Cors`.
If changed: small tasks.

## T19 - #180

Entered: pull request of #180. Review: REJECTED once (a rule of the plan with no test, written only in the plan; two changed answers not declared), APPROVED at the second reading; the correction touched tests and documents only.
Learned: a decision written in the plan is not held until a test fails without it; the reviewer finds it by changing the line. A defect of the clock had a second place (the reading of a date of a request) that only running in another zone showed.
Changed in the plan: nothing.

### PA-29 - The zone of the business is a setting, and a date ending in Z is the day as written
State: OPEN
Chosen: `Business:TimeZone` in the settings, not `TZ` in the containers; a date with an offset is read as its day in the zone of the business; a date ending in `Z` is not converted (22:00 of Brasilia sent as `01:00Z` of the next day is the next day).
Other options: `TZ` in the image and in each deploy (cost: the rule depends on the environment); read `Z` as an instant (cost: `2027-01-01T00:00:00Z` becomes the 31st, and answers change in Brasilia too); refuse a date with an hour (cost: breaks a client that sends one).
Where: `Api/Clock`, `Api/Requests/SentDateConverter.cs`, README.
If changed: one condition and its cases; the screens of Milestone 2 will send dates.

### PA-30 - A birth date with an hour and no offset on the 18th birthday is refused by the domain
State: CHANGE, decided by the owner on 2026-12-26: issue #185 (T21)
Chosen: leave; it exists on `main` before T19 and was reproduced by the reviewer. The validator compares the day and accepts; `Driver.SetBirthDate` compares with the hour and refuses.
Other options: an issue of its own: test first, then the entity compares days (cost: small).
Where: `Domain/Entities/Driver.cs`.
If changed: one small issue, proposed to the owner.

## T20 - #181

Entered: pull request of #181. Review: APPROVED at the first reading; one adjustment of text asked by the orchestrator after it ("changed or deleted").
Learned: the comments of the code named causes that a test refuted; a cause is what a test against the real database produces, not what a comment says.
Changed in the plan: #185 created by decision of the owner (T21).

### PA-31 - A change of plate passes when a rental is created at the same moment
State: CHANGE, decided by the owner on 2026-12-26: issue #188 (T22)
Chosen: leave; it exists on `main` before T20 and breaks BR-05. Reproduced by the reviewer: with a rental created between the read and the save, the change of plate answers 200 and the new plate is stored.
Other options: an issue of its own: the test that reproduces it first, then a row version on the motorcycle as ADR 0006 does for the rental (cost: one migration and the conflict translated into the refusal of the sequential check).
Where: `MotorcycleService.UpdatePlateAsync`; the motorcycle has no row version.
If changed: one issue, small to medium, asked of the owner on 2026-12-26.

### PA-32 - A motorcycle deleted by another request answers 409, not 404
State: CONFIRMED by the owner on 2026-12-26, as changed by T22: the request that waited for the lock reads nothing and answers 404, as in sequence
Chosen: keep the status of today with a sentence that is true ("changed or deleted"); the client that reads again receives 404.
Other options: read again after the conflict and answer what the sequential check answers, 404 (cost: a change of logic in `MotorcycleService`, in the spirit of ADR 0006); tell a delete whose answer was lost that it succeeded (cost: a change in the retry).
Where: `MotorcycleService`.
If changed: small, with tests of the race.

## T21 - #185

Entered: pull request of #185. Review: REJECTED once (the pasted output of an evidence file held the path of the local folder; the traceability table of the risk analysis still counted 29 risks), APPROVED at the second reading; the correction touched documents and added test cases only, and the commits were rewritten before the first push.
Learned: evidence pasted from a test run carries the paths of the machine, and the checker of counts does not read the traceability table of the risks; both were found by reading. A test of agreement between two places that keep one rule fails when either is changed alone.
Changed in the plan: nothing. An accepted birth date ending in `Z` is now answered without `Z` by the sign-up, as the later read already answered.

### PA-33 - The defect of the birth date is a new risk, RK-30, and not one more case of RK-22
State: OPEN
Chosen: a new row, "not foreseen" (one rule written in two places that answer differently), Product, 1 x 2, Low; probability 1 because a test now requires one verdict of the two places for the birth date.
Other options: record it as an occurrence of RK-22 (cost: none in code; the register keeps 29 rows and the counts go back); raise the probability, since name, CNPJ and licence are also checked in two places with no test of agreement (cost: a re-rating, and possibly tests of agreement for them).
Where: `docs/risk-analysis.md`, row RK-30 and the note of 2026-12-26.
If changed: the page and its counts; confirmed by the owner at the review of the milestone.

### PA-34 - The return of a rental answers the date with the hour sent, and the later read answers the day
State: CHANGE, decided by the owner on 2026-12-26: issue #189 (T23)
Chosen: leave; it exists on `main` before T21. Reproduced by the reviewer: a return with `2030-06-18T10:00:00` (or ending in `Z`) answers that text, and the read of the rental answers `2030-06-18T00:00:00`. No rule compares the hour; a date with an offset or with no hour has no difference.
Other options: an issue of its own: the test first, then `Rental.ProcessReturn` keeps the day as `RentalPeriod` does (cost: small; one answer changes its text).
Where: `Domain/Entities/Rental.cs`, `ProcessReturn`.
If changed: one small issue, asked of the owner on 2026-12-26.

### PA-35 - The test plan counts 17 high risks and the register has 16
State: CLOSED by #281 on 2026-12-29: the test plan counts 19 high risks, one row each
Chosen: leave; older than T21 and outside its files. To be read against the register (a risk was re-rated at the review of Milestone 0) and corrected in the next pull request that touches the test plan.
Other options: correct now (cost: a change outside the scope of the issue).
Where: `docs/test-plan.md`, traceability, row "High risks".
If changed: one line, after reading which risk left the high band.

## T16 - #138

Entered: pull request of #138 (part: the header, the script, the report and the workflow). Review: REJECTED once (the row of the ADR outside the table of the index; a wrong statement in the ADR about where the 95th percentile falls with 30 samples), APPROVED at the second reading. The orchestrator added the warm-up iteration in the same return, after the reviewer saw a fresh process miss the target in its first iteration.
Learned: a threshold of k6 passes with no samples, so the report is the guard of completeness; a fact about a tool written in a decision record is checked at its source code, not at its summary. A workflow that signs in to Azure cannot be tried before the merge: what it proves is recorded after a run on `main`.
Changed in the plan: issues #188 and #189 created by decision of the owner (T22, T23); they go before T17.

### PA-36 - The tool is k6 and the server time is a header of the answer
State: OPEN
Chosen: k6 with one virtual user, installed by its official action; the time is `Server-Timing: app;dur=`, measured in the request log middleware (ADR 0010).
Other options: a script in Node with no dependency (cost: the percentiles and the thresholds written by hand; close to a tie at this size); the table of logs of the ingress (cost: arrives minutes later and needs queries in Azure); the time seen by the client (cost: includes the network, not what D20 says).
Where: `perf/`, `.github/workflows/response-time.yml`, `docs/adr/0010-response-time-measurement.md`.
If changed: the script and the workflow; the report reads a summary and could be kept.

### PA-37 - Every answer tells how long the application took
State: OPEN
Chosen: the header is always on, for every client.
Other options: turn it on by a setting, off by default in the published API (cost: the measurement would need the setting on, and would then measure another configuration); answer it only to a request that asks (cost: a rule more).
Where: `Api/Middleware/RequestLoggingMiddleware.cs`.
If changed: one condition and its tests.

### PA-38 - One iteration of warm-up is outside the percentiles, and the sample is 30 iterations
State: OPEN
Chosen: the first walk of the path after the first request is reported apart; D20 ("with the instance running") is read as "after it". With 30 samples the 95th percentile lies between the third and the second slowest: one slow request does not move it, two can miss the target.
Other options: no warm-up (cost: the first use of each endpoint after a start decides the result); more iterations (cost: more rows left in the database and a longer run, under the limit of requests per minute).
Where: `perf/response-time.js`, ADR 0010.
If changed: a parameter.

### PA-39 - Each run leaves rows in the published database
State: OPEN
Chosen: leave them, recognisable by the prefix `perf-`: 31 motorcycles, drivers and rentals, and the notifications of the motorcycles, for each run of 30 iterations.
Other options: an endpoint or a job that removes them (cost: a way to delete drivers and rentals that the API does not have today); measure a copy of the environment (cost: a paid resource).
Where: `perf/README.md`.
If changed: an issue of its own.

### PA-40 - The target of 100 ms is missed by the creation of a rental
State: CHANGE, decided by the owner on 2026-12-26: issue #192 (T24)
Chosen: record the measurement and change no code: the issue puts tuning out of its scope. Three runs on `main` on 2026-12-26: the creation of a rental answered 100.5 ms and 114.4 ms at the 95th percentile against 100 ms; after a start from zero, registration (101.8) and sign-up (100.7) too; a run made two minutes later answered 85.3 ms at most. The cold start took 23.8 s.
Other options: an issue to find where the time of the creation of a rental goes and reduce it, with the test of time first (cost: small to medium, unknown until measured inside the request); read the target with a longer warm-up or more samples (cost: a change of D20 by the owner, no code); keep one replica running (cost: put outside by the owner, on purpose).
Where: `docs/milestone-1/138-response-time/result.md`, `evidence/09` to `11`.
If changed: one issue, asked of the owner on 2026-12-26.

## T23 - #189

Entered: pull request of #189. Review: APPROVED at the first reading; the reviewer compared 5,310 inputs between the domain of `main` and of the branch.
Learned: a column that stores a day hid the defect from every later read; only the answer built from the entity in memory showed the hour. The characterization sends dates with no hour and could not see it.
Changed in the plan: issue #192 created by decision of the owner (T24). The criteria of #188 were corrected with the owner before T22 started: "never both succeed" was wrong, because changing the plate and then renting is a valid order; the guard is a lock of the row of the motorcycle.

### PA-41 - The examples of answers in the guide of the API are not what the API answers
State: CLOSED by #281 on 2026-12-29: every request of the guide was run and its answer written
Chosen: leave; outside T23. The examples of the return show `"returnDate": "2024-08-22"`, with no `T00:00:00` and without the envelope `success`/`data`.
Other options: correct the guide by running each example (cost: small; #133 describes the same answers in the OpenAPI document and can carry it).
Where: `MotorcycleRental/docs/Guia_API.md`.
If changed: with #133.

## T22 - #188

Entered: pull request of #188. Review: APPROVED at the first reading; the reviewer reproduced the defect on the service of `main` and tried the interleavings by hand in the database.
Learned: the acceptance criterion written first ("never both succeed") was wrong and was corrected with the owner before the work: a rule about concurrent requests is stated as an order that is forced, not as an outcome of chance. A guard may already exist in the database without being meant: the foreign key of the rental locks the row of the motorcycle, and only `FOR UPDATE` conflicts with it.
Changed in the plan: issues #194 and #195 created by decision of the owner (T25, T26), from the comment of a reader about polling and change data capture; they go before T17. T24 (#192) decides PA-42 with a measurement.

### PA-42 - The creation of a rental takes the lock of the motorcycle although BR-05 holds without it
State: OPEN, changed by T24 on 2026-12-26 under the recommended mode: the lock was removed from the creation of a rental (the first of the other options below) and the limit of 3 seconds of its waits kept; the owner confirms
Chosen in T22: keep the lock in the three operations, as the owner decided before the work; the creation of a rental goes from 3 to 7 round trips to the database (two are savepoints that nothing uses).
Other options: remove the lock from the creation of a rental and keep only the limit of the wait (cost: the rental reads a motorcycle that may have changed, which no rule uses today; 3 round trips again); keep the lock and turn off the automatic savepoints (cost: one setting; 5 round trips).
Where: `RentalService`, `MotorcycleRepository.WithLockedAsync`, ADR 0011.
If changed: in #192, with the measurement before and after.

### PA-43 - What a wait that ends tells the client, and how many can wait
State: OPEN
Chosen: a wait of more than 3 seconds answers 409 with the sentence of the motorcycle, also when the wait was for something else (the index of the driver, a plate being registered); with an `Idempotency-Key` that 409 is stored for 24 hours like any refusal; each waiting request holds a connection, so about a hundred waits on one motorcycle would exhaust the pool and answer 500.
Other options: a sentence of its own for the timeout (cost: small); not storing that answer for the key (cost: a rule more in the middleware); a limit of waits (cost: unknown; no requirement states such a volume).
Where: `MotorcycleRepository`, `UnitOfWork`, ADR 0011.
If changed: small each, with tests.

## T24 - #192

Entered: pull request of #192 (part: the measurement inside the request and two changes). Review: APPROVED at the first reading; the reviewer compared 25 cases of answers between `main` and the branch (identical), counted the trips of `main` himself (7, and 9 with a key) and tried to make the limit of the wait leak through a pool of one connection.
Learned: the time of this endpoint is the number of trips to the database, because the API and the database are in two regions (about 14 ms each trip, published by the provider); outside the database a request costs about 5 ms. A guard added for correctness (#188) more than doubled the trips of the endpoint that already missed its target, and nothing in the pipeline said so: a test now fixes the exact list of trips. A local time says little here; the count of trips is the proxy.
Changed in the plan: nothing. One outcome under a race changed and is declared: a change of plate that arrives after the rental read the motorcycle and before it is stored is done first, and the rental after it.

### PA-44 - What still stands between the endpoints and the target
State: OPEN
Chosen: change no more code in T24. After a start, the first minutes answer slower on a quarter of a CPU (sign-up was above 100 ms in the first run of every version in the local simulation); the change of plate, the delete and the dispatcher of the outbox still spend two trips each on savepoints that nothing uses; the limit of the wait of a rental depends on nobody opening the connection before the read and on no pooler in transaction mode.
Other options: API and database in one region (cost: a change of infrastructure in Azure, about 14 ms less for each trip of every endpoint; asked again when the work returns to Azure); a longer warm-up or more samples in the reading of D20 (cost: none in code, a decision of the owner); turn the automatic savepoints off (cost: one setting, with the tests of concurrency run again).
Where: `docs/milestone-1/192-rental-creation-time/`, ADR 0011.
If changed: small each.

## T25 - #194

Entered: pull request of #194. Review: APPROVED at the first reading.
Learned: a measure of a background process is answered by something that does not stop with it; here the API reads the line. A test "born green" is not proof until a break makes it fail: the reviewer forced the read and saw it fail.
Changed in the plan: nothing.

### PA-45 - The state of the outbox is public, and its count grows with the line
State: CLOSED by #209 for the limit: both health addresses count against the limit of requests (D110). What remains: the address is public until #28, and the count still grows with the line.
Chosen: `/health/outbox` with no authentication and outside the limit of requests, like the other addresses of health; the count walks every waiting row (1.8 ms with 5,000, 232 ms with 500,000, measured by the reviewer); any failure of the read answers 503 "Unhealthy", with the error in the log.
Other options: count up to a ceiling and answer "10000+" (cost: one subquery); put the address behind the sign-in of Milestone 2 (cost: a check from outside needs a credential); answer 500 for what is not the database (cost: tell the failures apart in the endpoint).
Where: `Api/Health/OutboxStateEndpoint.cs`, `Infrastructure/Repositories/OutboxRepository.cs`.
If changed: small; to read again before a beta, and when #23 publishes the worker.

### PA-46 - Three accepted ADRs carry a dated section, and the README of the ADRs says a decision is never edited
State: CLOSED by #281 on 2026-12-29: a dated section at the end is allowed (D170, to be confirmed by the owner), and the index names the region of today
Chosen: a dated section at the end, the accepted text untouched (ADR 0002, 0011, 0008), when the decision is kept and one part of it changes or is explained.
Other options: a new ADR that supersedes the part, each time (cost: more records for small changes); change the sentence of the README to allow a dated section (cost: one line).
Where: `docs/adr/README.md`.
If changed: one line of the README, or two new records.


## T26 - #195

Entered: pull request of #195. Review: APPROVED at the first reading; one finding of fact corrected by the same coder (the variation of the burst).
Learned: two runs made one after the other agree with each other and say little about the variation: a run made after other work on the same machine gave the burst close to twice as slow. A number to compare later is the one that repeats (the steady parts), not the one that looks best.
Changed in the plan: nothing.

### PA-47 - The planning skill of the project was not invoked in most issues with code
State: CHANGE, decided by the owner on 2026-12-27: issue #201 (T27)
Chosen: nothing changed yet; recorded so that it is not forgotten. Found on 2026-12-27, when the owner asked which skills were in use: in the 85 transcripts of the agents of the session there is no call of a skill, and the orchestrator, who plans, did not call `bdd-tdd` either. Counted over the 32 closed issues with code (19 `bdd+tdd`, 13 `tdd`): the body of the issue has the sections the skill writes ("Behaviour (BDD)", "Test plan (TDD)") in 1 of 32 (#194); the `plan.md` has the whole format of the skill in 5 (#5, #6, #7, #8, #58); by the titles of the sections, scenarios are in 18 of the 19 `bdd+tdd` (not in #160), a list of tests in 29 of 32 (no title of its own in #73, #180, #185), and a note of alternatives in 14 of 32. The count is by titles; the text of the four plans in doubt was not read.
Other options: copy the sections of each `plan.md` to the body of its issue (cost: 31 edits of closed issues, no code); state that the `plan.md` is the place and correct the skill and the rule "Scenarios are written as text in the issue" (cost: two sentences); a check in the pull request that refuses a plan without the sections its approach asks for (cost: one small issue); a line in the step of planning of the orchestrator and an item in the reviewer (cost: about ten lines in the settings of the owner, outside this repository).
Where: `.claude/skills/bdd-tdd/SKILL.md`, `CLAUDE.md` ("Rules", "Working in a loop"), `docs/issues/*/plan.md`.
If changed: no code; the issues #73, #160, #180 and #185 are the ones to read first.

### PA-48 - The burst is not a stable measure, and the capacity of the dispatcher was not measured
State: OPEN
Chosen: the baseline is the steady parts (2 and 20 a second), which repeated within tens of milliseconds in four runs; the burst stays in the table with the warning. The load is small, as the owner asked, and never fills a round of the dispatcher.
Other options: repeat the burst several times and report the spread (cost: minutes more in each run); a larger burst or a rate that fills the round, to find how many events a second the dispatcher sends (cost: a longer run; the number the comparison with change data capture may need).
Where: `docs/outbox-baseline.md`, `perf/outbox-baseline.sh`.
If changed: small; before the comparison with change data capture.

## T27 - #201

Entered: pull request #202. Review: the guard at the end was changed after it (it held a planner for the plan of another agent).
Learned: an agent of the project is loaded when a session starts, and its hooks run only in a folder whose trust dialog was accepted, so the runs of the planner were made in a session opened in the worktree. The run on a closed issue proved the mechanism and nothing about the quality of a plan: the answer was in the code and in `CLAUDE.md`.
Changed in the plan: nothing in the order of work.

### PA-49 - Nothing measures whether the plans of the planner are good
State: CONFIRMED, answered by #203 (T28) on 2026-12-27: blind runs on closed issues, marked against a key. On #188, of 12: 9.5 and 8.5 for Opus alone, about the same with a researcher before or after it, 10 to 10.5 for Fable at three to five times the cost; 10 to 11 with the final text. On #185, 9.5 to 10 of 10. The owner chose Opus.
Chosen: the checker reads the form only, as the issue asked. A replay of closed issues at the commit before each one, against a key taken from the pull request that solved it, is being tried outside #201.
Other options: count in each `result.md` what the implementation needed and the plan did not have (cost: two lines an issue, one number an issue); a judge that compares two plans (cost: one run a pair; it tends to prefer the longer plan).
Where: `.claude/agents/planejador.md`, `docs/milestone-1/201-planner-agent/result.md`.
If changed: the text of the agent, or a step of research before it; an issue of its own.

## T28 - #203

Entered: pull request of #203. Review: in the pull request.
Learned: the rules came from what blind plans missed, and the final text was run again on two closed issues. A plan is still weak where a failure has two readers: it says what the one who waits is answered, and forgets the one who died.
Changed in the plan: #204 was written by the planner and created without a stop, by the new rule.

### PA-50 - An issue created inside the loop makes the running milestone larger
State: OPEN
Chosen: the planner proposes the milestone and the report names it; no rule in `CLAUDE.md`. It happened at once: #204 entered Milestone 1 while it was closing (+4h), because the owner asked for it before Milestone 2.
Other options: a new issue goes to the next milestone unless it blocks this one (cost: one sentence).
Where: `CLAUDE.md` ("Standing authorization").
If changed: one sentence.

## T17 - #133

Entered: pull request #213 (merge 4c42488). Review: rejected once (a sentence said that numbers were filled in from the code, and they were not), then approved. Verified at the public URL (`milestone-1/133-openapi-document/evidence/17-public-url.txt`).
Learned: the test that looks for a rule in the document knows only the rules listed in it; a session of the client agent found statements the API does not keep, which the tests did not. One of its findings became #206.
Changed in the plan: the seven issues of the security audit enter before #25.

### PA-51 - Some rules of the document are text written by hand
State: OPEN
Chosen: the ages, the lengths of texts, the digits of the company number and of the licence and the year 1900 are text in the comments, and no test of the document compares them with the validator; `CLAUDE.md` says to change them together.
Other options: fill them in from the code as the prices are (cost: small, a constant for each in the domain).
Where: `MotorcycleRental/src/MotorcycleRental.Api/OpenApi/DocumentFacts.cs`, `CLAUDE.md` ("Patterns").
If changed: the comments that state them; nothing depends on it.

## T34 - #208

Entered: pull request #218 (merge c3efc0e). Review: approved with no return. Verified at the public URL (`milestone-1/208-ascii-digits/evidence/08-public-url.txt`).
Learned: EF Core runs the public constructor of a value object when it reads a row, so a stricter rule there also decides which stored rows can be read.
Changed in the plan: #208 went before #207, because the two share no code.

## T30 - #206

Entered: pull request #216 (merge f944fb2). Verified at the public URL (`milestone-1/206-return-date-floor/evidence/07-public-url.txt`), with a rental of an older check that had started the day before.
Learned: the order of two refusals inside the entity is not observable through the API when the service asks the simulation first.
Changed in the plan: the check at the public URL waited for the calendar, and #206 and #207 close together, the last two issues of the audit.

## T31 - #209

Entered: pull request #215 (merge c947c79). Review: rejected once (a sentence said that only `/health` was outside the limit, and the page of Swagger is too), then approved. Verified at the public URL (`milestone-1/209-health-limit/evidence/05-public-url.txt`).
Learned: a sentence with "only" is a claim about everything else, and it is checked against everything else.
Changed in the plan: nothing.

## T32 - #210

Entered: pull request #220 (merge b3b2462). Review: rejected once (no test proved that the start of the API marks the request that passed the limit), then approved. Verified at the public URL (`milestone-1/210-log-bound/evidence/05-public-url.txt`).
Learned: the case the plan had missed, a client that leaves before the limit answers, came from the research of its doubts, not from its tests. This task ran as a chain of agents in one script (research, code, review), with the orchestrator only at its end.
Changed in the plan: nothing. A CORS preflight is answered before the limit; it asks for an issue of its own, created on 2026-12-28 as #232.

## T36 - #212

Entered: pull request #223 (merge 310e646). Review: approved with no return. Verified at the public URL (`milestone-1/212-one-conversion/evidence/07-public-url.txt`). Skills and tools: the coder used `superpowers:test-driven-development` and `simplify`; the reviewer used no skill, and Microsoft Learn.
Learned: the cost of a repeated field was in the values that cannot be read; with readable values it did not pass the rule written before measuring.
Changed in the plan: #212 went before #207 and #211.

### PA-52 - A field name that is not text still costs an exception each time it is sent
State: CONFIRMED by the owner on 2026-12-29: stays as it is (D149)
Chosen: only measured, as the plan said: a body of 65,536 bytes of such names takes about 15 ms more than the control, which exceeds the 10 ms of the rule.
Other options: create the issue written in `milestone-1/212-one-conversion/result.md` ("Proposed issue, not created").
Where: `MotorcycleRental/src/MotorcycleRental.Api/Requests/RequestBodyFormatter.cs` (`NameOf`).
If changed: create the issue with that text; nothing depends on it.

### PA-53 - A property of a request with no setter would answer 500
State: RESOLVED in T38 (#228), without a decision of the owner: the properties with no setter are left out of the known fields, so what is sent for one is ignored, with tests. A property filled by the constructor alone is left out too
Chosen: left as it is: no request of today has such a property. The reviewer reproduced it with a record of a test: the new code answers with a `NullReferenceException` (500) where the old one ignored the field.
Other options: leave out of the known fields those whose `Set` is null, with a test (cost: small).
Where: `MotorcycleRental/src/MotorcycleRental.Api/Requests/RequestBodyFormatter.cs`, the line of `field.Set!`.
If changed: that line and one test; nothing depends on it.

## T29 - #204

Entered: pull request #234 (merge d02bd88) with the gate, and a second one with the proofs under the rules and the roadmap pages. Review: a first one, before #234 was opened, found ways through the gate, which were corrected (`milestone-1/204-merge-security-gate/evidence/01-local.txt`, "Found by the review and corrected"); #234 was then approved. Verified by the sample pull requests and by the attempts against a temporary branch (`milestone-1/204-merge-security-gate/`); nothing of it shows at the public URL, where only the deploy of the merge is followed. Skills and tools: in #234, no skill.
Learned: in `milestone-1/204-merge-security-gate/result.md`, "What was learned about the practice".
Changed in the plan: in the same file.

## T33 - #207

Entered: pull request #226 (merge e2468be). Review: returned once (three line numbers written as "line N" in `diagnosis.md` were not moved, and a test built a service that its class already builds), then merged with that answered. Verified at the public URL (`milestone-1/207-list-pages/evidence/08-public-url.txt`). Skills and tools: the work was done by two coders, one after the other; the second used `simplify`, without its agents.
Learned: the characterization changes only in the form of the three answers, and a test on the texts of the statements is what shows that none reads rows without a limit.
Changed in the plan: one test more, for the newest rentals first.

## T35 - #211

Entered: pull request #225 (merge a9f9cc1). Review: approved with no return. Verified by the pipeline; at the public URL, only that the API still answers after the deploy, because no worker is published until #23. Skills and tools: in the second part of the work, no skill (`simplify` launches agents, so the cleaning was done by hand on the diff).
Learned: a delivery of the broker is read before the first `await`, or it holds the bytes of another message; a limit of one event in the broker is not one at a time when the connection drops.
Changed in the plan: nothing in the order of work.

### PA-56 - A failure that is neither of the event nor passing sets good events aside
State: OPEN, to be looked at again by the owner before #23 (D149)
Chosen: a refused password, a missing table or an error of the program has three attempts and then the dead-letter queue, as before. While such a mistake lasts, good events are set aside, and nothing reads that queue.
Other options: only an event that cannot be read is set aside, and everything else waits (cost: one line in the decision and its tests; one event that meets an error of the program then stops all the others until somebody acts).
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs`, `docs/milestone-1/211-queue-wait/plan.md` ("Decisions for the owner").
If changed: before #23, where the worker signs in to the database with a token, and a token that cannot be obtained may not count as a failure that can pass.

## T38 - #228

Entered: pull request #229 (merge bd871db). Review: #229 approved with no return; the pull request of the records was returned once, for a sentence of the evidence that said the address had changed since the earlier checks, which had not been compared with the logs of the deploys. Verified at the public URL (`milestone-1/228-read-only-property/evidence/05-public-url.txt`). Skills and tools: the coder used `bdd-tdd`, `superpowers:test-driven-development` and Microsoft Learn; the reviewer used no skill.
Learned: a setter that is null says more than "read-only": a property filled only by the constructor, or with a `private set`, is ignored by the same line. The public address of today is read in the log of the last deploy, not in an old evidence.
Changed in the plan: nothing.

## T39 - #231

Entered: pull request #241. There is no second pull request, so the merge commit and the verdict of the review are read in #241 itself. No check at the public URL, because no request to it can show the change. Skills and tools: the coder used `superpowers:systematic-debugging`, `superpowers:test-driven-development` and `dotnet-test:test-authoring`; the cleaning was done by hand on the diff (`simplify` launches agents).
Learned: emptying the tables does not empty the queue; an event that the broker confirmed may still be on the way, and the order of the tests that shows it was different in another folder of the checkout.
Changed in the plan: nothing in the order of work; the risk register gained RK-37.

## T40 - #232

Entered: pull request #242 (merge ac817bd), approved by the reviewer at 59ad5fd with nothing sent back, and a second one with the proof at the public URL, the characterization and the roadmap pages. In the merged tree 498 unit and 453 integration tests pass; the CI of `main` (run 52331905723) and the deploy (run 52332429585) succeeded. Skills and tools: the coder used `bdd-tdd`, `superpowers:test-driven-development` and `simplify` (by hand, without its agents) and read the source of ASP.NET Core 10 with `gh api`; the reviewer used no skill, and Bash, `gh` and Microsoft Learn.
Learned: the CORS middleware answers a preflight and calls nothing after it, so whatever counts requests has to run before it; `/health` matches an `OPTIONS` too; and a deliberate break proves a criterion only when the red is at its assertion, not in the setup.
Changed in the plan: nothing.

## T41 - #255

Done: the readings of a driver and of a motorcycle by id or identifier bring no rental; the change of plate reads the active rental and the removal asks whether one exists (`WithLockedForRemovalAsync`), both after the lock; `Motorcycle.CanBeDeleted` removed. Proofs in `docs/milestone-1/255-read-without-rentals/`.
Learned: a refusal that the foreign key also gives does not show which guard refused; the test asserts that no `DELETE` was sent.
Changed in the plan: the two overrides of `GetByIdAsync` were removed instead of losing their `Include` (the base class reads the record alone), and the characterization was run, from a copy that names containers of its own.

## T42 - #257

Done: the one calculation of the simulation and of the return counts at least one day used, so a return on the start date is charged the daily rate and the penalty, when the plan has one, on the days left; an early return with no penalty is told as early (D133, D134, RK-39). Proofs in `docs/milestone-1/257-first-day-charge/`.
Learned: the sentence of the simulation was chosen by the amounts alone, so an early return with no penalty was told as on the expected date on every early day, not only on the first.
Changed in the plan: one test more than planned, `A_first_day_return_on_the_7_day_plan_is_told_with_its_penalty` (`docs/milestone-1/257-first-day-charge/result.md`).

## T43 - #256

Done: `/health` is answered without looking at the body; the document and its page pass the log and the limit; seven expected refusals are logged by their message. Proofs in `docs/milestone-1/256-limit-and-log-gaps/`.
Learned: the middleware of the HTTPS redirection warns once in each test host, which a test that asks for an empty log has to leave out.

### PA-58 - A refusal by a unique index is written as an expected refusal, without the stack
State: CONFIRMED by the owner on 2026-12-28
Chosen: by the type of the exception; the refusal of the index and the one of the check are written alike, so a pair of requests cannot buy a stack.
Other options: carry the database error inside the exception and log the stack when it is there (cost: `BusinessRuleException`, `UnitOfWork` and the seven `catch` blocks; many requests for one motorcycle write one stack each).
Where: `catch` blocks of `BusinessRuleException` in the three services.
If changed: those places and their tests.

### PA-59 - A body that cannot be read at an endpoint inside the limit still writes a stack
State: CONFIRMED by the owner on 2026-12-29: stays as it is (D149)
Chosen: leave; the limit of requests bounds how many, and the issue asks to keep the stack of what nobody expected.
Other options: log a bad request of the web server without the stack in `ErrorHandlingMiddleware`.
Where: `Middleware/ErrorHandlingMiddleware.cs`.
If changed: one `catch` and its test.

## T44 - #262

Done: the tests of the real web server take a port from the system (`OnTheWebServer()`), a test refuses a fixed port, and the test of the client that leaves waits for the server to end the request. No file of the product changed. Proofs in `docs/milestone-1/262-test-ports/`.
Learned: `UseKestrel(int)` has no effect on a host of `WithWebHostBuilder` (Mvc.Testing 10.0.16).

## T45 - #264

The review of Milestone 1 as a whole ran at `8a04891` and gave rise to this task: seven statements of the README, the process model and the risk register that the code no longer keeps. Only pages changed. Proofs in `docs/milestone-1/264-false-statements/`.

## T46 - #266

Done: the last day a return accepts is the later of today and the expected end (D136 to D138). Proofs in `docs/milestone-1/266-return-date-ceiling/`. The check at the public URL passed on 2026-12-29 (`evidence/07-public-url.txt` of its folder).
Changed in the general plan: nothing.

## T48 - #268

Done: expired idempotency keys are removed by the API, after the answer of a request that took a key, and sent events by the worker, in a service apart from the dispatcher (D142, D143). Proofs in `docs/milestone-1/268-expired-rows/`.
Changed in the general plan: nothing.

### PA-66 - With no request that takes a new key, the last expired keys stay
State: CONFIRMED by the owner on 2026-12-29: stays as it is (D149)
Chosen: leave. The table does not grow meanwhile, but those answers are kept longer than 48 hours.
Other options: the worker removes them too, when #23 publishes it (cost: one more call in its service).
Where: `IdempotencyMiddleware`, ADR 0009.
If changed: the service of the removal and its tests.

## Reviewer observations for the end of the milestone

A selection of the non-blocking observations of the reviewers of the tasks already done, one line each, as written when the task was reviewed. Left out: what belongs only to the pull request reviewed (its text, evidence files, checks still pending, clean-up of the machine), what was later seen to be resolved, style, and anything about security, identity or a path of a machine. Except where a line was seen resolved, they were not checked again against the current code. T1 (#158) and T2 (#159) were reviewed by the orchestrator and have no reviewer report.

| Task | File | Observation |
|---|---|---|
| T4 #161 | `tests/MotorcycleRental.IntegrationTests` (limits) | Removing only the photo limit of the middleware keeps the tests green, because the controller still answers 413 (PA-6). |
| T6 #163 | `Controllers/DriversController.cs` | The 400 "File is required" answered an anonymous object and not an `ApiResponse`; it was outside the scope. |
| T7 #132 | `Requests` of the API | A number sent as text is accepted (`"year": "2024"`), while `plan: "7"` is refused. |
| T7 #132 | `Errors/ErrorAnswer.cs` | `WriteAsync` does not check `Response.HasStarted`. |
| T7 #132 | `tests/MotorcycleRental.IntegrationTests/EveryEndpointTests.cs` | The pattern that looks for internal messages misses one without its key words. |
| T8 #164 | `Application/ExternalServices` | No test stops a storage adapter from deciding formats again; the rule is kept by the interface only. |
| T11 #56 | `docs/milestone-1/056-outbox` | Sent rows of the outbox are never removed (resolved by #268), and `/health/ready` of the API still asks the broker (PA-22, PA-23). |
| T12 #165 | `appsettings.json` of the worker | The test of versioned settings does not guard it (PA-8). |
| T15 #73 | `Api/Idempotency/IdempotencyMiddleware.cs` | Expired keys are never removed (resolved by #268), and `Retry-After` is fixed at 1 s while a claim may last 60 s. |
| T15 #73 | CORS settings of the API | `Idempotency-Replayed` and `Retry-After` are not exposed to the browser; it matters when the screens send the key. |
| T19 #180 | `docs/adr` | The setting `Business:TimeZone` and the `BusinessClock` have no record of decision, only the plan. |
| T19 #180 | `tests` (`HostAt`) | The helper depends on `TimeProvider` being registered as an instance, and would fail unreadably otherwise. |
| T20 #181 | `Application/Services` | The sentence "changed by another request" is also answered when the record was deleted, including by the request of the client itself. |
| T21 #185 | `tests` (birth date) | No test of the 18th birthday of who was born on 29 February near the limit, and some cases repeat another one. |
| T21 #185, T23 #189 | `docs/risk-analysis.md` | RK-30 may be one more case of RK-22, and it happened twice with its probability kept; its title describes only the first case. |
| T16 #138 | `.github/workflows/response-time.yml` | The version of k6 is an input of the action, which Dependabot does not update. |
| T16 #138 | `perf` (k6 script) | In the worst case the `setup()` passes the `setupTimeout` of 5 minutes, and the run fails with an incomplete report. |
| T22 #188 | `Application/Services` | The 409 of a wait that ended names the motorcycle even when what was held is something else. |
| T24 #192, T25 #194 | `docs/adr/README.md` | It says an accepted decision is never edited, and three ADRs carry a dated section (PA-46). |
| T24 #192 | `Repositories/RentalRepository.cs` | The limit of the wait depends on nothing opening the connection before `WithPartiesAsync`; this is not written. |
| T25 #194 | `Api/Health/OutboxStateEndpoint.cs` | Any failure of the reading, a programming error included, answers 503. |
| T26 #195 | `docs/outbox-baseline.md` | The burst varies much more than the two recorded runs show, and `build()` of the script has no unit test. |
| T17 #133 | `Api/OpenApi/IdempotencyDocumentation.cs` | `Responses?["409"]` would break the whole document for an idempotent action that declares no 409. |
| T17 #133 | `Api/OpenApi/RequestFields.cs` | A validator rule over a nested field would throw when the document is built. |
| T17 #133 | `tests` (`IdempotencyDocumentationTests`) | No test keeps the own reason of the 409 of the rental and of the return next to the text of the key. |
| T27 #201 | `.claude/hooks/planner-guard.mjs` | It accepts the plan of another issue of the same checkout, and its temporary files are never removed. |
| T28 #203 | `.github/ISSUE_TEMPLATE/issue.md` | It still asks for the BDD and TDD sections, against the format of the issue of the planner. |
| T34 #208 | `tests/MotorcycleRental.IntegrationTests/DriverSignUpTests.cs` | No test sends the licence photo of a driver stored with other digits; it was assumed to work, and not run. |
| T30 #206 | `README.md`, `docs` (D113) | They say the simulation takes any date from the start, but `9999-12-31` answers 400. |
| T32 #210 | `docs/milestone-1/210-log-bound` | A request that never ends leaves no entry in the log, and the warning of the limit does not say the address (D121). |
| T37 #221 | `CLAUDE.md` | It was 488 bytes below its size limit, and nothing in the pipeline warns when it passes. |
| T33 #207 | `docs/requirements-specification.md` (FR-27) | It cites only the line that reads one rental, not the list of the driver. |
| T35 #211 | `docs/milestone-1/211-queue-wait` | The acknowledgement after a new connection is proven by its effect only; the source of the broker client was not read. |
| T38 #228 | `Api/Requests/RequestBodyFormatter.cs` | A property filled by the constructor alone, or with a `private set`, is ignored without a notice. |
| T29 #204 | `.github/rulesets/main.json` | GitHub answers fields the file does not have, so the comparison "equal to the file" needs an adjustment. |
| T41 #255 | `tests/.../ReadWithoutRentalsTests.cs` | One more provider of EF for each observer: beyond 20 in the process, unrelated tests fail. |
| T43 #256 | `tests/.../RequestLogTests.cs` | Scenarios 6 (one entry for a 413) and 10 (page 200 and its files 429) have no complete test of their own. |
| T44 #262 | `tests/.../FixedPortTests.cs` | A fixed port inside `Support/RealWebServer.cs` itself passes this test; `RealWebServerTests` is the one that catches it. The limit is written in the `result.md`. |
| T44 #262 | `docs/roadmap.html` | The tooltip of #253 and #254 says only "Milestone 1", not that they were left for later; the table and the text say it. |
| T44 #262 | `docs/roadmap.html` | #228 has a size in the file and no size label on GitHub. Older than this task. |
| T44 #262 | `docs/risk-analysis.md` | The traceability says "38 of 38" risks in one row and "37 of 37" in the next. Resolved by #264. |
| T45 #264 | `docs/risk-analysis.md` | RK-02 and RK-04 said in section 4 that they were true of the code, and the row of RK-04 "Open until #15". Resolved by #273. |
| T46 #266 | `Domain/Entities/Rental.cs` | The refusal of a date before today ended in "or a later one", false for a late rental. Resolved by #273 (D147). |
| T46 #266 | `tests/MotorcycleRental.IntegrationTests` | A refused return repeated with its `Idempotency-Key` (scenario 7 of the plan) has no test of its own; the refusal replayed is tested with the creation of a rental. |
| T47 #267 | `docs/risk-analysis.md` | RK-41 pointed to NFR-03, which is about secrets. #273 says in the row that no requirement is about it. |
| T47 #267 | `MotorcycleRental/check-ports.sh` | With no `.env`, the useful message is followed by an error stack of Node; the exit code is right. |
| T48 #268 | `tests/MotorcycleRental.UnitTests/Infrastructure/SentEventsRemovalServiceTests.cs` | `While_every_removal_fails_the_events_are_sent` stays green without the `catch` of the service; another test proves the rule (seen by the reviewer). |
| T48 #268 | `Infrastructure/Messaging/SentEventsRemovalService.cs` | A worker stopped in the middle of a removal logs the cancellation as a failure (read in the code, not reproduced). |
| T48 #268 | `docs/milestone-1/268-expired-rows/evidence` | The reviewer checked the characterization, the transition of the migrations, the measure and the `EXPLAIN` by the evidence only. |
| T49 #273 | `docs/milestone-1/roadmap-andamento.md` | Proposal 4 of the final review, the repeated pieces, still has no issue. |
| T48 #268 | `docs/milestone-1/roadmap-andamento.md` | The count of tests of #268 (+8 unit, +23 integration) was not checked by the reviewer. |
| T50 #274 | `.git-blame-ignore-revs` | 305 blank lines are still attributed to 1ea36b8 by `git blame`, a limit of git. |
| T50 #274 | `docs/milestones.md` | The review of Milestone 1 still gives #274 as open, in its introduction and in "Still open": it is a dated record. |
| T50 #274 | `docs/milestone-1/274-line-endings/evidence/08-characterization.txt` | It keeps the summary only, not the files compared. |
| T52 #275 | `tests/MotorcycleRental.UnitTests/Support/Fakes.cs` | The fake `ExistsByPlateAsync` compares the plate as it is given. |
| T52 #275 | `Domain/ValueObjects/Plate.cs` | `ToUpper()` depends on the culture of the process (an assumption, not tested). |
| T52 #275 | `README.md`, `docs/process.md` (BR-02) | Both state only the two formats; to complete if D155 is confirmed. |
| T52 #275 | `docs/risk-analysis.md` | The table of the end of the milestone still says "True today" for RK-30: it is a dated record, left as it is. |
| T55 #277 | `ctrl-c.ps1`, `docs/milestone-1/277-characterization-containers/evidence/12-interrupted.txt` | The console event is sometimes lost when sent just after a command starts (4 of 5 tries of the reviewer with the whole script, 6 of 10 with a short copy): `run.sh` goes on to the end and exits 0; nothing was left; a minimal script with a `trap` loses the event too; that the cause is in the bash of Git is a supposition; by the signal to the group, 14 of 14. |
| T55 #277 | `docs/milestone-1/277-characterization-containers/evidence/06-development-stack.txt` | The last snapshot of the stack is earlier than the last run, made after the merge of #275; a later check by the reviewer showed it the same. |
| T55 #277 | `docs/milestone-1/277-characterization-containers/evidence/12-interrupted.txt` | Three cases carry `seconds=x`, with no time measured. |
| T56 #280 | `tests/MotorcycleRental.IntegrationTests` | No integration test shows that the 404 of a record deleted during a rental is still kept under the `Idempotency-Key`. |
| T56 #280 | `tests/MotorcycleRental.UnitTests/Application/EachOperationRefusalTests.cs` | The double throws at the first repository asked, not at the commit. |
| T56 #280 | `docs/milestone-1/280-expected-refusals/evidence` | The output of the suite that step 7 of the plan asked for was not there. Resolved in the same pull request (`04-suite.txt`). |

## Proposals of the final review of Milestone 1

Each was checked against the branch of #273. Where an issue of 2026-12-29 covers one, it is named; the others wait for a decision of the owner.

| # | Proposal |
|---|---|
| 1 | The rule of the plate is in two places that disagree: the registration refuses small letters (`CreateMotorcycleRequestValidator`), and the change of plate accepts them (`Plate.HasValidFormat`). Covered by #275, whose choice (both accept) is to confirm. |
| 2 | Code with no use in the product: `ApiResponse.Failure` (used by a test) and `IMotorcycleRepository.HasRentalsAsync`. Resolved by #278. |
| 3 | Rows never removed: resolved by #268. |
| 4 | Repeated pieces: `AboveZero` (two settings), `new ConnectionFactory` (publisher, consumer, probe), the text `EVENT_ALREADY_HANDLED` (two), the refusal of the removal (service and `ForeignKeyViolations`), `az acr login` (twice in `deploy.yml`). |
| 5 | `docs/tools/check-artifacts.test.mjs` and `perf/outbox-baseline.test.mjs` run in no workflow. Resolved by #276: every pull request runs every test file. |
| 6 | `docs/adr/README.md` says an accepted decision is never edited, and ADRs carry dated sections (PA-46); its table still names East US 2 for ADR 0002. The rule about dated sections is covered by #281, to confirm; #281 does not name the region. Done by #281 (2026-12-29). |
| 7 | Pages of Milestone 0 out of date: the two sentences of the requirements specification (DR-03) and of the test plan were corrected by #273; `MotorcycleRental/docs/Guia_API.md` still describes the API as it was (a notification published at once, the photo in `temp-storage`). The rest is covered by #281. Done by #281 (2026-12-29). |

## T49 - #273

#274 to #282 were created on 2026-12-29. The owner asked for them, and for his decisions of that day other than D145 to D147, to be registered in the roadmap pages and in this one by the first pull request after #273; it was not a decision to postpone them. Session of #273: pull requests #283 and #284, no unit test and one integration test added (548 and 524), refused once by the review, 73 minutes.

Done: the review of Milestone 1, the tests per requirement, the risks rated again, the versions listed, and the sentence of the refusal. Proofs in `docs/milestone-1/273-milestone-1-end/`. The decision to close the milestone and to start Milestone 2 is the owner's and is pending.
Review: refused once (the list of issues, the reason of RK-30, requirements missing from the table of tests), approved at cf769f4. Cause: issues created after the commit of the record, and two checks of the record that were incomplete.
Public URL: the new sentence was answered with 409 on 2026-12-29, after the deploy of 2b2ac5a (`evidence/07-public-url.txt`); a rental already late does not exist there yet, so that case is proved by the tests only.
After: the owner approved Milestone 1 and ordered Milestone 2 to start on 2026-12-29.
Changed in the general plan: nothing.

## T47 - #267

Entered: pull request of the branch `issue/267-loopback-ports`. Review: merged by pull request #270 on 2026-12-29 with the required checks green; no verdict of a review is recorded here.
Learned: on Windows, `localhost` is tried as `::1` first, and a port published on `127.0.0.1` alone costs about 2 s for each new connection of a client that does not try both at once. The issue counts six published ports; the file has five.
Changed in the plan: nothing.

### PA-64 - Criteria proven only in a copy of the stack
State: OPEN
Chosen: tried again on 2026-12-29 (#273), with the database and the broker of the development stack created again with the file of #267 and not stopped. Met: 5432, 5672, 15672, 5050 (pgAdmin added for the check) and 8080 (API added, migrations at start off) accept at `localhost` and refuse at every network address of the machine.
Missing, with the reason: `smoke-test.sh` locally (it uses the names and ports of the stack, which would have to be stopped); the whole `up` with the worker (it would send the event waiting in the development database, a change of data); the steps of the README with the API outside the containers (they need the passwords of `.env`, which is not read).
When: on a machine with no development stack, or when the owner lets the stack be stopped and its data changed.
Where: `docs/milestone-1/273-milestone-1-end/evidence/04-pa64-real-stack.txt`.

### PA-65 - The characterization of #4 connects by the name `localhost`
State: CLOSED by #277: the script connects to `127.0.0.1`, on the port of a container of the run
Chosen: leave `docs/issues/004-dotnet10/run.sh`, which is outside this task; it connects (run from a copy, `evidence/07-characterization.txt`). On Windows each new connection to the database and the broker would wait about 2 s. `perf/outbox-baseline.sh` had the same name and now gives `127.0.0.1`, so a new baseline stays comparable with the recorded one.
Other options: a second line for each port, on `::1`.
Where: `docs/issues/004-dotnet10/run.sh`.
If changed: two lines and one run of the script.

## Decisions of the owner on 2026-12-29

- D109, D137, D139, D142 and D143 confirmed. PA-66, PA-52 and PA-59 stay as they are; PA-56 is looked at again before #23; PA-65 goes away with #277 (D149).
- #29: the resource of another driver answers 404. #39: a change of plate also invalidates the cache (D150).
- No second pull request to record the check at the public URL: it is a comment on the issue (D151, `CLAUDE.md`).

## Issues of 2026-12-29

Order: #274, alone; then #275, #276 and #277; then #278 and #279; then #280; then #281. All in Milestone 1. #282 is the first of Milestone 2, before #26.

| Issue | What | State |
|---|---|---|
| #274 | Line endings normalized, so that a small edit shows as a small diff | done |
| #275 | A plate in lower case is refused at registration and accepted at the change of plate | done |
| #276 | The checkers run in the pipeline, and the roadmap is checked against GitHub | done |
| #277 | Containers of its own for the characterization | done |
| #278 | Members of interfaces that nobody calls removed | done |
| #279 | The pipeline fails on a package with a known vulnerability, also a transitive one | done |
| #280 | Expected refusals of a use case answered and logged in one place | done |
| #281 | Pages that no longer match the code brought up to date | done |
| #282 | The threat model of the system in the repository (Milestone 2) | done |

## T50 - #274

Done: `.gitattributes` states LF for text, the evidence folders are not converted, 14 files were normalized in a commit of their own, listed in `.git-blame-ignore-revs`. Proofs in `docs/milestone-1/274-line-endings/`.
Entered: pull request #285 (merge f3b42a7).
Session of #274: no test added (548 and 524), refused once by the review. Its observation, a false sentence about published costs in `milestone-1/274-line-endings/result.md`, was corrected by the pull request of #275.
Review: refused once at a2be18f, for the records only; the part of the line endings was approved.
Changed in the general plan: nothing.

## T51 - #276

Done: the job "Build and test" runs every test file, the checker of the artifacts, the one of the code references over every page that may hold them and the new `docs/tools/check-roadmap.mjs`; `roadmap.yml` compares the whole roadmap with GitHub each Monday and by hand. Proofs in `docs/milestone-1/276-checkers-in-pipeline/`.
Entered: pull request #286. Review: approved, with nothing sent back. Its session added no .NET test (548 unit and 524 integration) and took the Node tests from 50 to 94.
Seen by the review and only recorded:

- `check-roadmap.mjs` ignores an option written wrong and exits 0.
- No test proves that the token reaches the reading of GitHub.
- Taking `...base.closed` out of `touchedBy` fails no test.
- A milestone not named "Milestone N" would be printed as "Milestone NaN".
- A pull request that does not exist gives "not compared" and exit 0 (PA-70).
- A pull request from a fork and the schedule of `roadmap.yml` were not proved.

Changed in the general plan: nothing.

### PA-70 - A refusal of GitHub for good leaves the pull requests green
State: OPEN
Chosen: when the roadmap cannot be read from GitHub, a pull request passes with the warning "not compared", as the issue asks. A permission removed would repeat that warning in every pull request; the weekly run is what goes red, and it does not read the body of a pull request.
Other options: fail the pull request on 401 and 403, which would also stop it on the limit of requests.
Where: `docs/tools/check-roadmap.mjs`, `.github/workflows/roadmap.yml`.
If changed: one condition and its test.

### PA-71 - Two numbers of the roadmap are still typed by hand
State: OPEN
Chosen: not checked, because the issue does not ask for them: the row of issues of each phase in `roadmap.md` and the number of issues in the `aria-label` of `roadmap.html`.
Other options: a rule of the first part of the checker for each.
Where: `docs/roadmap.md`, `docs/roadmap.html`.
If changed: two rules and their tests.

## T52 - #275

Done: the registration asks the rule of the plate of the domain, the check of a repeated plate trims as the domain keeps the plate, and both requests describe it in the same way. Proofs in `docs/milestone-1/275-plate-case/`. The check at the public URL comes after the merge, as a comment on the issue.
Learned: the two paths differed since the first commit with code (db8dadf); a plate with spaces reached the unique index, or the refusal of a rented motorcycle, before the check of a repeated plate saw it. The index did not cover two cases: the rented motorcycle, and a change to the own plate written with spaces, which was answered 200.
Entered: pull request #289 (merge 6cbf92a). Session of #275: +11 unit and +14 integration (559 and 538), never sent back.
Changed in the general plan: nothing.

## T53 - #279

Done: the restore of "Build and test" fails on a package with a known vulnerability, direct or brought by another, and when the advisories cannot be read; the way out is in the cloud guide. Proofs in `docs/milestone-1/279-vulnerable-restore/`.
Learned: SDK 10 already audited transitive packages; what was missing was only that the warning failed something.
Entered: pull request #295 (merge 366e47f). Session of #279: +0 tests (559 and 538), never sent back. The observations left on it were corrected by the pull request of #278.
Changed in the general plan: nothing.

### PA-76 - The .NET tools and the base images are not audited
State: OPEN
Chosen: nothing. The audit covers the packages of the solution; `dotnet-reportgenerator-globaltool` (`dotnet-tools.json`) and `dotnet-ef` (stage `migrations` of the Dockerfile) are restored as tools, which the audit of a project does not see. The base images are out of the scope of the issue.
Other options: a step that asks the advisories for the tools.
Where: `dotnet-tools.json`, `MotorcycleRental/Dockerfile`.
If changed: one step in the pipeline.
Issue: #302, created on 2026-12-29 (#282).

## T54 - #278

Done: the members of the interfaces that nothing called, the factory of a result of kind failure and the four registrations of repositories are gone. Proofs in `docs/milestone-1/278-unused-members/`.
Learned: none had gained a caller since the issue was written. The API and the worker start as Development, which checks every registration, so a removed registration that something asked for would have stopped the start.
Entered: pull request #297 (merge 5d595ff). Session of #278: +0 tests (559 and 538), never sent back. The observations left on it were corrected by the pull request of #280.
Noted and not changed: nobody creates the value `Failure` of `ErrorKind` any more, so the last branch of `ErrorAnswer.From<T>` has no test (D164, to confirm); `evidence/03-characterization.txt` of #278 keeps only the summary of the comparison.
Changed in the general plan: nothing.

## T55 - #277

Done: `docs/issues/004-dotnet10/run.sh` starts a database and a broker for the run, on free ports of `127.0.0.1` with passwords made up for it, removes them at the end, and records nothing when it fails. The four files are the same as with the script before. Proofs in `docs/milestone-1/277-characterization-containers/`.
Entered: pull request #296. Review: approved the first time, with nothing sent back; after that `main`, with #278, was merged into the branch. Merged as `d648a0f`. No .NET test was added. The recorded `new-*` run of the characterization is earlier than #278; #280 ran the script over `main` with it.
Changed in the general plan: nothing.

### PA-74 - Two moments of the characterization were not seen live
State: OPEN
Chosen: not to stop the development stack, which holds data: that the script runs with it stopped is proved by a stand-in of `docker` that answers "No such container" to its containers and by the connections of the run. A Ctrl+C was given by a console event to a hidden console and by a signal, not by the key in a terminal window.
Other options: stop the stack once and run the script; press Ctrl+C in a terminal during a run.
Seen by the review: an exit of 0 from a run given Ctrl+C by `ctrl-c.ps1` can be a lost event; repeat it.
Where: `docs/milestone-1/277-characterization-containers/evidence/05-stack-not-seen.txt` and `12-interrupted.txt`.
If changed: two runs, no change of code.

## T56 - #280

Done: the fourteen `catch` blocks of the three services are one, in `ExpectedRefusal`; each operation lists what it expects. No answer and no log entry changed. Proofs in `docs/milestone-1/280-expected-refusals/`.
Learned: a record deleted during a rental is answered 404 also with its entry removed from the list, because the error middleware translates the exception the same way; only the log entry, and the storing of the answer under the key, tell the difference.
Entered: pull request #298. Review: sent back once, for a false statement in the texts, that what is not in the list is answered 500 (cause: the plan, a statement not checked in `ErrorAnswer`); no change of code. Session of #280: +39 unit and +2 integration (598 and 540). Merged as `eb998b7`. The output of the suite, `04-suite.txt`, is of the commit `7fc5e29`: after it only texts and a comment changed, and the pipeline ran on the last commit.
Changed in the general plan: nothing.

## T57 - #281

Done: the pages outside the folders of the issues say what the code does, or say of which day they are; the guide of the API was rewritten as 51 requests that a script sends and compares, with no difference; the handover to Milestone 2 is at the start of this page. Proofs in `docs/milestone-1/281-pages-match-code/`.
Entered: pull request #299.
Changed in the general plan: nothing.

### PA-82 - The issue template still asks for the sections of the plan in the issue
State: OPEN
Chosen: leave; `.github/` is outside #281.
Other options: change the template to ask only for the approach label and section.
Where: `.github/ISSUE_TEMPLATE/issue.md`, against [readme-claude-setup.md](../readme-claude-setup.md).
If changed: one file.
