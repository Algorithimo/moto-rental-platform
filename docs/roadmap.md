# Roadmap and development timeline

This page is the one-page view of where the project is going and what has actually happened. A visual version, an activity diagram with one swimlane per kind of work, is in [roadmap.html](roadmap.html) (open it locally in a browser; GitHub shows HTML files as source). The business processes of the product are drawn in [process.md](process.md).
The source of truth for scope and status is the [issue backlog](https://github.com/Algorithimo/moto-rental-platform/issues) and its [milestones](https://github.com/Algorithimo/moto-rental-platform/milestones); this page does not copy issue status.

The product scenario (an administrator registering motorcycles, drivers renting them) is portfolio fiction used to justify the backlog. What is built and linked here is real.

## Goal

Today the whole happy path runs only on one machine with Docker Compose: the Azure environment, where the API was published without the worker and the broker, is turned off since 2026-12-29 until Milestone 5. The plan ends when anyone can walk it through a public link:

1. The administrator signs in and registers a motorcycle.
2. The registration publishes an event; a consumer stores a notification for the cutoff year.
3. A driver signs up and sends the licence photo, kept in file storage.
4. The driver sees available motorcycles and plans and starts a rental.
5. On return, the system calculates the total with the early-return penalty or the extra-day charge.
6. The operator follows that rental end to end in the monitoring panel.

## Phases

Estimates are upper bounds from issue sizes (S up to 1h, M up to 2h, L up to 4h). No calendar dates are forecast.

| Phase | Milestone | Outcome | Issues | Estimate |
|---|---|---|---|---|
| 0 | [Reliable base](https://github.com/Algorithimo/moto-rental-platform/milestone/1) | Supported runtime, tests, CI, container image | #1 to #11, #58, #59, #64, #76 to #83, #129 to #131 | up to 49h |
| 1 | [Cloud](https://github.com/Algorithimo/moto-rental-platform/milestone/2) | API and database published on Azure by GitHub Actions; the outbox and the licence photo built and checked locally | #12 to #22, #24, #56, #57, #73, #132, #133, #138, #139, #158 to #165, #180, #181, #185, #188, #189, #192, #194, #195, #201, #203, #204, #206 to #212, #221, #228, #231, #232, #253 to #257, #262, #264, #266, #267, #268 (#253 and #254 left for after Milestone 2), #273 to #281 | up to 128h |
| 2 | [Full stack and differentiators](https://github.com/Algorithimo/moto-rental-platform/milestone/3) | OIDC login, Angular front end, OpenTelemetry; the Redis cache (#39) only if #312 does not meet the target | #26 to #29, #31 to #39, #41 to #43, #66, #67, #320, #68, #69, #70, #84 to #89, #282, #302, #303, #305, #312, #323, #327, #337, #344, #350 | up to 98h |
| 3 | [Infrastructure as code](https://github.com/Algorithimo/moto-rental-platform/milestone/4) | Terraform and local Kubernetes | #44 to #48 | up to 15h |
| 5 (before 4) | [Migration to Azure](https://github.com/Algorithimo/moto-rental-platform/milestone/6) | What was built locally published with Terraform and checked at the public URL | #23, #25, #30, #40, #166, #304, #308, #309 | up to 18h |
| 4 | [Wrap-up](https://github.com/Algorithimo/moto-rental-platform/milestone/5) | Demo walkthrough, README, résumé lines | #49 to #51 | up to 5h |

## Method

The project follows a reduced OpenUP roadmap. The artifacts of Conception (process model, business use cases, use case points, requirements, risk analysis, test plan) are written in Milestone 0 after the diagnosis of #1; the artifacts of Elaboration (architecture overview, system use cases, functional test cases, prototype, UI test cases) and the collaborations are written at the start of Milestone 2, before the screens. Milestones 0 and 1 are built before the end of Elaboration because the walking skeleton comes first; the deviation is recorded in `docs/scope.md` (#76).

## Order of work

The first cloud delivery put the API online with the minimum (walking skeleton), and every later issue shipped to that environment until 2026-12-29, when it was turned off. Since then an issue is checked on the local Compose stack, and the cloud part comes in phase 5, after phase 2 is tested and #48 is done, before the wrap-up.

```mermaid
flowchart LR
  subgraph P0[Phase 0: reliable base]
    I2["#2 ADRs"]
    I3["#3 Clean repo"] --> I4["#4 .NET 10"] --> I11["#11 Dockerfile"]
    I4 --> T["#5 to #8 Tests"] --> I9["#9 CI"]
  end
  subgraph P1[Phase 1: cloud]
    I2 --> I12["#12 ADR Azure"] --> I13["#13 Budget and teardown"] --> I14["#14 OIDC identity"]
    I11 --> I15["#15 Safe startup"]
    I14 --> I16["#16 API live"]
    I15 --> I16
    I16 --> I17["#17 Continuous deploy"] --> I18["#18 PostgreSQL"]
    I9 --> I17
    I17 --> SB["#21 and #22 Messaging and worker"]
    I17 --> I24["#24 Blob storage"]
  end
  subgraph P2[Phase 2: full stack]
    I17 --> AUTH["#26 to #29 OIDC"]
    I17 --> WEB["#31 to #38 Angular"]
    I18 --> I312["#312 Index and simpler total"] -.-> I39["#39 Redis, deferred"]
    I17 --> OTEL["#41 to #43 OpenTelemetry"]
  end
  P2 --> P3[Phase 3: IaC] --> P5[Phase 5: migration to Azure] --> P4[Phase 4: wrap-up]
  classDef critical stroke-width:3px;
  class I2,I3,I4,I11,I12,I13,I14,I15,I16 critical;
```

Critical path to the first public URL (thick border): #3, #4, #11, #15 and #2, #12, #13, #14, both meeting at #16.

## Timeline

Dated entries of what was actually done, oldest first. Add an entry when a milestone closes or a decision changes the plan.

| Date | Event |
|---|---|
| 2026-12-19 | Repository created as a standalone project with the existing API history. Code read against the happy path; backlog of 51 issues in 5 milestones created. |
| 2026-12-19 | As-is business processes drawn in BPMN ([process.md](process.md)). Two divergences had no issue: #56 (transactional outbox) and #57 (licence photo required to rent) added to Milestone 1. Backlog: 53 issues. |
| 2026-12-19 | Working rules extended (context before a decision, defects with bisect, working in a loop). Issues #58 (architecture tests) and #59 (client agent) added to Milestone 0. Backlog: 55 issues. |
| 2026-12-20 | Code read for race conditions: rental creation and return are not protected against concurrent requests. Issue #64 added to Milestone 0. Backlog: 56 issues. |
| 2026-12-20 | Story added to Milestone 2: payment confirmed by webhook from a simulated provider (idempotent processing) and live updates on screen by WebSocket. Issues #66, #67, #68, #69, #70. Backlog: 61 issues. |
| 2026-12-21 | Issue #73 added to Milestone 1: idempotency key, so a repeated request receives the same response as the first. Backlog: 62 issues. |
| 2026-12-22 | Method adopted: a reduced OpenUP roadmap with a development process and a test process in parallel, each artifact derived from the previous approved one, and a go or no-go at the end of each phase. Conception artifacts added to Milestone 0 (#76 to #83) and Elaboration artifacts to the start of Milestone 2 (#84 to #89). Backlog: 76 issues. |
| 2026-12-22 | Conception written (#1, #76 to #83): diagnosis of the code, scope of the method, business process model, business use cases, use case points, requirements, risk analysis and test plan, with a script that checks identifiers and counts. |
| 2026-12-22 | LCO gate: go. The owner set a response-time target of 100 ms (NFR-16). |
| 2026-12-22 | First exploratory session of the client agent (#59): it walked steps 1 to 5 as a stranger and reported 14 findings. Nine belong to issues that existed; five issues were created from the others: #129, #130 and #131 (defects of the rules, Milestone 0) and #132 and #133 (error answers and the document of the API, Milestone 1). Backlog: 81 issues in the roadmap. |
| 2026-12-22 | Milestone 0 closed: its 25 issues are done. At the review the owner approved the risks rated again (RK-06 and RK-07 from high to medium, RK-26 closed) and two issues for Milestone 1: #138 (response time against the target of 100 ms) and #139 (request values that can forge log lines). Backlog: 83 issues in the roadmap. |
| 2026-12-24 | Architecture reviewed on `main` at a025e66: 14 hypotheses reproduced with a temporary test, 12 confirmed and 2 in part. Nine issues added to Milestone 1 (#158 to #166), labels `priority-1` to `priority-3` applied to its open issues, and its order of work set by priority: #158, #159, #160, #161, #162; then #163, #132, #164, #24, #23, #56; then #165, #166, #57, #73, #138, #133, #25. Diagrams of the layers, the deployment and the identities in [architecture-review.md](architecture-review.md). Backlog: 92 issues in the roadmap. |
| 2026-12-26 | Owner's decision: what creates resources on Azure in Milestone 1 (#24 licence photo in Blob Storage, #23 Service Bus and the worker, #166 alerts) and #57, which depends on #24, waits until the sign-in of Milestone 2 (#26 to #30) is done; #56 is in `main` and stays open until #23 publishes the worker. Two issues created from open points of the work, in Milestone 1: #180 (the day of the business does not depend on the clock of the machine) and #181 (four generic refusals rewritten). Order of work now: #73, #180, #181, #138, #133, then Milestone 2 from the sign-in, then back to #24, #23, #166, #57 and #25. Backlog: 94 issues. |
| 2026-12-26 | Issue #185 added to Milestone 1 by decision of the owner: a birth date sent with an hour on the 18th birthday is refused by the entity, a defect found by the review of #180. It goes after #181. Backlog: 95 issues. |
| 2026-12-26 | Issues #188 and #189 added to Milestone 1 by decision of the owner, both defects found by reviews and reproduced on `main`: a change of plate passes when a rental of the motorcycle is created at the same moment (BR-05, from the review of #181), and the return of a rental answers the date with the hour sent while the later read answers the day (from #185). They go after #138 and before #133. Backlog: 97 issues. |
| 2026-12-26 | Issue #192 added to Milestone 1 by decision of the owner: the creation of a rental answers above the target of 100 ms, shown by the first measurement of #138. It goes after #188 and before #133. The acceptance criteria of #188 were corrected with the owner: changing the plate and then renting is a valid order. Backlog: 98 issues. |
| 2026-12-26 | Issues #194 and #195 added to Milestone 1 by decision of the owner, from the comment of a reader of the post about the architecture: tell how long the oldest event has been waiting in the outbox, and record how the outbox behaves under a small load before any change such as change data capture, which stays put off. They go after #192 and before #133. Backlog: 100 issues. |
| 2026-12-27 | Issue #201 added to Milestone 1 by decision of the owner, after an audit of the closed issues with code found that the planning skill was never invoked by an agent: a planner agent carries the skill, and the form of a plan is checked by script, in the pipeline too. Backlog: 101 issues. |
| 2026-12-27 | Issue #203 added to Milestone 1 by decision of the owner: the planner gets the rules the blind runs asked for, runs on Opus and writes the text of a new issue, and an issue is created without a stop. Backlog: 102 issues. |
| 2026-12-27 | Issue #204 added to Milestone 1, asked for by the owner: checks that refuse a secret, a careless file or a vulnerable package, and a ruleset on `main`. Backlog: 103 issues. |
| 2026-12-27 | Issues #206 to #212 added to Milestone 1 with the approval of the owner, from the security audit of its code: a return dated in the past (#206, `priority-1`), lists with no page (#207), digits that are not 0 to 9 (#208), health addresses outside the limit (#209), what a request writes to the log (#210), an event lost while the database is out (#211) and a field converted several times (#212). Order: #206, #209, #210, #207, #208, #211, #212; #210 is priority-3 and goes before two of priority-2 because it changes the same start code as #209. Backlog: 110 issues. |
| 2026-12-27 | #208 closed before #207, #210 and #211: it shares no code with them. |
| 2026-12-27 | Issue #221 added to Milestone 1 by decision of the owner, and done first: `CLAUDE.md` keeps what every task needs and the rest goes to three guides by area, because the whole page is paid for at each step of each agent. Backlog: 111 issues. |
| 2026-12-28 | #212 closed before #207 and #211: the two come before it in the order and are still open, and #212 does not depend on them. |
| 2026-12-28 | #206 and #207 closed together, after #208 to #212, the last two of the audit: the check of #206 at the public URL needed a rental created two days before. |
| 2026-12-28 | Issue #228 added to Milestone 1: a property of a request with no setter would answer 500, introduced by #212 and seen by its review (PA-53); no request of the platform has one. Backlog: 112 issues. |
| 2026-12-28 | #228 closed before #204: #204 comes before it in the order and is still open, and #228 does not depend on it. |
| 2026-12-28 | Issues #231 and #232 added to Milestone 1: an integration test of the notifications that passes or fails depending on the folder of the checkout (#231), and a CORS preflight that the limit of requests does not count (#232, noted in #210 and in RK-12). Order: after #228 and before #25, #231 and then #232, which is to be done before #31. Backlog: 114 issues. |
| 2026-12-28 | #232 closed before #204: #204 comes before it in the order and is still open, and #232 does not depend on it. |
| 2026-12-28 | #204 closed: a pull request is refused when it brings a secret, a careless file or a vulnerable package, and `main` takes a change only by a pull request with the six checks green and up to date. |
| 2026-12-28 | Issues #253 to #256 added to Milestone 1: RabbitMQ 4 and version 7 of its client (#253), the major versions of the packages that Dependabot proposes (#254), the reading of one driver or motorcycle that still loaded every rental (#255) and what still escapes the limit of requests and the bound of the log (#256). #255 closed. Backlog: 118 issues. |
| 2026-12-28 | Issue #257, a return on the first day charged nothing on the plans with no penalty, added to Milestone 1 by decision of the owner and closed: at least one day is charged. Backlog: 119 issues. |
| 2026-12-28 | Issue #262, found while the suite ran beside another copy and another program, added to Milestone 1 and closed: the tests of the real web server no longer listen on port 5000. By decision of the owner of this day, #253 and #254 are left for after Milestone 2. Backlog: 120 issues. |
| 2026-12-28 | The review of Milestone 1 as a whole, at `8a04891`, found seven statements that the pages no longer keep; issue #264 was added to Milestone 1 and closed with them corrected. Backlog: 121 issues. |
| 2026-12-29 | Issues #266, #267 and #268 added to Milestone 1: a return dated after the expected end of the rental is accepted with no bound (#266, from the security audit that closes the milestone, at `2d79269`, and decided by the owner), the ports of the local Compose stack are published on every address of the machine (#267) and expired idempotency keys and sent outbox events are never removed (#268). Backlog: 124 issues. |
| 2026-12-29 | Issue #268 closed: expired idempotency keys and sent outbox events are removed after a time. |
| 2026-12-29 | Issue #267 closed: the ports of the local Compose stack are published on the machine itself only. |
| 2026-12-29 | Issue #273, the record of the end of Milestone 1 (review, tests per requirement and risks), added to Milestone 1 and closed. The decision to close the milestone and to start Milestone 2 is the owner's and is pending. Backlog: 125 issues, before #274 to #282. |
| 2026-12-29 | Issues #274 to #282 added, from the record of the end of Milestone 1: #274 to #281 in Milestone 1, in the order #274, then #275, #276 and #277, then #278 and #279, then #280, then #281; #282, the threat model, the first of Milestone 2, before #26. Backlog: 134 issues. |
| 2026-12-29 | Issue #274 closed: text files are LF, and a small edit shows as a small diff. |
| 2026-12-29 | Issue #276 closed: every pull request runs the checkers and their tests and compares what it changes in the roadmap with GitHub; the whole roadmap is compared each Monday. |
| 2026-12-29 | Issue #275 closed: a plate in small letters or with spaces is accepted on both paths. |
| 2026-12-29 | Issue #279 closed: the pipeline fails on a package with a known vulnerability, also one brought by another. |
| 2026-12-29 | Issue #278 closed: the members of the interfaces that nothing called are removed. |
| 2026-12-29 | Issue #277 closed: the characterization of the API runs on containers of its own and leaves the development database alone. |
| 2026-12-29 | Issue #280 closed: the three services answer and log their expected refusals in one place. |
| 2026-12-29 | Issue #281 closed: the pages outside the folders of the issues say what the code does, the guide of the API runs request by request, and the handover to Milestone 2 is written. |
| 2026-12-29 | Issues #302 to #305 added, from the threat model (#282). #302, #303 and #304 are for three open weaknesses of the risk register that no open issue had: the tools and base images not audited (#302) and the return registered before its day (#303) in Milestone 2, and the daily cap of the log (#304) in Milestone 1, after #166. #305, in Milestone 2, asks the owner to accept or treat three limits that the register names and that had no acceptance of his. Backlog: 138 issues. |
| 2026-12-29 | Issue #282 closed: the threat model of the system is in the repository ([threat-model.md](threat-model.md)). |
| 2026-12-29 | The owner approved Milestone 1, confirmed the decisions taken under the standing instruction up to it and ordered Milestone 2 to start. |
| 2026-12-29 | By decisions of the owner, the Azure environment is turned off and nothing is deleted (D178), a behaviour is checked on the local Compose stack until the migration (D179), and a Milestone 5, Migration to Azure, is added after Milestone 2 is tested and #48 is done, before Milestone 4 (D180). #23, #25, #166 and #304 moved to it from Milestone 1 and #30 and #40 from Milestone 2; issues #308 and #309 created in it. Backlog: 140 issues. |
| 2026-12-29 | Issue #26 closed: ADR 0003 names Keycloak as the local identity provider and puts the role in the claim `roles` of the token; the published provider is left to #30 (D181). |
| 2026-12-29 | The lists of motorcycles were measured before the cache ([measurement](milestone-2/039-redis-cache/measurement.md)). By decisions of the owner, #39 (Redis) is deferred until the target of 100 ms is missed even after an index and a simpler total (D184), issue #312 is created for those two and takes the place of #39, after #38 and before #41, and Milestone 3 is no longer optional, because the migration to Azure depends on it (D185). Backlog: 141 issues. |
| 2026-12-29 | Issue #27 closed: Keycloak runs in the local Compose stack with a test administrator and a test driver, and a command gives a token with the role of each. The API does not read it yet (#28). |
| 2026-12-29 | Issue #84 closed: the architecture overview is in [architecture.md](architecture.md), compared with the code by a script. Approved by the owner on 2026-12-30. |
| 2026-12-29 | Issue #85 closed: the system use cases are in [system-use-cases.md](system-use-cases.md), 19 of them, compared with their sources by a script. Approved by the owner on 2026-12-30. |
| 2026-12-29 | Issue #86 closed: the functional test cases are in [functional-test-cases.md](functional-test-cases.md), 118 of them, one for each flow, each with its test, what the test leaves out or the issue that builds it. A script compares them with their sources. Approved by the owner on 2026-12-30. |
| 2026-12-29 | Issue #87 closed: the prototype of the screens is in [prototype/](prototype/README.md), 13 screens and 104 states with fake data, opened by a double click and compared by a script with its README, the system use cases and the code. The owner approved it on 2026-12-29: the driver sees no identifier, the platform asks for the charge, the screens are in English, a rental brings the model and the plate (#36) and a photo in JPEG is accepted (#24). |
| 2026-12-29 | Issue #88 closed: the UI test cases are in [ui-test-cases.md](ui-test-cases.md), 106 of them, one for each state of the prototype and one for the menu of each role, each with the issue that writes its test. A script compares them with their sources. Approved by the owner on 2026-12-30. |
| 2026-12-29 | Issue #320 created in Milestone 2, between #67 and #68: the platform asks the payment provider for the charge when it registers a return (PA-93), which no issue built. Backlog: 142 issues. |
| 2026-12-29 | Issue #28 closed: the API believes only a token of the identity provider, is closed by default, and each endpoint says which role may call it. Which driver owns which record is #29. |
| 2026-12-30 | Issue #66 closed: [ADR 0012](adr/0012-payment-events-and-live-updates.md) decides the contract of the simulated payment, the states of a payment and the live channel (SignalR). Nothing of it is built. |
| 2026-12-30 | Issue #29 closed: a driver is the person who signed in, reaches only what is theirs, and the record of another answers as one that does not exist. |
| 2026-12-30 | The owner approved the architecture overview, the system use cases, the functional and the UI test cases (#84, #85, #86, #88). Issue #323 created in Milestone 2 by his answer to PA-95: the tests that are missing of what the API already does. It is placed after #88 and before #31, and so before #320 and #312, which change the return and the list of motorcycles. Backlog: 143 issues. |
| 2026-12-30 | Issue #67 closed: a payment provider simulator takes a charge and sends a signed event, again while nobody acknowledges it. The platform does not ask it for a charge (#320) nor receives its events (#68) yet. |
| 2026-12-30 | Issue #327 added to Milestone 2: the API sends no standard security response headers, a low-severity hardening gap found by a review of the Milestone 1 surface. It depends on no other and is placed after #43 and before the deferred #39. Backlog: 144 issues. |
| 2026-12-30 | Issue #327 closed: every answer says `nosniff`, and the page of Swagger sends an anti-framing header and a `Content-Security-Policy`. Checked in a browser, sign-in by Keycloak included, with no violation of the policy. |
| 2026-12-30 | Issue #89 closed: the collaborations specification is in [collaborations.md](collaborations.md): the ports, seven collaborations with the order of their calls, the states of a rental and of a payment, and what each caller does with each answer. A script compares it with its sources. The owner approved it on 2026-12-30 and, in the same answer, gave the go of the gate LCA. |
| 2026-12-30 | Issue #24 closed: the licence photo is accepted as PNG, BMP or JPEG by its content, kept in an emulator of Blob Storage in the local stack, takes the place of the one before and is read back by the driver and the administrator. The storage in the cloud is of #308. |
| 2026-12-30 | Issue #31 closed: the front end exists, an Angular 21 application in `web/`, served by a container of the local stack at `http://localhost:4200`, whose one page says whether the API answers. The API accepts that origin and no other, and the pipeline runs its lint, tests and build. |
| 2026-12-30 | Issue #57 closed: a driver rents only after sending the photo of the licence, the rule the owner confirmed on 2026-12-29, and every answer with a driver says whether it was received (`cnhImageReceived`). |
| 2026-12-30 | Issue #303 closed: the owner kept the rule of a return (D245). The driver confirms it, one registered before its day charges the amount of the declared day, and the limit of RK-32 is accepted. No code changed and no issue was created. |
| 2026-12-30 | Issue #32 closed: a person signs in and out in the front end, through Keycloak, and sees the areas of their role and not the ones of the other. The access token is kept in the memory of the page and renewed when the API answers 401. The screens of the areas are of #33 to #37. |
| 2026-12-30 | Issue #323 closed: every flow the API already has is proved by a test or, for what happens at the identity provider, by a script. No production code changed. |
| 2026-12-30 | Issue #337 created in Milestone 2: find why a test of the event queue with a silent database fails now and then, and correct the cause. It failed once in the pipeline, in the pull request of #323. It is placed after #32 and before #33. Backlog: 145 issues. |
| 2026-12-30 | Issue #320 closed: the charge of a return is stored with it, and the worker asks the payment simulator for it until it is accepted or refused for good. The administrator sees how the charges are at `/health/charges`. The confirmation of the payment is of #68. |
| 2026-12-30 | Issue #33 closed: the administrator sees the fleet, in pages and searched by part of the plate, and registers a motorcycle in the front end, with the refusals of the API shown in their places. Who has an expired access and a provider that does not answer is put out of the page. |
| 2026-12-30 | Issue #68 closed: the API receives the signed event of the payment simulator, refuses one that is not of it, and marks the rental as paid once, however many times the event comes. The rental says how its payment is (`paymentStatus`). Showing it on the screen with no reload is of #69 and #70. |
| 2026-12-30 | Issue #34 closed: the administrator sees the notifications in the front end, newest first and in pages. A new one appears when the page is refreshed; appearing by itself is of #69 and #70. |
| 2027-01-01 | Issue #41 closed: the API and the worker send traces and metrics to a dashboard of the local stack, where the creation of a rental is one trace with its request and its commands of SQL. The identifier of the trace is in the answer, in each line of the log of the request and in a refusal. The trace through the messages is of #42, and the page that explains how to follow a rental, of #43. |
| 2027-01-01 | Issue #344 created in Milestone 2 and closed: "Build and test" refuses a warning of the build and C# code out of format; the rules are in `MotorcycleRental/.editorconfig`. Backlog: 146 issues. |
| 2027-01-01 | Issue #35 closed: the driver signs up, sends the photo of the licence with the part already sent, and sees their registration in the front end, with the refusals of the API shown in their places. Choosing a motorcycle and renting is of #36. |
| 2027-01-01 | Issue #42 closed: the registration of a motorcycle is one trace, from the request to the insert of its notification, through the outbox and RabbitMQ, and the log of the worker has the identifier the client was answered. The page that explains how to follow a rental is of #43. |
| 2027-01-01 | Issue #43 closed: a script finds the traces of a rental or of a motorcycle by its id in the logs of the local stack, a page says how to follow one and which are the basic metrics, and `/health/charges` counts the charges accepted and never confirmed. |
| 2027-01-01 | Issue #337 closed: the test of the event queue that failed now and then took the row of an event for the end of the work of the consumer; it now waits for that end, and a wait that expires says what it saw. The consumer did not change. |
| 2027-01-01 | Issue #350 created in Milestone 2 and closed: a failed attempt to send an event is no longer in the trace of the registration, and each request for a charge is a trace of its own, found by the id of the rental; decided by the owner about PA-141 and PA-142. Backlog: 147 issues. |
| 2027-01-01 | Issue #36 closed: the driver chooses a plan and a free motorcycle, sees the dates and the total before confirming, rents and sees their rentals in the front end. A repeat after a lost answer does not rent twice. The screen of the return is #37. |
| 2027-01-01 | Issue #37 closed: the driver sees what a return would cost, with the days used, the penalty or the extra days, confirms it and sees the rental completed. A return with no known end is tried again with the same key. |
| 2027-01-02 | Issue #38 closed: the pipeline follows steps 1 to 5 of the happy path in a real browser, against a new local stack, and keeps the traces and the screenshots when a step fails. |
| 2027-01-02 | Step 1 of #70 built: the screens of the payment, of the free motorcycles and of the notifications read the state again every 5 s, with no live channel. The issue stays open for step 2, with the channel of #69. |
| 2027-01-02 | Issue #69 closed: the API tells who is connected, over WebSocket, that their payment was confirmed or refused, that a motorcycle was rented or returned and that there is a new notification. No screen listens to it yet: that is step 2 of #70. |
| 2025-08 | Original API written as a back-end coding challenge: .NET 9, PostgreSQL, RabbitMQ, Docker Compose for dependencies. |
