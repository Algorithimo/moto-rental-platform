# Progress: Milestone 2, full stack and differentiators

Mode: recommended &nbsp; Baseline: 752 unit and 755 integration tests &nbsp; Issues: [the list of the milestone](README.md)

The owner started the milestone on 2026-12-29, when he approved Milestone 1 ([milestones](../milestones.md)).

This page is where a session of Milestone 2 resumes from. The handover and the open points of Milestone 1 are in [its progress page](../milestone-1/roadmap-andamento.md) and are not copied here.

## Tasks

| Id | Issue | State | Tests | Open points |
|---|---|---|---|---|
| T58 | #282 put the threat model of the system in the repository | done | none (a document) | PA-84, PA-85 |
| T59 | #26 ADR 0003, identity provider | done | none (a document) | PA-86, PA-87 |
| T60 | #27 local identity provider in Compose | done | none new (the smoke test of the image gained checks) | PA-89, PA-94 |
| T61 | #84 architecture overview | done | none (a document); script of the evidence folder | PA-91; approved on 2026-12-30, PA-90 |
| T62 | #85 system use cases | done | none (a document); script of the evidence folder | PA-91; approved on 2026-12-30, PA-90; PA-92 and PA-93 decided |
| T63 | #86 functional test cases | done | none (a document); script of the evidence folder | PA-91; approved on 2026-12-30, PA-90; PA-95 and PA-96 decided |
| T64 | #28 protect the API with tokens and roles | done (PR 319) | 616 integration, 606 unit | PA-87, PA-97, PA-100 |
| T65 | #87 executable prototype of the screens | done | none (a prototype); script of the evidence folder | PA-99, its third item, and the last part of PA-90; approved by the owner on 2026-12-29; PA-92, PA-93 and PA-98 decided |
| T66 | #88 UI test cases | done | none (a document); script of the evidence folder | PA-91; approved on 2026-12-30, PA-90; PA-101 and PA-102 decided |
| T67 | #29 bind the driver identity to the token | done | 657 integration, 616 unit | PA-97; PA-103 and PA-106 decided; PA-92 built |
| T68 | #66 ADR 0012, payment confirmed by a signed event, and live updates | done | none (a document) | PA-104 and PA-105 decided |
| T69 | #67 payment provider simulator | done | 680 integration, 679 unit | PA-107 decided |
| T70 | #327 standard security response headers | done | 690 integration, 679 unit | none |
| T71 | #89 collaborations specification | done | none (a document); script of the evidence folder | PA-91; approved by the owner on 2026-12-30; PA-112 decided |
| T72 | #24 licence photo in Blob Storage, with an emulator in the local stack (T9 of Milestone 1) | done | 755 integration, 752 unit | PA-108, PA-109; the second item of PA-99 built |
| T73 | #31 Angular skeleton | done | 25 of `web/`, 755 integration, 752 unit | PA-116 and PA-117 decided |
| T74 | #32 Angular login (OIDC) and role guards | done | 144 of `web/`, 764 integration, 754 unit | PA-118, PA-119 |
| T75 | #303 decide who confirms a return | done | none (a decision) | none |
| T76 | #323 write the missing tests of what the API already does | done | 782 integration, 754 unit | PA-95 closed |
| T77 | #320 ask the payment provider for the charge of a return | done | 820 integration, 794 unit | PA-128 confirmed |
| T78 | #33 Admin screen: motorcycle list and registration | done | 234 of `web/`; C1 to C11 in a browser; no C# changed | PA-118, PA-119 and PA-126 decided |
| T79 | #68 receive the payment events | done | 860 integration, 863 unit | PA-130 and PA-131 decided |
| T80 | #34 Admin screen: notifications list | done | 244 of `web/`; N1 to N7 in a browser; no C# changed | none |
| T81 | #41 OpenTelemetry traces and metrics for HTTP and database | done | 881 integration, 878 unit | PA-134, PA-135 |
| T82 | #344 refuse C# code out of format or with warnings in the pipeline | done | 881 integration, 878 unit; no new test | PA-136 |
| T83 | #35 Driver screen: sign-up with CNH upload | done | 304 of `web/`; B1 to B16 in a browser; no C# changed | PA-138, PA-139, PA-140 |
| T84 | #42 one trace from the request to the notification, through the broker | done | 889 integration, 887 unit | PA-141 |
| T85 | #43 follow one rental end to end, and count the charges never confirmed | done | 891 integration, 887 unit | PA-131 closed, PA-142 |
| T86 | #337 find and correct the cause of the event queue test that failed now and then | done | 894 integration, 887 unit | PA-145 |
| T87 | #350 keep failed sends out of the motorcycle trace, and find the charge call by the rental id | done | 897 integration, 889 unit | PA-136, PA-138 confirmed; PA-141, PA-142 changed |
| T88 | #36 Driver screen: available motorcycles, plan choice and start rental | done | 901 integration, 901 unit, 405 of `web/`; B1 to B18 in a browser | PA-139, PA-140 decided |
| T89 | #37 Driver screen: return with simulated and final amount | done | 901 integration, 901 unit, 473 of `web/`; R1 to R10 in a browser | PA-149; PA-99, third item, built as recommended |
| T90 | #38 End-to-end happy path test in the pipeline | done | 901 integration, 901 unit, 473 of `web/`; 2 end-to-end tests; no C# and no screen changed | PA-159, PA-160 decided |
| T91 | #70 Screens: live updates, step 1: the screens ask again every 5 s | step 1 done; the issue stays open for step 2 (#69) | 522 tests of `web/` with lint and build, 2 end-to-end tests, a browser check and the measurement on a local copy (median 2.1 to 2.8 s, slowest 5.0 s, 11 or 12 requests a minute); no C# changed | PA-169, PA-170 |
| T92 | #69 Live updates over WebSocket: payment confirmed, availability, notifications | done | 960 integration, 924 unit; L1 to L8 on a disposable copy of the local stack | none |

## T87 - #350

A publication that failed leaves no span (D284), and each request for a charge is a trace of its own, found by the id of the rental (D285). The observations of the review of #337 about the testing guide, its result and RK-37 are in the same pull request; RK-37 in the rating of the end of Milestone 1 stays as it was written, because a passed gate is a record and had two causes then. On the same day he confirmed PA-109, PA-134 and PA-135, and left the automatic search for personal data in the dashboard of traces for before that view is published (#308, noted in TM-56 of the [threat model](../threat-model.md) and in the limits of the [how-to](../follow-a-rental.md)). Proofs and what was not checked: [the result](350-clean-trace-and-charge-trace/result.md). The review returned the pull request once: a test read the outbox before the worker had committed it, because it waited only for the spans; the two tests of the charge had the same fault with the root of their trace.

## T88 - #36

The driver chooses a plan and a free motorcycle, sees the dates and the total before confirming, rents and sees their rentals; the answer of the plans has the dates and every answer with a rental has the model and the plate, with no migration (D287 to D298). A repeat after an unknown end takes the same key, and the page says that the person may have a rental already. On 2027-01-01, in the project conversation, the owner decided PA-139 and PA-140. Proofs, limits and what was not checked: [the result](036-driver-rental/result.md).

## T89 - #37

The driver chooses the day, sees what the return would cost as the API answers it, confirms and sees the rental closed; a return with no known end is tried again with the same key, and sending one makes the page forget the keys of the requests to rent (D299 to D303). No C# changed. Proofs, limits and what was not checked: [the result](037-driver-return/result.md).

## T90 - #38

A browser follows steps 1 to 5 of the happy path against a new stack, with passwords and data made by the run, in a job of its own (D312 to D314). Each step was seen failing by breaking it in a disposable copy, and the last one in the pipeline too. Proofs, limits and what was not checked: [the result](038-end-to-end-test/result.md).

## Open points

### PA-84 - Nothing says that a new security risk is missing from the threat model
State: OPEN
Chosen: the [threat model](../threat-model.md) is read again at the moments its section 8 lists.
Other options: a rule in `docs/tools/check-artifacts.mjs`, with its tests.
Where: `docs/threat-model.md`, `docs/tools/check-artifacts.mjs`.
If changed: one rule and its tests.

### PA-85 - The roadmap checker reads the tasks of Milestone 1 only
State: OPEN
Chosen: left as it is; the list of issues and the saved status are still checked.
Other options: read the progress page of every milestone, with its tests.
Where: `docs/tools/check-roadmap.mjs`.
If changed: the path of the page and its tests.

### PA-86 - The provider of the published environment is not named
State: OPEN
Chosen: #30 compares and decides ([ADR 0003](../adr/0003-identity-provider.md) gives its questions). The first criterion of #26 is met in part, by the choice of the owner.
Other options: decide now.
Where: `docs/adr/0003-identity-provider.md`, issue #30.
If changed: a new record and the text of #30.

### PA-87 - A role that was taken away still works until the token ends
State: CONFIRMED by the owner on 2026-12-29 (the delay of about five minutes)
Chosen: accept the delay: five minutes locally, plus the tolerance between clocks, 30 seconds. The 30 seconds were taken in #28 (D202) and the owner was not asked about them.
Other options: ask the provider at each request, one more trip each time, against the target of 100 ms (NFR-16).
Where: `ClockTolerance` in `MotorcycleRental/src/MotorcycleRental.Api/Security/AuthenticationSettings.cs`.
If changed: one number, and its tests.

### PA-88 - What happens to #39 if #312 meets the target
State: OPEN
Chosen: #39 stays open in Milestone 2, deferred (D184), last in the order. If #312 meets the target, the owner decides at the end of the milestone.
Other options: close #39 then, or do it as a study of Redis, said as such.
Where: #39, #40 (which depends on it), NFR-11.
If changed: the state of those issues and the text of NFR-11.

### PA-89 - A change of the realm file does not reach a stack that exists
State: OPEN
Chosen: say so in the README. The way is `docker compose down --volumes`, which erases the drivers too.
Other options: apply the file at each start, which would undo what was changed by hand in the console.
Where: `MotorcycleRental/keycloak/import/moto-rental-realm.json`, `MotorcycleRental/docker-compose.yml`.
If changed: one more service, or a script, that applies the file.

### PA-90 - The approval of the architecture overview is pending
State: DECIDED by the owner on 2026-12-30: #84, #85, #86 and #88 are approved, and the approval of the prototype (#87) is kept. OPEN for one part: whether he opened the prototype is still not known, so the fourth criterion of #87 stays met in part
Chosen: the owner looks at #84 to #88 together, with the prototype running (#87), before the screens; #84 closes with the approval registered as pending under LCA. Its fifth criterion is met in part.
Other options: keep #84 open until he approves.
The prototype (#87) was approved by itself on 2026-12-29. He approved it by the images and the file he was sent, and whether he opened the file is not known, so the fourth criterion of #87, which asks for the prototype running, is met in part.
The other four were asked together on 2026-12-30, by a summary of five questions, and his answer was read back to him.
Where: `docs/architecture.md`, `docs/system-use-cases.md`, `docs/functional-test-cases.md`, `docs/ui-test-cases.md`, `docs/milestones.md`.
If changed: the page, in its own pull request.

### PA-91 - Nothing in the pipeline compares the architecture overview with the code
State: OPEN
Chosen: the script of #84 is run by command, and the testing guide says when.
Other options: move it to `docs/tools/`, with its tests, and add a step to the pipeline.
Where: `docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`, `docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs` (the same holds for the system use cases), `docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs` (and for the functional test cases), `docs/milestone-2/088-ui-test-cases/evidence/check-ui-cases.mjs` (and for the UI test cases), `docs/milestone-2/089-collaborations/evidence/check-collaborations.mjs` (and for the collaborations), `.github/workflows/ci.yml`.
If changed: the script, its tests and one step.

### PA-92 - The sign-up asks for an identifier that no artifact mentions
State: DECIDED by the owner on 2026-12-29, in the project conversation ("Sim pra tudo", to the five questions of the prototype): the driver does not see an identifier (option B of the prototype). Built by #29 on 2026-12-30 (D212)
How the API changes, chosen on the facts of a code survey, as the owner asked: the platform makes the code itself and the sign-up stops asking for it, in #29, which may still choose its format. The value can be the `Id` that already exists (36 characters, the column takes 50), so there is no new query, retry or migration; the drivers already stored keep their code, and the lookup by identifier keeps working (FR-12); a client that still sends the field is not refused, because `RequestBodyFormatter` ignores unknown fields, and its value is not kept. Not taken: removing the identifier from the API and the database, which erases stored codes, changes FR-12 and DR-02 and departs from the text of the challenge, which lists it.
Chosen: the [system use cases](../system-use-cases.md) follow the code: the driver types it (`CreateDriverRequest` requires it, unique among the drivers), while UC-06, FR-10 and #35 do not list it.
Other options: the screen makes one and does not show it; the API stops asking for it, now that a person is known by the sign-in.
Where: SUC-08 of `docs/system-use-cases.md`, plans of #29 and #35.
If changed: SUC-08, and with the last option the sign-up of the API.

### PA-93 - Who starts the payment
State: DECIDED by the owner on 2026-12-29, in the project conversation ("Sim pra tudo", to the five questions of the prototype): the platform asks for the charge when it registers the return (option A of the prototype), and the screen only follows it. #320 builds the request; #66 keeps the contract
Chosen: the page writes "the charge is asked for" and leaves who asks to #66: UC-12 says the provider charges after the return, #70 says the return screen starts it, #67 only says the simulator accepts a charge request, and TM-50 asks that what the simulator offers for tests is not usable by a client.
Other options: recommended to #66: the platform asks for the charge when it registers the return, so the amount comes from the platform and not from the browser; or the screen asks the simulator.
Where: SUC-15 and SUC-16 of `docs/system-use-cases.md`, issues #66, #67, #70 and #320.
If changed: those two use cases.

### PA-94 - The third criterion of #27 is met in part
State: OPEN. Told to the owner on 2026-12-29 that the passwords are random in `.env`; the owner asked for no change
Chosen: in the work, by the option ADR 0003 recommends (D186): the versioned file has the test people, marked as such, and their random passwords stay outside the repository.
Other options: the passwords in the realm file, as the criterion says. TM-44 would then be accepted by decision of the owner, and not treated.
Where: `MotorcycleRental/keycloak/import/moto-rental-realm.json`, `MotorcycleRental/init-env.sh`, `MotorcycleRental/get-token.sh`, `MotorcycleRental/check-realm.sh`.
If changed: small, in those files and in the Compose file, but it reaches only a stack whose data was erased (PA-89).

### PA-95 - Some flows that exist have no test, or a test of a part of them
State: DECIDED by the owner on 2026-12-30: one new issue that writes all the missing tests, #323. FT-048 was of #24, which wrote it with FT-042 and FT-047
Chosen: the [functional test cases](../functional-test-cases.md) list them in section 9, by group, and no test is written. Recommended: one new issue that writes all the missing tests, starting with FT-070 and FT-104 (the process that stops after saving), because they are about an effect done twice.
Other options: each screen issue writes the ones of its flows; one issue for FT-070 and FT-104 alone, and the others with the issue that changes each flow; leave them.
Where: section 9 of `docs/functional-test-cases.md`.
If changed: new issues, and the state of each case when its test exists.

### PA-96 - Which cases enter which issues as acceptance criteria
State: DECIDED by the owner on 2026-12-30: one line in each issue, with the link of the page and the names of its cases. The issues have it since that day
Chosen: the list is section 9 of the [functional test cases](../functional-test-cases.md), and no issue was edited. Recommended: one line in each issue that links the page and names its cases, so that each case has one home. The cases of the API that a screen cannot meet are listed apart.
Other options: copy the text of the cases into the issues; nothing, and the plan of each issue reads the page; each issue cites the whole use case and not the cases.
Where: section 9 of `docs/functional-test-cases.md`; the 17 issues it lists.
If changed: the text of those issues.

### PA-97 - The sign-up tells that a company number or a licence is registered
State: OPEN
Chosen: the 409 stays, now only for who signed in with the role `driver` (D198) and is not a driver yet (#29): a registered person is told that they are one before the numbers are looked at. Who signed in and is not registered can still learn it.
Other options: one sentence for every refusal of the sign-up, which stops telling the person what to correct.
Where: the sign-up of `DriverService`.
If changed: one sentence and its tests.

### PA-98 - The language of the real screens
State: DECIDED by the owner on 2026-12-29, in the project conversation ("Sim pra tudo", to the five questions of the prototype): English in the screens of Milestone 2; Portuguese may come later
Chosen: the [prototype](../prototype/README.md) is in English (D199). Recommended for the screens of Milestone 2: English too, which costs nothing; Portuguese with a code can come later. The people who rent are Brazilian, and the API answers in English and gives no code by which to translate.
Other options: Portuguese, with a stable code in each refusal of the API, a new issue before #33; Portuguese, translating by the text of the sentence, which breaks when a sentence changes.
Where: #31 to #37, #70, and the refusals of the API.
If changed: a new issue for the codes, and the words of the screens.

### PA-99 - Three things the screens need and the API does not give
State: DECIDED by the owner on 2026-12-29, in the project conversation ("Sim pra tudo", to the five questions of the prototype) for the first two items: the answer of a rental gains model and plate, in #36, and #24 also accepts JPEG (built on 2026-12-30). OPEN for the third, the days used, which was not asked: #37 built the recommendation (D300), which the owner can reverse
Chosen: the prototype shows the model and the plate of a rental, marked as planned (#36), and the photo in JPEG as accepted (#24; until then, as planned). Recommended: the answer of a rental gains model and plate, in #36, because it has only the id of the motorcycle and a driver has no address that reads one; and #24 also accepts JPEG, because the camera of a phone usually saves JPEG or HEIC (general knowledge, not read in a source). Third and small: the screen of a registered return shows the days used, which only the simulation brings; recommended, the screen keeps the ones of the simulation.
Other options: the screens of a rental show no motorcycle; the photo stays PNG or BMP only; the answer of a return gains the days used.
Where: `RentalResponse`, #35, #36, #37; the states `rentals-list`, `rental-active`, `rental-completed`, `return-done` and `return-done-b`.
If changed: the text of #36 and #37, and those five states.

### PA-100 - The measurement workflow has no token and the cloud template has no issuer
State: OPEN
Chosen: left to the migration (#30, #308): both files are guarded, and nothing runs there since the published environment is off. `.github/workflows/response-time.yml` would stop with a message that asks for the tokens. `infra/api.json` gives no `Authentication:Issuer`, so an image of today does not start in the cloud: it fails closed.
Other options: change both now, with no provider to point to.
Where: `.github/workflows/response-time.yml`, `infra/api.json`.
If changed: the settings of the API in the template, and two secrets or a step that gets the tokens in the workflow.

### PA-101 - The screen issues do not ask for all the component tests of the UI test cases
State: DECIDED by the owner on 2026-12-30: one line in each screen issue, with the link of the page and the names of its cases. The issues have it since that day
Chosen: the page says which issue writes each case, and no issue is edited. Recommended, after the owner approves the page: one line in #32 to #37, #38 and #70, with its link and the names of the cases.
Other options: only what each issue asks today, and the other cases with no test.
Where: section 7 of `docs/ui-test-cases.md`. #32 asks tests of the guards and of the interceptor, #34 of the list and the empty state, and no issue names the list of rentals: #37 puts "Rental history beyond the current rental" out of its scope, and the end-to-end path goes through "My rentals". #70 extends the end-to-end test and comes before #38, which creates it, in the order of the roadmap.
If changed: one line in each issue, or the column "Test" of the cases left out.

### PA-102 - The prototype draws no unexpected error on what writes
State: DECIDED by the owner on 2026-12-30: on a 500, the screen shows the error of the API and keeps what was typed, with a component test in each screen issue. The prototype does not draw it
Chosen: a declared gap. `new`, `signup`, `photo`, `confirm` and the confirmation of a return draw "no answer" and no 500, so UT-068 and UT-097 leave open what is seen on a 500. Recommended: each screen issue shows the sentence of the API there, keeps what was typed and writes its test.
Other options: draw the states in the prototype, each with its row and its case.
Where: section 6 of `docs/ui-test-cases.md`; #33, #35, #36, #37.
If changed: the prototype, its README and five cases.

### PA-103 - What to do with the drivers that have no person
State: DECIDED by the owner on 2026-12-30, in the project conversation ("sim nas duas"): they stay with no person, and only the administrator sees them
Chosen: leave them, with a documented command that writes the person in the row, by who runs the stack. They are the ones stored before #29 and the ones whose account was erased and made again at the provider. Nobody acts for them, and the motorcycle of an active rental of one stays rented (RK-60). Only invented local data exists.
Other options: the person claims the driver by sending the same documents, which gives a record to whoever knows two numbers; an endpoint for the administrator to tie or to return, an issue of its own; erase them, which loses rentals.
Where: "Known hurdles" of the [testing guide](../guide/testing.md); `Drivers.Subject`.
If changed: an endpoint, its rule and its tests.

### PA-104 - What the business does with a rental that is never paid, or refused
State: DECIDED by the owner on 2026-12-30, in the project conversation ("1. sim"): nothing blocks in Milestone 2, and who never paid can rent again
Chosen: nothing in Milestone 2; the driver sees the state, the operator sees the charge (#320), and the driver can rent again.
Other options: refuse a new rental while one is unpaid (a new rule, with its own issue); tell an administrator, who today has no screen for it.
Where: [ADR 0012](../adr/0012-payment-events-and-live-updates.md); #320.
If changed: a rule of the business, its cases and an issue.

### PA-105 - The live channel is more than anything measured asks for
State: DECIDED by the owner on 2026-12-30, in the project conversation ("faça os 2"): the live channel stays, with the exception to D91 accepted, in two steps of #70, each measured. First the screens read the state from time to time; then the channel enters, it is measured again, and the reading stays as a reserve, more spaced. The 5 s and the 60 s of the issues are choices of who wrote the plan, not of the owner, and were not measured
Chosen: SignalR, because the story, #69 and #70 were written for it and learning it is a goal. Choosing it also accepts an exception to D91: each instance of the API reads the table of changes in the background while somebody is connected. Polling avoids it.
Other options: polling every few seconds, which meets the three stories with no channel, no table of changes and almost nothing of #69, and could be replaced later.
Where: [ADR 0012](../adr/0012-payment-events-and-live-updates.md), its change of 2026-12-30; D210 and D215; #69 and #70.
If changed: D210, #69, #70, SUC-18.

### PA-106 - Nothing shows that a document belongs to who sends it
State: DECIDED by the owner on 2026-12-30, in the project conversation ("sim nas duas"): for now nothing checks that the company number and the licence are of who signs up, and it is looked at again before real people use the platform
Chosen: nothing is built, and TM-02 is accepted. Somebody with an account can register with the numbers of another person, who is then refused.
Other options: the administrator approves each driver before the first rental, an issue of its own after #24 and #57; an outside service checks the number, with a cost, a contract and personal data sent out.
Where: TM-02 of the [threat model](../threat-model.md), RK-01.
If changed: the state of TM-02 in the threat model, or a new issue.

### PA-107 - The payment simulator forgets its charges when it restarts
State: DECIDED by the owner on 2026-12-30, in the project conversation ("Sim"): the simulator forgets its charges when it restarts
Chosen: the charges are in memory, and the id of the event comes from the rental, so nothing is charged or counted twice. An event on its way at the restart arrives with the next request of the platform, up to one hour later, and a refused charge could be accepted if the platform asked again.
Other options: a file for each charge in a volume; a database of its own.
Where: D218; `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/Charges.cs`.
If changed: that class, a volume and the reading of it at the start.

### PA-108 - Where the photos go when nobody chooses the storage
State: OPEN
Chosen: with `Storage:Provider` absent, the photos go to a folder beside the API, as before. The Compose file chooses the emulator of Blob Storage. Recommended, because the scripts that start the API alone keep working with no container more. The price: when the published environment comes back, `infra/api.json` has to choose the storage, or the photos go to the disk of the container again (TM-57, #308).
Other options: refuse to start with no choice, as the API does with no `Authentication:Issuer`; those scripts and the templates change then.
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/StorageProvider.cs`, D221.
If changed: that class, its tests, the scripts that start the API and `infra/api.json`.

### PA-109 - Two photos of one driver sent at the same moment
State: CONFIRMED by the owner on 2027-01-01, in the project conversation: kept as it is
Chosen: one is stored and the other is refused with 409, "The driver was changed or deleted by another request. Read it again and repeat the operation". Until #24 both were answered 200 and the last one stayed, so a client can see the difference. Recommended: no request waits and no answer is new.
Other options: a lock of the row of the driver, with which both are answered 200 and the second takes the place of the first; it holds a transaction open while the photo travels to the storage.
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/DriverConfiguration.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`, D222, [ADR 0006](../adr/0006-concurrency.md).
If changed: the service, a method of the repository and the tests of the photo sent at the same moment.

### PA-112 - The gate LCA is still pending
State: DECIDED by the owner on 2026-12-30: go
Chosen: the go of LCA is asked in the same message that asks for the approval of the [collaborations](../collaborations.md) (#89). The five artifacts of Elaboration are approved and the gate has no decision, while its step comes before this one in [scope](../scope.md). No page says that LCA was given before he gives it.
Other options: leave it for the end of the milestone, with IOC.
Where: `docs/milestones.md`, "LCA: end of Elaboration".
If changed: that line, with the decision and its date.

### PA-116 - Which version of Angular
State: DECIDED by the owner on 2026-12-30: Angular 21
Chosen: 21, in long-term support until 2027-06.
Other options: 22, active until 2027-06 and supported until 2028-06; it would change the title of the issue and ask Node 24.15 or newer.
Where: `web/package.json`.
If changed: the versions of `@angular/*` and angular-eslint, TypeScript and the words "Angular 21" in the pages.

### PA-117 - Whether "Front end" is a required check of `main`
State: DECIDED by the owner on 2026-12-30: yes
Chosen: the line is in `.github/rulesets/main.json`, which has seven checks. The ruleset is applied on GitHub right after the merge of #31, and not before: until then another pull request has no such job. After it, the open pull requests are updated from `main`.
Other options: not required, with only the rule of the loop.
Where: `.github/rulesets/main.json`.
If changed: that line and the pages that count the checks.

### PA-118 - Whether the provider gives a new refresh token at each renewal
State: DECIDED by the owner on 2026-12-30: the same refresh token until the session ends, only on the local environment, looked at again in #30
Chosen: the same one each time, as Keycloak does with no setting. A refresh token that was stolen works until the session ends (30 minutes idle, 10 hours, or the sign-out); an answer that was lost costs nothing, because the next renewal works. Recommended for the local stack, where the token is only in the memory of the page; #30 looks at it again for the published provider.
Other options: a new one each time, and the one of before is refused. The second use of a stolen token shows the theft; a person whose answer was lost passes by the provider again.
Where: `MotorcycleRental/keycloak/import/moto-rental-realm.json`, `web/src/app/auth/oidc-provider.ts`, D237.
If changed: two lines in the realm file, which a stack that exists does not read, and a check with two tabs of one person.

### PA-119 - What is said when the person signs out and the provider does not answer
State: DECIDED by the owner on 2026-12-30. The sentence stays. For the second part ("Da pra ser desconectado automático? Ou o vencido nao contar mais"): when the access has expired and the provider does not answer the renewal, the page puts the person out by itself, built in #33. UT-005 then also says "You were signed out" and the sentence of the session that may be open
Chosen: "You signed out", as drawn, and below it "The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser". Recommended: without it "Sign in again" could let the next person in with no password, and nothing would have said so.
Part of the same question: with the token ended and the provider down, the person cannot sign out at all. Every area leads to "Sign-in is unavailable now. Try again later", which as drawn (UT-005) has no "Sign out", and the refresh token stays in the memory of the page until the tab is closed or the provider answers. Built: as drawn. Recommended: "Sign out" on that screen too, when there is a person in the page, which clears the page and says the sentence above.
Other options: only what is drawn, in both.
Where: `web/src/app/signin/sign-in.ts`; the prototype has no such state.
If changed: that sentence and its test; for the second part, a button on UT-005, the prototype, the UI test case and a test.

### PA-126 - What was typed is lost when the session ends during a registration
State: DECIDED by the owner on 2026-12-30: what was typed may be lost. It stays as it is, with no change of code
Chosen: lost, as it is. It happens only when the session at the provider is over (30 minutes idle, 10 hours, signed out elsewhere) or the provider is down, which since PA-119 puts the person out. Nothing was stored; the person signs in and types four fields again. Recommended.
Other options: keep the form in `sessionStorage` through the trip to the provider, in every form; the sign-up has personal documents, which D236 keeps out of there.
Where: `web/src/app/motorcycles/motorcycle-form.ts`, `web/src/app/auth/session.ts`.
If changed: the storage of the form, its removal and the tests of both.

### PA-128 - What the worker does when nobody chose a payment provider
State: CONFIRMED by the owner on 2026-12-30: the worker starts and warns, as it is today. PA-108 was not in the answer; PA-130 was answered later on the same day
Chosen: with `Payments:Provider` absent, the worker starts, writes a Warning and the charges wait; `/health/charges` shows them with 0 attempts. Recommended, because the scripts that start the worker alone keep working. The price: a published environment that forgets the setting charges nobody, and only the warning and that address say so (#308).
Other options: refuse to start with no choice, as the API does with no `Authentication:Issuer`; four scripts and test hosts then have to say `None`. It is the same question as PA-108.
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/PaymentSetting.cs`, D252.
If changed: that class, its tests and those scripts.

### PA-130 - What the API does with no secret of the payment events
State: DECIDED by the owner on 2026-12-30: with no secret of the events the API starts and only warns in the log, as it is today
Chosen: with no `Payments:Webhook:Secret` the API starts, writes one Warning, and the address of the events does not exist. Recommended, because the scripts that start the API alone and the published template have no provider, and nothing is believed with no secret. The price: an environment that forgets the secret leaves every rental waiting for payment, and only the warning says so (#308).
Other options: the API does not start with no secret. A forgotten one is seen at once, and every script and the published template need one.
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/WebhookSetting.cs`, D256.
If changed: that class, its tests, those scripts and the published template.

### PA-131 - Charges accepted and never confirmed are in no number
State: DECIDED by the owner on 2026-12-30: the number is left to the issues of the monitoring. #41 is about HTTP and the database only, so it is for #43, which describes the basic metrics. CLOSED by #43: `/health/charges` says `unconfirmed` and `oldestUnconfirmedAgeSeconds` (D278); no alert
Chosen: `/health/charges` stays as it is: it counts what the provider has not accepted, or refused for good. Recommended, because no issue asks for more. The price: with RK-75, a secret or a clock that does not agree, every rental waits for payment and that address looks healthy; only the Warnings of the log tell.
Other options: one more number there, of the charges accepted long ago and not confirmed; an alert with the monitoring (#43).
Where: `MotorcycleRental/src/MotorcycleRental.Api/Health/ChargeStateEndpoint.cs`.
If changed: its query, its test and the README.

D254, of the same issue, was taken by the recommended option and confirmed by the owner on 2026-12-30: the database itself, with one statement, makes sure that a rental is paid only once.

### PA-134 - The API does not continue a trace begun by who calls it
State: CONFIRMED by the owner on 2027-01-01, in the project conversation: kept as it is
Chosen: each request begins a trace of its own, and the `traceparent` of a client is not read. Recommended: today no caller sends one on purpose, and with the identifier of the caller two requests could have the same one, or ask not to be recorded. The price: if the page of the front end comes to have traces, they will not join the ones of the API.
Other options: take the trace of who calls, who can then repeat or choose the identifier.
Where: `MotorcycleRental/src/MotorcycleRental.Api/Telemetry/NoTraceOfTheCaller.cs`, D262.
If changed: that class, the propagator in `TelemetryRegistration.cs` and `RequestLogTests.An_identifier_sent_by_a_client_is_not_taken`.

### PA-135 - The text of the SQL is in the trace, with no value
State: CONFIRMED by the owner on 2027-01-01, in the project conversation: kept as it is
Chosen: it stays, because it shows which command took the time. Every command of the platform sends its values as parameters, which do not leave. It tells the names of tables and columns to who opens the dashboard, which asks for a token and answers on this machine only. Recommended, and to look at again before the view is published (#43, #308).
Other options: only the operation, with no text.
Where: `MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/OnlyAllowedNames.cs`, D261.
If changed: `db.query.text` leaves that list, and the tests that find a command by its text.

### PA-136 - CA1816 is not asked of the test classes
State: CONFIRMED by the owner on 2027-01-01: CA1816 stays off in the tests
Chosen: left out by size (D265): 51 places, the `DisposeAsync` of the test classes, above the 40 of a group, and `dotnet format` does not fix them. It is `suggestion` for `tests/`; in `src/` it is a warning and its three places were corrected.
Other options: add the call in the 51 places; seal the test classes; turn the rule off for the tests as a rule that does not fit them.
Where: `MotorcycleRental/.editorconfig`.
If changed: one line there, and 51 places.

### PA-138 - The content of the photo is checked only by the API
State: CONFIRMED by the owner on 2027-01-01: only the API checks the content of the photo
Chosen: the screen refuses the name and the size when the file is chosen; a file whose content is not its name (a text named `cnh.png`) is sent and refused by the API (D268). The second criterion of #35 is met in part.
Other options: read the first bytes in the page, a second copy of the rule of the formats.
Where: `web/src/app/registration/licence-photo.ts`, D268.
If changed: that read and its tests.

### PA-139 - The screens of the driver are wider than the prototype draws them
State: DECIDED by the owner on 2027-01-01, in the project conversation ("1. Mantém"): the width stays (D298)
Chosen: left in the shell of the application: at 1100 px the screens are wider than the prototype and the buttons are not of the whole width.
Other options: narrow them, which changes the shell that #36 and #37 use.
Where: `web/src/styles.css`, `docs/milestone-2/035-driver-sign-up/evidence/design-pass.txt`.
If changed: the styles of the shell, and the browser checks of the screens run again.

### PA-140 - The half of FT-030 that asks to rent has no issue
State: DECIDED by the owner on 2027-01-01, in the project conversation ("1. Sim"): FT-030 is a case of #36
Chosen: #35 proves the sign-up with category B; the refusal of the rental waits for the screen of #36, whose row in section 9 of the [functional test cases](../functional-test-cases.md) does not list FT-030. Recommended: add FT-030 to that row and to #36.
Other options: leave the refusal proved by the tests of the API only.
Where: section 9 of `docs/functional-test-cases.md`, issue #36.
If changed: one row and the text of #36.

### PA-141 - With the broker out, each attempt to send is one more span in the trace of the request
State: CHANGED by the owner on 2027-01-01: not even the first failure is in the trace; the failure stays in the log and in the outbox. Built by #350 (D284)
Chosen: every attempt is recorded (D276), because it shows why the notification was late. The attempts grow apart up to 60 s, so a day without the broker leaves about 1,440 spans in the trace of the first event of the line, and that trace lasts as long as the outage.
Other options: record only the attempt that worked, and leave the failures to the log and to `LastError`.
Where: `MotorcycleRental/src/MotorcycleRental.Application/Outbox/OutboxDispatcher.cs`, [ADR 0008](../adr/0008-transactional-outbox.md).
If changed: the span of the dispatcher, and the test of the broker stopped in `EventTraceTests`.

### PA-142 - The trace of the request of a charge is not found by the id of the rental
State: CHANGED by the owner on 2027-01-01: the call is found by the id of the rental. Built by #350 (D285)
Chosen: left as it is, and said in [the how-to](../follow-a-rental.md): the worker writes "The provider accepted the charge of rental ..." after the call ended, so that line has no trace id, and the reader takes the `PUT` of that moment in the dashboard. The price: with several charges at once nothing says which is which.
Other options: the worker opens a span around each charge, and the line and the call are in one trace found by id. It is a change of the worker and of its tests, which #43 did not ask for.
Where: `MotorcycleRental/src/MotorcycleRental.Application/Payments/ChargeRequester.cs`, `MotorcycleRental/follow.sh`.
If changed: that class, `WorkerTelemetryTests` and the how-to.

### PA-145 - The two failures of the pipeline cannot be read after the fact
State: OPEN
Chosen: #337 is closed (D283). The reports of the two runs have no count by event, so their link to the cause is an inference: the code allows it, it gives the same expired wait in both cases, and the other causes were forced and look different. A next failure will tell what it saw, and would open the issue again. In #337 no failure came by itself: 40 cases of the test and one run of the suite, all green before the correction.
Other options: keep the issue open until a failure of the pipeline shows the cause. Nobody knows when, and the correction would be merged all the same.
Where: [the result of #337](337-event-queue-test/result.md).
If changed: the state of the issue and its row in the roadmap.

### PA-149 - The card of a returned rental gains a button the prototype does not draw
State: OPEN
Chosen: "Open this rental" is on every card of My rentals (D303), because with no button the day, the penalty and the extra days of a returned rental are seen only right after the return.
Other options: leave the card as drawn, and then only the address opens a returned rental. To change it is one line.
Where: `web/src/app/rental/rentals.ts`.
If changed: that line and its test.

### PA-159 - Whether "End-to-end test" is a required check of `main`
State: DECIDED by the owner on 2027-01-02, as recommended ("Sim pros dois"): it is required. The ruleset was applied the same day, with eight checks
Chosen: recommended, yes. The line is in `.github/rulesets/main.json`, which has eight checks, and nothing was applied on GitHub. To apply it, after the merge of #38 and with the word of the owner, the `PUT` of the [cloud guide](../guide/cloud.md); then the open pull requests are updated from `main`.
Other options: leave it out, and a red run depends on whoever merges reading it; then the line leaves the file. As a required check, a failed download or a failure of GitHub also blocks the merge.
Where: `.github/rulesets/main.json`.
If changed: that line and the pages that count the checks.

### PA-160 - Some UI and functional test cases are met with the data of one run, and not with the ones written in the case
State: DECIDED by the owner on 2027-01-02, as recommended ("Sim pros dois"): accepted
Chosen: recommended, accept. The path goes through each of the 19 UI cases and of the seven functional cases of the issue, and what one run does not show (the third column of "The steps and the cases" in the [plan](038-end-to-end-test/plan.md), among it parts of FT-025, FT-041 and FT-089) has its test at a lower level.
Other options: fill the stack with the seven motorcycles and a second rental before the path, which makes it slower and proves again what the component tests prove.
Where: `web/e2e/happy-path.spec.ts`.
If changed: the data the test makes before the path.

### PA-169 - Two sentences of the payment that the prototype does not draw
State: OPEN
Chosen: recommended, "Payment refused" and "No charge was asked for this rental", since ADR 0012 names the state and the prototype does not draw it.
Other options: other words, or draw the two states in the prototype first.
Where: `web/src/app/rental/payment.ts`, `web/src/app/rental/rental.ts`.
If changed: the sentences and their tests.

### PA-170 - A screen that asks keeps the session of who left it open
State: OPEN
Chosen: recommended, accept it: to ask while the screen is open renews the token, so the session does not end by being idle while it is open.
Other options: stop asking while the page is hidden.
Where: `web/src/app/api/ask-again.ts`.
If changed: that function and its tests.

## T92 - #69

The API tells who is connected, over WebSocket, of their payment, of a motorcycle rented or returned and of a new notification. Triggers write each change in the statement of its fact, and each instance reads the changes once a second while it has somebody connected (D304 to D308). No screen listens to it yet: that is step 2 of #70. Proofs, limits and what was not checked: [the result](069-live-updates/result.md).

## Reviewer observations for the end of the milestone

| Task | File | Observation |
|---|---|---|
| T58 #282 | `docs/threat-model.md` | #27 has a criterion that versions the test credentials, and question 12 of the page asks that none be versioned: to settle in the plan of #27. Settled in D186; the criterion is met in part: told to the owner on 2026-12-29, who asked for no change (PA-94). |
| T58 #282 | `docs/threat-model.md` | TM-15 and TM-42 have leftovers already said in RK-35 and RK-41 and stayed one row each, against "a threat treated in part is two rows". |
| T58 #282 | `docs/threat-model.md` | TM-24 cites #56, still open. |
| T59 #26 | `docs/adr/0003-identity-provider.md` | No command proves that a linked page says the sentence that cites it: a figure is searched in its page by hand. |
| T62 #85 | `docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs` | The script does not check the order of the refusals, and skips the lines with "planned" or "decided in". |
| T63 #86 | `docs/system-use-cases.md` | SUC-10 E6 says that a driver changed by another request refuses the photo. Only a driver that was removed does: `Driver` has no version of the row, so of two photos sent together the last one stays. Corrected by #24 on 2026-12-30: the driver has a version, one photo is stored and the other is refused, and the text did not change. |
| T60 #27 | `MotorcycleRental/docker-compose.yml` | The worker stopped once with the files of `main`, with no output kept; the reviewer reproduced it 3 of 3 with RabbitMQ at 0.5 CPU. It is not of the sign-in. |
| T60 #27 | `docs/milestone-2/027-local-identity-provider/evidence/15-console.jpg` | It shows the users of the realm `master` and not the test people. |
| T63 #86 | `docs/milestone-2/086-functional-test-cases/evidence/03-cases-against-tests.md` | The part of `checks.sh` of #27 that serves FT-006 and FT-010 only prints its result and does not judge it; the page says "by hand", and not that the output must be read. |
| T64 #28 | `docs/issues/004-dotnet10/run.sh`, `docs/issues/004-dotnet10/scenario.mjs` | The characterization of #4 changed and nobody has run it since: run it before using it as a reference. |
| T64 #28 | `docs/milestone-2/028-api-authorization/evidence/07-swagger.png` | It shows the 200 and not the sign-in through Keycloak. The reviewer walked that path again, and it works. |
| T69 #67 | `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/EventDelivery.cs` | A `Retry-After` that does not fit the type of .NET is ignored, and the normal wait is used. |
| T69 #67 | `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/SimulatorSettings.cs` | A tiny `Webhook:TimeoutSeconds` stops the start with an error that does not name the setting. |
| T69 #67 | `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/SimulatorSettings.cs` | It is a record that holds the secrets, and a record writes all its values as text: never write it to a log. |
| T69 #67 | `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/EventDelivery.cs` | An event already held by `outOfOrder` waits up to 60 s even when the mode goes back to `normal`. |
| T70 #327 | `docs/milestone-2/327-security-headers/result.md` | The API was not checked in the whole Compose stack: it ran with `dotnet run`, and the image is built by the pipeline. |
| T70 #327 | `docs/milestone-2/327-security-headers/result.md` | Nobody tried a browser without the antivirus of the machine between it and the API. |
| T70 #327 | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/SecurityHeadersMiddleware.cs` | A new version of Swashbuckle can change the style of the logo with no test turning red. Proposal: a test that computes the hash from `/swagger/swagger-ui-standalone-preset.js`. |
| T70 #327 | `docs/milestone-2/327-security-headers/evidence/browse.mjs` | The script depends on a folder of the npx cache of the machine that ran it. |
| T73 #31 | `web/package.json` | The `overrides` stay, some of them a major ahead of what Angular CLI 21 asks. `ng add` and `ng update` were not tried with them; #32 added its package with `npm install`. |
| T74 #32 | `docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs` | It takes a card of the use cases as one with a screen by the word "planned" after "Screen:". The card of SUC-01 keeps that word ("planned by the prototype"), and so has to each card that #33 to #37 change, or the script has to learn the word "exists". |
| T67 #29 | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyDocumentation.cs` | The document of the API does not say that an `Idempotency-Key` is worth only for the person who sent it. Left out of #323, which changes no code. |
| T76 #323 | `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs` | A connection that fails outside the steps that expect it ends the case with "fetch failed" and no name of the step. |
| T76 #323 | `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs` | In `role-taken` the restoration is armed before the role is taken away, so a Ctrl+C before that gives the role to who still has it. Nobody ran an interruption. |
| T76 #323 | `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs` | The note about Ctrl+C in `role-taken` tells only the harmless case. A hypothesis, not proved: the case goes on during the restoration and takes the role away after it. It affects only the disposable copy. |
| T14 #57 | `MotorcycleRental/tests` | The sentence of the refusal for a missing photo is repeated in six tests; a constant in `Support/` would do. |
| T14 #57 | `docs/milestone-2/086-functional-test-cases/evidence/deliberate-breaks.mjs`, and the ones of #87, #88 and #89 | Some breaks no longer give the expected result on `main`, from before #57. Seen in the review: 6 of #86, 1 of #88 and 2 of #89. Run again in #320 on commit fca9ada: 0 of #86, 1 of #87, 1 of #88 and 2 of #89. |
| T60 #27 | `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh` | It was said, from reading only, not to rewrite `Authentication__Issuer`, which would stay at port 8180. Read again in #320 on commit fca9ada: it has a line that rewrites it to 28180. Not run. |
| T77 #320 | `MotorcycleRental/tests` | `PaymentClaimTests.Only_the_charges_that_are_due_are_claimed_oldest_first_...` stays green without the `ORDER BY` of the claim: it does not prove the order. |
| T77 #320 | `docs/milestone-2/320-charge-request/result.md` | It says that `162-migration-identity/local-transition-test.sh` was not run. The reviewer ran it, and it passed. |
| T77 #320 | `MotorcycleRental/src/MotorcycleRental.Api/Health/ChargeStateEndpoint.cs` | `/health/charges` does not show a charge already accepted whose hourly request fails. |
| T77 #320 | `docs/process.md` | The drawing of process P4 does not show the charge. |
| T78 #33 | `docs/risk-analysis.md` | The rows of RK-72 to RK-74 are out of order in the table of the risks: RK-73, RK-72, RK-74 come apart from their places. |
| T78 #33 | `docs/milestone-2/033-admin-motorcycles/evidence/browser-032.txt` | It does not prove the new run of the check of #32 after the merge. |
| T78 #33 | `docs/milestone-2/088-ui-test-cases/evidence/deliberate-breaks.mjs` | Break (g) already failed on `main` before #33. |
| T79 #68 | `MotorcycleRental/tests` | No test proves that `Payments:Webhook:ToleranceSeconds` changes the check of the time. |
| T79 #68 | `MotorcycleRental/tests` | No test tells the bytes received from a body written again: the check could be made over the second with all of them green. |
| T79 #68 | `docs/milestone-2/068-payment-webhooks/evidence/stack.sh` | It ends with success also when the two lists of containers are different. |
| T79 #68 | `docs/milestone-2/068-payment-webhooks/result.md` | It says "the first run found the lists equal", and no output of that run was kept. |
| T80 #34 | `web/src/app/notifications/notification-list.ts` | A page of notifications that stopped existing does not go back to the last one, as the list of motorcycles does; it cannot happen today, because nothing removes a notification, and counts if a cleanup comes. |
| T81 #41 | `docs/milestone-2/041-opentelemetry/evidence/breaks.txt` | Line 1 says that F1, F4, F7 and F8 were not seen failing, and the file itself shows that they were. |
| T81 #41 | `MotorcycleRental/src/MotorcycleRental.Worker` | With the telemetry on, the worker sends `traceparent` to the payment provider; the plan said the HTTP that leaves did not change, and `041-opentelemetry/result.md` does not record it. |
| T81 #41 | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry` | The `Host` header of the client enters the trace (`server.address`): to rate again before the view is published (#43, #308). |
| T81 #41 | `docs/milestone-2/041-opentelemetry` | C4, the search by hand in the dashboard, has no output kept. |
| T81 #41 | `docs/collaborations.md` | The row "Traces, metrics and their view" says that every part sends them, and only the API and the worker do. |
| T81 #41 | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry` | The metrics of Npgsql leave without the name of the pool: an assumption that was not tested. |
| T82 #344 | `docs/milestone-2/344-csharp-lint/evidence/04-build-and-format.txt` and `05-eight-projects.txt` | The messages of `dotnet format` are in Portuguese, and the plan asked for `DOTNET_CLI_UI_LANGUAGE=en`. |
| PR 343 (no issue) | `docs/guide/pages.md` | The command that looks for secrets also answered "no leaks found" when it had read no commit, and its row did not say so. Corrected by #344 (commit 8ea2779): the row says that the number of commits must not be 0. |
| T83 #35 | `web/src/app/motorcycles/motorcycle-form.ts` | After a registration with no answer, a mistake of a field at the next press replaces the notice with "Nothing was registered", which is not known: the defect that #35 corrected in the sign-up. Read in the code, not run. |
| T83 #35 | `web/src/app/registration` | The blocks of the failed read and of "not registered", and the tell, failed and focus of the form, repeat what `motorcycle-form.ts` does: extract when #36 brings the third form. Answered by #36 (D297): the failed read, "not registered" and the move of the focus are in `web/src/app/tell`. |
| T83 #35 | `web/src/app/registration/licence-photo.ts` | After no answer or a 500 there is only "Send again": to change the file the person leaves and comes back. As in the prototype. |
| T83 #35 | `web/src/app/registration/licence-photo.ts` | A file one byte over the limit is shown as "5.0 MB" beside "larger than 5 MB". |
| T84 #42 | `docs/guide/testing.md`, `README.md` | The line of the smoke test did not say that it checks the identifier of the registration in the log of the worker. Corrected by #43. |
| T84 #42 | `MotorcycleRental/src/MotorcycleRental.Application/Outbox/EventTrace.cs` | With a stored or received text that is null or cannot be read, and a current activity, the span of `EventTrace.Start` may become its child. A supposition, not tested. |
| T84 #42 | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging` | The conventions of OpenTelemetry also ask for `messaging.operation.name`, which the code does not write, and the `messaging.*` names still change. |
| T85 #43 | `MotorcycleRental/follow.sh` | It uses `${1,,}`, which asks for bash 4: with the 3.2 of macOS it would fail. A supposition, not tested. |
| T85 #43 | `MotorcycleRental/follow.sh` | No test of the pipeline covers it: its check is run by hand. |
| T83 #35 | `docs/risk-analysis.md` | RK-72 says "happened again" for a defect of another cause: the sign-up forgot a sending that got no answer, and no copied rule or type was wrong. To adjust the text, or to give that cause a row of its own. |
| T83 #35 | `docs/functional-test-cases.md` | About PA-140: the row of #36 in section 9 already lists FT-062, the refusal of a driver of category B, proved by the same API test that serves FT-030 (`RentalFlowTests.A_driver_with_category_B_cannot_rent`). Answered by PA-140. |
| T83 #35 | `web/src/app/registration/sign-up-form.ts` | After a sign-up with no answer, a new one answered 500 or 409 shows two notices together, both true. Read in the code, not run. |
| T83 #35 | `web/src/app/registration/sign-up-form.ts` | After a 500, a mistake of a field at the next press still says "Nothing was stored", which is false if the 500 came after the save. Read in the code, not run. |
| T85 #43 | `docs/business-use-cases.md` | UC-13, sign in, is still "Planned" in the table "Overview", though the sign-in exists since #32. |

| T88 #36 | `web/src/app/rental/unsure.ts` | The notice of doubt in `/rent` stays after the person saw the rental in My rentals. |
| T88 #36 | `web/src/app/rental/confirm.ts` | A 403 at the confirmation leaves the doubt on. |
| T88 #36 | `web/src/app/rental/confirm.ts` | "Nothing was charged." is shown beside the notice of doubt. |
| T88 #36 | `web/src/app/rental/confirm.spec.ts`, `web/src/app/shell/shell.spec.ts` | Fixtures written again that `rental/testing.ts` and `api/testing.ts` have. |
| T88 #36 | `docs/milestone-2/036-driver-rental/result.md` | It does not say that the characterization was not run. |
| T90 #38 | `web/e2e` | The folder has no type check, only lint. |
| T90 #38 | `MotorcycleRental/end-to-end.sh` | It repeats the wait for `/health/ready` of `smoke-test.sh` and the generation of a password of `init-env.sh`. |
| T91 #70 | `web/src/app/rental/available.ts` | When the last motorcycle of a page that is not the last one is rented, it leaves with no sentence. |
| T91 #70 | `web/src/app/rental/available.ts` | When the page 2 is gone and the page 1 is shown, nothing is said. |
| T91 #70 | `web/src/app/rental/available.ts` | "was just rented" is said also when the administrator removes or edits the motorcycle. |
| T91 #70 | `web/src/app/rental/available.ts` | The plans are not asked again: their dates grow old after midnight with the screen open. |
| T91 #70 | `web/src/app/rental/payment.ts` | A 404 or a 400 at a later question shows "Live updates stopped" with no end. |
| T91 #70 | `web/src/app/rental/available.ts` | Where the keyboard focus goes when the card that has it leaves. Looked at in the browser on 2027-01-02: to the page, and the next Tab to the button of the neighbouring card; nothing to change. |
| T91 #70 | `web/src/app/rental/available.ts` | When the page shown is gone and the last one is asked, the plans are not read again. |

## Causes of refusal

| Task | Refused for | Cause |
|---|---|---|
| T58 #282 | Two arrows of the drawing | V5 looks for names and not for arrows. |
| T59 #26 | Sources: a figure cited from a page that does not have it, and facts of the source code with no link | V5 asked that each link opens and was run so: a link that answers was taken for a source that says it. |
| T61 #84 | A blank screenshot as proof, a planned endpoint left out, requirements not met cited as if met, and a quality missed in part called addressed | The screenshot was saved and not opened; the script compared that identifiers and endpoints exist, and no state of a cited requirement. |
| T64 #28 | The test of the matrix passed with an API that refuses everybody | The expected status came from the API under test. |
| T66 #88 | Rows whose functional case answers other values than the row expects, two opposite results for a 500, a step the screen does not allow, expectations an issue cannot meet with its dependencies, and visible gaps not declared | The script proves that each sentence and amount is drawn in the state, and not that the data of the row agrees with them; the pointers were not read one by one. |
| T69 #67 | In the mode `outOfOrder`, a charge that came while the one that waited its minute was being sent again was not held; and no test saw a redirect being followed | The place of the held event was left only when all its attempts ended, and the test asked for the second charge after that. The unit test of the 302 has a network made for the test, which never follows one. |
| T71 #89 | Three lines of the failure and step tables: a read said to exist that no controller has, a failure at a step the event never reaches, and a refusal said to store nothing | The script compares names, steps and references, and not what each line states; that is read by a person against the code and the records. |
| T76 #323 | Two rows of the table of the tests did not name a case that the extended test now proves (FT-014, FT-073) | The script compares that each case has a test and each name exists; a test that gained a second case passes. Each test of the plan was then compared with its row, by script. |
| T80 #34 | "Try again" reading the same page had no test, and the page of the UI test cases did not count those of #34 among the automated ones | The test of "Try again" started on page 1, where the same page and the first are one; the sentence at the top of the page was not read when the rows were updated. |
| T83 #35 | The sign-up said "Nothing was stored" after a press that got no answer, when the next press found a mistake; and the row of the task said no open point with two criteria met in part | Each test looked at one press, so no test went from the notice of no answer to a second refusal; the row was written without comparing it with `result.md`. |
| T85 #43 | The table "Overview" of the business use cases still said UC-14 "Planned", against the count and the section; and the working rules and the plan said the script reads no `.env`, when `docker compose`, which it calls, loads it | The state was changed in the section and in the count and the other places that tell it were not searched; the sentence was written about the lines of the script and not about what it calls. |
| T89 #37 | The date field of the return erased what was typed with the keyboard, and a whole date typed gave another day, so the driver could not choose the date | The component tests and the browser script assigned the whole value of the field, and the plan had no scenario of typing. |
