# Milestones of the method

Each phase of the method ends in a gate decided by the repository owner: go, or no-go with what must change. This page records each decision and what it was based on. Nothing is written here before it happens.

How the phases relate to the GitHub milestones is in [scope.md](scope.md).

## Standing instruction

On 2026-12-22 the owner told the assistant to proceed with the recommended option of each artifact without waiting for an approval of each one. Artifacts written under it are marked "accepted under instruction" and are confirmed or rejected together at the gate of their phase. The decisions taken inside them are listed below as they are taken.

## LCO: end of Conception

Decision: **go**, given by the owner on 2026-12-22, with decisions D1 to D19 confirmed.

Answers of the owner to the points raised at the gate:

| Point | Answer |
|---|---|
| The public API is open and keeps files in a temporary folder between the first public URL (#16) and the issues of authentication and file storage | Accepted for that interval; the README says so while it lasts |
| Two registrations of one plate at the same moment | The owner agreed to add it to #64. On opening the issue, its acceptance criteria already cover it; the finding was a misreading by the assistant and #64 was not changed |
| Plans of 30, 45 and 50 days have no early-return penalty | #5 fixes it as the rule, by test |
| No separate contract test of the API | Kept; decided again in #84. Answered on 2026-12-29: kept (D189) |
| No response-time target | **Changed by the owner: the target is 100 ms.** Recorded as NFR-16 and RK-27 (versions 1.1) |
| End to end in one browser engine | Decided in #88 on 2026-12-29: one engine (D204) |

What the phase established: 15 business use cases (5 exist in the code, 5 partly, 5 planned), 34 functional, 16 non-functional and 5 data requirements, a functional size of 128.6 use case points (an estimate), 27 risks of which 17 high, and a test plan ordered by those risks. No automated test exists yet and nothing was run except the build.

| Artifact | Version | State |
|---|---|---|
| [Scope of the method](scope.md) | 1.0 | Accepted under instruction on 2026-12-22 |
| [Business process model](process.md) | 1.0 | Accepted under instruction on 2026-12-22: 4 actors, 4 processes, 22 business rules, 10 divergences |
| [Business use cases](business-use-cases.md) | 1.0 | Accepted under instruction on 2026-12-22: 15 use cases (5 exist, 5 partial, 5 planned), 40 steps, 26 exceptions |
| [Use case points](use-case-points.md) | 1.0 | Accepted under instruction on 2026-12-22: 128.6 points, an estimate (UAW 11, UUCW 130, TCF 0.96, ECF 0.95) |
| [Requirements specification](requirements-specification.md) | 1.0 | Accepted under instruction on 2026-12-22: 34 functional (11 met, 6 partial, 17 planned), 15 non-functional, 5 data; version 1.1 after the gate adds NFR-16 |
| [Risk analysis](risk-analysis.md) | 1.0 | Accepted under instruction on 2026-12-22: 26 risks (16 high, 9 medium, 1 low); version 1.1 after the gate adds RK-27 |
| [Test plan](test-plan.md) | 1.0 | Accepted under instruction on 2026-12-22: 4 levels, 4 non-functional kinds, tests planned for the 16 high risks, the quality gate; version 1.1 after the gate adds the response-time target |
| Technical and commercial proposal | – | Not applicable: no external client (decision D2) |

## LCA: end of Elaboration

Decision: **go**, given by the owner on 2026-12-30.

The go was asked by message, in the same question that asked for the approval of the [collaborations](collaborations.md) (#89); the question and the answer are in the [evidence of #89](milestone-2/089-collaborations/evidence/17-v12-approval.md). Whether he opened the prototype, or saw only the images, is still not known (PA-90 of the [progress page](milestone-2/roadmap-andamento.md)). The question listed no decision taken under the standing instruction, so this go confirms none: those confirmed in another record stay confirmed, and the others are still to be confirmed.

| Artifact | Version | State |
|---|---|---|
| [Architecture overview](architecture.md) | 1.2 | Written on 2026-12-29 (#84); approved by the owner on 2026-12-30, with the other three. He answered a summary of the points left open, which was read back to him; #29 changed the page after it (1.3) |
| [System use cases](system-use-cases.md) | 1.1 | Written on 2026-12-29 (#85); approved by the owner on 2026-12-30, with the other three. He answered a summary of the points left open, which was read back to him; #29 changed the page after it (1.2) |
| [Functional test cases](functional-test-cases.md) | 1.1 | Written on 2026-12-29 (#86); approved by the owner on 2026-12-30, with the other three. He answered a summary of the points left open, which was read back to him; #29 changed the page after it (1.2) |
| [Prototype of the screens](prototype/README.md) | 1.0 | Approved by the owner on 2026-12-29 (#87), after seeing images of it and receiving the file to open; his answers are in PA-92, PA-93, PA-98 and PA-99 of the [progress page](milestone-2/roadmap-andamento.md). Kept on 2026-12-30 |
| [UI test cases](ui-test-cases.md) | 1.0 | Written on 2026-12-29 (#88); approved by the owner on 2026-12-30, with the other three. He answered a summary of the points left open, which was read back to him; #29 changed the page after it (1.1) |

## IOC: end of Construction

Decision: **pending**.

| Artifact | Version | State |
|---|---|---|
| [Collaborations](collaborations.md) | 1.0 | Written on 2026-12-30 (#89); approved by the owner on 2026-12-30, after a summary with the seven sequence drawings and images of the nine drawings; he was told that three small corrections of text would follow; #24 changed COL-03 and the port of the storage after it (1.1) |

### To evaluate before a beta version

Asked by the owner on 2026-12-23, in #18: before a beta version is launched, the security of the path to the database is evaluated. It is RK-29 in the [risk analysis](risk-analysis.md). What is known today:

- The firewall rule of the server admits every address of Azure, the subscriptions of other customers included. What protects the data is the sign-in: tokens of Microsoft Entra only, the certificate of the server verified. The alternative is a private network, which brings a fixed charge (ADR 0002).
- The migration job carries the identity of the pipeline, which is the administrator of the database and also holds Contributor on the resource group. An identity of its own, with the database and nothing else, would be narrower. Done by #162 on 2026-12-24: the job signs in as `id-moto-rental-migrate`, the only administrator, with no role on the resource group.
- The administrator of the server owns the tables. A role that owns the schema and is not the administrator of the server would be narrower. Done by #162: the tables belong to `migrations_owner`, a role that cannot sign in.
- The registry keeps the image of the migrator of every commit; whoever can start the job chooses which one runs.

## Review of Milestone 0 (2026-12-22)

Not a gate of the method: the stop at the end of a GitHub milestone. Shown to the owner and answered on the same day.

| Subject | Outcome |
|---|---|
| Delivered | The 25 issues of the milestone are closed; the suite has 107 unit and 36 integration tests, green in the pipeline |
| Requirements | 17 met, 4 partial, 13 planned ([requirements specification](requirements-specification.md)) |
| Risks | Rated again with the owner's approval: RK-06 and RK-07 from high to medium, RK-26 closed, RK-22 and RK-28 kept ([risk analysis](risk-analysis.md) v1.3) |
| Issues created | #138 (response time against the target of 100 ms) and #139 (log forging alerts of the code analysis), both in Milestone 1. A third proposal, a health check that looks at the database and the broker, was not created: #15 already asks for a readiness check with the database; adding the broker to it is a question for the start of Milestone 1 |
| Dependabot | Two major versions closed with the reason written (PostgreSQL 16 to 19, EF Core tools 10 to 11); the others merged one at a time, each updated to `main` and with its checks green; one was closed by Dependabot as superseded, and one was merged after Dependabot rebased it over a conflict |
| Left with the owner | Protection of the `main` branch (a setting of the repository); a second session of the client agent after the three fixes (needs the owner's credential); decisions D20 to D47, to confirm at the LCA gate |

## Start of Milestone 1 (2026-12-22)

The stop at the start of a GitHub milestone. The owner answered "go" with the recommended options.

| Subject | Choice |
|---|---|
| Practices | The one named in each of the 21 issues is kept. The alternative weighed for the infrastructure issues (#13, #14, #16, #18), a smoke test after the deploy in place of the infrastructure testing pyramid, was not taken |
| Order | First what needs no cloud account (#139, #15, #21, #22), with the decision record of #12 in parallel |
| #15 | Its readiness check also looks at the broker, not only at the database; the issue was edited |
| Stops inside the milestone | The choice of services and their cost in #12; before any resource is created from #13 on. The account and the login of the cloud stay with the owner |

## Review of Milestone 1 (2026-12-29)

Note of 2026-12-29, added by #281: the section is as it was written. What followed: #274 to #281 were done, and the suite is at 598 unit and 540 integration tests.

Not a gate of the method: the stop at the end of a GitHub milestone. Not all the work that could be done before the sign-in is done: #274 to #281, created on 2026-12-29, are open in the milestone and do not wait for it. **Closing the milestone and starting Milestone 2 is a decision of the owner, and it is pending.**

Note of 2026-12-29, added by #282: the owner approved Milestone 1 on that day, confirmed the decisions listed under "Confirmed by the owner" in the [progress page](milestone-1/roadmap-andamento.md), D148 among them, and ordered Milestone 2 to start. The open points (PA) were not confirmed.

| Subject | Outcome |
|---|---|
| Delivered | 54 issues closed, listed below; this record (#273) closes with its own pull request; 16 are open |
| Tests at the start | 107 unit and 36 integration, at the review of Milestone 0 |
| Tests at the end | 548 unit and 524 integration, 0 failures, on the branch of #273 (2026-12-29) |
| Risks | Rated again, with the reason of each ([risk analysis](risk-analysis.md), section 6, version 1.29); to be confirmed by the owner (D148) |
| Exploratory session of the client agent | **Not repeated** before this close, although the test plan of RK-28 and the testing guide ask for it: it needs the credential of the owner |

### Delivered, issue by issue

| Issue | Delivered |
|---|---|
| #12 | ADR-0002: Azure services and monthly cost |
| #13 | Azure bootstrap: resource group, budget alert and teardown command |
| #14 | GitHub to Azure federated identity (OIDC), no stored keys |
| #15 | Environment-safe startup: per-environment config, no credentials in repo |
| #16 | First deploy: API live with health endpoint and Swagger on a public URL |
| #17 | Continuous deploy on merge to main with a smoke test |
| #18 | Managed PostgreSQL with migrations applied by the pipeline |
| #19 | Expose available motorcycles and rental plans endpoints |
| #20 | Expose a notifications query endpoint |
| #21 | Messaging abstraction: transport-agnostic consumer and configurable cutoff year |
| #22 | Move the consumer to its own worker process |
| #73 | Idempotency key on the endpoints that create or settle a rental |
| #132 | One error shape, with messages a customer can act on |
| #133 | Describe the API in its OpenAPI document |
| #138 | Measure response time against the 100 ms target |
| #139 | Stop request values from forging log lines |
| #158 | Name the licence photo on the server, never from the file name sent |
| #159 | CORS: no origin allowed by default, the list comes from a setting |
| #160 | Retry only what can succeed, and give an event one id for all its attempts |
| #161 | Limit the rate and the size of requests at the public URL |
| #162 | Give the migration job its own identity, with no role on the resource group |
| #163 | Application results carry the kind of error, not only its text |
| #164 | Move the rules that sit outside the domain back into it |
| #165 | Put the worker under the architecture tests |
| #180 | The day of the business does not depend on the clock of the machine |
| #181 | Refusals that say what the customer can do, in place of four generic sentences |
| #185 | A birth date sent with an hour on the 18th birthday is refused by the entity |
| #188 | A change of plate passes when a rental of the motorcycle is created at the same moment |
| #189 | The return of a rental answers the date with the hour sent, and the later read answers the day |
| #192 | The creation of a rental answers above the target of 100 ms |
| #194 | Tell how long the oldest event has been waiting in the outbox |
| #195 | Record how the outbox behaves under a small load, as the number to compare a change against |
| #201 | Plan each issue with a planner agent, and check the form of the plan by script |
| #203 | Give the planner the rules the blind runs asked for, run it on Opus and let it write new issues |
| #204 | Refuse a pull request with a secret, a careless file or a vulnerable package, and let nothing into main without green checks |
| #206 | Refuse a return dated before the day it is registered |
| #207 | Page the lists of motorcycles, available motorcycles and rentals of a driver |
| #208 | Accept only the digits 0 to 9 in a company number and in a licence number |
| #209 | Limit the health addresses that ask the database and the broker |
| #210 | Bound what each request can write to the log |
| #211 | Keep an event in the queue while the database is out for a moment |
| #212 | Convert each field of a request body once |
| #221 | Split CLAUDE.md: what every task needs stays, the rest goes to guides by area |
| #228 | A read-only property of a request must not make the API answer 500 |
| #231 | An integration test of the notifications passes or fails depending on the folder of the checkout |
| #232 | Count a CORS preflight against the limit of requests |
| #255 | Read a driver or a motorcycle by its id without loading every rental it ever had |
| #256 | Close what still escapes the limit of requests and the bound of the log |
| #257 | Charge at least one day when a motorcycle is returned on the first day of the rental |
| #262 | Run the integration suite with port 5000 taken, and twice at the same time on one machine |
| #264 | Correct seven statements that Milestone 1 left false in the README, the process model and the risk register |
| #266 | Refuse a return dated after the expected end of the plan, unless that day is today |
| #267 | Publish the ports of the local Compose stack on the machine itself only |
| #268 | Remove expired idempotency keys and sent outbox events after a time |

### Still open

| Issue | What | Waits for |
|---|---|---|
| #23 | Service Bus and the published worker | Until the sign-in of Milestone 2 |
| #24 | Licence photo in Blob storage | Until the sign-in of Milestone 2 |
| #25 | README of phase 1 | Until the sign-in of Milestone 2 |
| #56 | Outbox: the code is in `main`; open for the check at the public URL, which needs the worker of #23 | Until the sign-in of Milestone 2 |
| #57 | Licence photo required to rent | Until the sign-in of Milestone 2 |
| #166 | Alerts when the API stops or a deploy fails | Until the sign-in of Milestone 2 |
| #253 | RabbitMQ 4 and version 7 of its client | After Milestone 2 |
| #254 | Major versions of the packages | After Milestone 2 |
| #274 | Line endings normalized, so that a small edit shows as a small diff | #273 merged and no other pull request open |
| #275 | A plate in lower case is refused at registration and accepted at the change of plate (to confirm: both paths accept it) | Nothing |
| #276 | The checkers run in the pipeline, and the roadmap is checked against GitHub (done on 2026-12-29) | #273 merged |
| #277 | Containers of its own for the characterization | Nothing |
| #278 | Members of interfaces that nobody calls removed | Nothing; easier after #277 |
| #279 | The pipeline fails on a vulnerable package, also a transitive one (decided by the owner on 2026-12-29) | #276 |
| #280 | Expected refusals of a use case answered and logged in one place | #278 |
| #281 | Pages that no longer match the code brought up to date | #273 and the others of this group that change pages or answers |

Added on 2026-12-29, after this review: #23, #25 and #166 were moved to Milestone 5 (D180).

### Tests of each requirement delivered

#56 is open and its code is in `main`, so it is traced here too. Classes of `MotorcycleRental/tests/`; every one of them ran and passed in the run of 2026-12-29 ([proof](milestone-1/273-milestone-1-end/evidence/05-checks.txt)). A requirement with no test says so.

| Requirement | Issues | Tests | Result |
|---|---|---|---|
| FR-01 | #132, #212, #228 | CreateMotorcycleRequestValidatorTests, MotorcycleRegistrationTests, RequestMistakeTests, RequestBodyFormatterTests | Passed |
| FR-02 | #181 | MotorcycleRegistrationTests, ConcurrencyTests | Passed |
| FR-03, FR-27 | #207 | ListPagesTests, PageRequestValidatorTests | Passed |
| FR-04 | #188 | PlateChangeRaceTests | Passed |
| FR-05 | #188, #255 | ReadWithoutRentalsTests, PlateChangeRaceTests, RefusalSentenceTests | Passed |
| FR-06 | #56, #160, #211, #268 | OutboxTests, OutboxDispatcherTests, EventQueueTests, SentEventsRemovalServiceTests | Passed |
| FR-07 | #21 | MotorcycleCreatedHandlerTests, MotorcycleNotificationTests, WorkerTests | Passed |
| FR-08 | #21, #56, #211 | MotorcycleCreatedHandlerTests, NotificationConcurrencyTests, EventQueueTests | Passed |
| FR-09 | #20, #207 | NotificationServiceTests, NotificationListingTests, NotificationEndpointWithBrokerTests | Passed |
| FR-10 | #132, #180, #185, #208, #212 | DriverBirthDateTests, BirthDateAgreementTests, BirthDateTests, DriverSignUpTests, RequestMistakeTests | Passed |
| FR-11 | #181, #208 | DriverDocumentTests, DriverSignUpTests, ConcurrencyTests | Passed |
| FR-12 | #255 | DriverSignUpTests, ReadWithoutRentalsTests | Passed |
| FR-13 (partial) | #158, #164 | LicencePhotoNameTests, LicencePhotoUploadTests, LicencePhotoFormatsTests, TempStorageServiceTests | Passed |
| FR-14 (partial) | #158, #255 | none of the replacement: an upload is tested, not a second one in its place | No automated test |
| FR-15, FR-16 | #19, #207 | RentalPlanCatalogTests, AvailableAndPlansTests, ListPagesTests | Passed |
| FR-17, FR-19 | #164, #192 | RentalCreationTests, RentalFlowTests, RentalCreationTripsTests | Passed |
| FR-18 | #180 | BusinessDayTests | Passed |
| FR-21 | #192 | ConcurrencyTests, PlateChangeRaceTests | Passed |
| FR-22 | #73, #268 | IdempotencyMiddlewareTests, IdempotencyStoreTests, IdempotencyTests | Passed |
| FR-23 | #180, #189, #257 | RentalPricingTests, ReturnMessageTests, RentalFlowTests, ReturnDateTests | Passed |
| FR-24, FR-25 | #189, #206, #257, #266 | RentalPricingTests, ReturnDateTests, ReturnDateFloorTests | Passed |
| NFR-01 | #16, #17 | none: proven by the smoke test after each deploy (`infra/smoke-test-api.sh`) | No automated test |
| NFR-02 | #12, #13 | none: proven by the commands of `infra/`, run (`docs/milestone-1/013-azure-bootstrap/`) | No automated test |
| NFR-03 | #14, #15, #18, #162, #204 | VersionedSettingsTests, DatabaseAuthenticationTests; the sign-in of the pipeline has no test, only its runs | Passed |
| NFR-05 (partial) | #231, #262 | FixedPortTests, RealWebServerTests; the end to end test is #38 | Passed |
| NFR-06 | #204 | none: the gate and the code analysis, seen refusing on sample pull requests (`docs/milestone-1/204-merge-security-gate/`) | No automated test |
| NFR-07 | #15, #18, #22 | StartupTests, DatabaseTests; the image by `MotorcycleRental/smoke-test.sh` in the pipeline | Passed |
| NFR-08 (partial) | #21, #22 | ArchitectureTests, WorkerTests | Passed |
| NFR-10 | #165 | ArchitectureTests | Passed |
| NFR-12 | #264 | none: public text, read against the code; the reference checker is run by hand | No automated test |
| NFR-13 | #12 | none: a document (ADR 0002) | No automated test |
| NFR-16 | #138, #192 | RentalCreationTripsTests, ServerTimingTests; the target itself is measured by `.github/workflows/response-time.yml` | Passed |

Delivered issues that trace to no requirement: #133, #139, #159, #161, #163, #194, #195, #201, #203, #209, #210, #221, #232, #256, #267 (the document of the API, the log, CORS, the limits, the kind of an error, the outbox measures, the method and the local stack).

### Final review and security audit

| Subject | Outcome |
|---|---|
| Final review | By a reviewer who took part in no task, at commit `8a04891`: refused for seven false statements in pages, corrected by #264, then approved at `2d79269`. It also made seven proposals ([progress](milestone-1/roadmap-andamento.md), with the issue that covers each, when one does) |
| Security audit | At commit `2d79269`, by reading the code only: 19 of 23 blocks (the other four had not changed since the audit before), a second check by another agent, a crossing between blocks, history, variants and supply chain. 18 findings confirmed, which are 9 defects; 4 weaknesses that alone give no attack; 7 candidates refuted; no chain. 137 packages in 7 projects, transitive included, none with a known vulnerability or deprecated |
| What became an issue, done | The date of a return in the future (#266), the expired keys (#268), the ports of the local stack (#267) |
| Still open, with what covers it | No sign-in (RK-01, #26 to #30); nothing shows that the document of a sign-up is of who sends it (RK-01, sign-in of Milestone 2); replaced photos stay on disk (#24); a rental with no photo (#57); the firewall of the database (RK-29); the daily cap of the log (RK-12) |
| For the sign-in (#28, #29) | The check of the owner of a record covers also the reading of a driver and of a rental by id and the simulation, and who calls enters the scope of the idempotency key |
| Hardening | Turn the warnings NU1901 to NU1904 of the restore into errors in the pipeline (RK-21): decided by the owner on 2026-12-29, open in #279 |
| Answered by documentation | The ingress of Container Apps adds the address it saw at the end of `X-Forwarded-For` ([Microsoft Learn](https://learn.microsoft.com/azure/container-apps/ingress-overview#http-headers)); the code reads the last one, so a forged header does not change the client of the limit |
| Not checked by the audit | Nothing was run; the container images; the published environment; of 10 searches for variants 3 ran, because the others had the same causes |
| Not checked by the review | Its limits were not written down |

### New versions, looked for by hand on 2026-12-29 (D135)

None is applied here.

| What | Today | Newest | Jump | Source |
|---|---|---|---|---|
| Microsoft.AspNetCore.OpenApi, Mvc.Testing; Microsoft.EntityFrameworkCore, .Design, .Relational, .Tools; Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.16 | 11.0.1 | major, with .NET 11 | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | 11.0.0 | major, with .NET 11 | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| FluentValidation and its dependency injection | 11.12.0 | 12.2.0 | major | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| RabbitMQ.Client | 6.8.1 | 7.3.1 | major (#253) | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| Serilog.AspNetCore | 8.0.3 | 11.0.1 | three majors | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| Serilog.Sinks.File | 6.0.0 | 8.0.0 | two majors | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| Swashbuckle.AspNetCore | 10.3.1 | 11.0.1 | major | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| xunit.v3 | 3.2.2 | 4.0.4 | major | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| xunit.runner.visualstudio | 3.1.5 | 4.0.2 | major | `dotnet list MotorcycleRental/MotorcycleRental.sln package --outdated`; with `--highest-minor` it lists nothing |
| Tool dotnet-ef | 10.0.16 | 11.0.1 | major | `api.nuget.org/v3-flatcontainer/<package>/index.json` |
| Tool dotnet-reportgenerator-globaltool | 5.6.3 | 5.6.5 | patch | `api.nuget.org/v3-flatcontainer/<package>/index.json` |
| Images `dotnet/sdk`, `dotnet/aspnet`, `dotnet/runtime` | 10.0 | 11.0 | major | `mcr.microsoft.com/v2/dotnet/<image>/tags/list` |
| Image `postgres` (Compose and tests; the published server is 16 too) | 16-alpine | 19-alpine | three majors | `hub.docker.com/v2/repositories/library/postgres/tags` |
| Image `rabbitmq` | 3-management-alpine | 4.4-management-alpine | major (#253) | Docker Hub, `library/rabbitmq` tags |
| Image `node` of the client agent | 22-slim | 26-slim | two LTS lines | Docker Hub, `library/node` tags, and `nodejs.org/dist/index.json` |
| Image `alpine` | 3.25 | 3.25 | none | Docker Hub, `library/alpine` tags |
| Images `dpage/pgadmin4:latest` and the npm package of the client agent | `latest` | – | not pinned: each build takes the newest | `docker-compose.yml`, `client-agent/Dockerfile` |
| k6 | 2.4.0 | 2.4.0 | none | `gh api repos/grafana/k6/releases/latest` |
| Actions: cache 6.1.0, checkout 7.0.1, dependency-review 5.0.1, setup-dotnet 6.1.0, upload-artifact 7.0.2, azure/login 3.1.1, codeql-action 4.39.7, setup-k6 1.3.0 | as listed | the same | none | `gh api repos/<owner>/<action>/releases/latest`; for codeql-action, its newest `v4` release |

## Start of Milestone 2 (2026-12-29)

The owner approved Milestone 1 and ordered Milestone 2 to start. The first issue is #282, the threat model, before the sign-in.

## Decisions taken under the standing instruction

D144 is not used: it was reserved for #268, which did not need it.

D1 to D19 were confirmed by the owner with the go of LCO on 2026-12-22. Later ones are to be confirmed at the next gate.

The decisions listed under "Confirmed by the owner" in the [progress page of Milestone 1](milestone-1/roadmap-andamento.md) were confirmed on 2026-12-29: "to confirm" or "to be confirmed" in their rows is of before that day.

| # | Artifact | Decision | Why |
|---|---|---|---|
| D1 | Scope | The Elaboration artifacts are written at the start of Milestone 2, and Milestones 0 and 1 are built before the LCA gate | The walking skeleton comes first; the screens are the part of the product that does not exist yet |
| D2 | Scope | The technical and commercial proposal (steps 7 and 8) is not applicable | There is no external client and nothing is sold |
| D3 | Scope | The memorial (step 39) is the `result.md` of each issue plus one closing page, proposed at the IOC gate | A closing page before the work is done would be invented |
| D4 | Working rules | The first use of a practice no longer stops the loop; its review is written in `result.md` and shown at the next stop | Owner's instruction of 2026-12-22 to stop only at gates and at the prototype |
| D5 | Process model | Rules that the code does not apply are listed as rules and marked "Not applied" (BR-16, BR-18, BR-22) | The goal needs them and an issue delivers each one |
| D6 | Business use cases | Use cases the code does not have yet are included and marked "Planned" (UC-05, UC-08, UC-12, UC-13, UC-14) | The goal needs them; they trace to a step of the goal |
| D7 | Business use cases | Storing a notification is its own use case with the consumer as actor (UC-15) | Nobody asks for it; it is a consequence of UC-01 |
| D8 | Business use cases | Cancelling a rental is not a use case | No rule or step of the goal asks for it |
| D9 | Use case points | The notification consumer is not counted as an actor | It is part of the system being sized |
| D10 | Use case points | A transaction is a step of the main flow or an exception of the business use case | The system use cases do not exist yet; the count is redone if they change a weight |
| D11 | Use case points | No productivity figure is claimed until an issue of code has a real time | A ratio of an estimate to an upper bound would be an invented result |
| D12 | Requirements | The identifier of a motorcycle is not required to be unique | No rule, use case or step of the goal asks for it |
| D13 | Requirements | The screens are two functional requirements (administrator, driver), not one per screen | The prototype (#87) details them |
| D14 | Requirements | Following a request is a functional requirement of the operator; instrumenting has no separate requirement | It would say the same thing twice |
| D15 | Risk analysis | Two factors, probability and impact from 1 to 3; no detection factor | There is no data to rate detection |
| D16 | Risk analysis | Sixteen of 26 risks are rated high and the scale was kept | Most are true of the code today |
| D17 | Test plan | Before the pipeline exists, the quality gate is the local test command with its output saved | #9 comes after the first tests |
| D18 | Test plan | A failing test is never switched off to pass a gate | A gate that can be bypassed is not a gate |
| D19 | Test plan | The test library of each level is chosen in the first issue that needs it | Context before a decision: the options are shown to the owner there |
| D20 | Requirements 1.1 | The target of 100 ms is read as server time, 95th percentile, per endpoint of the happy path, with the instance running; the first request after a scale to zero is outside it and reported apart | The owner gave the number; a target needs a place, a percentile and a condition to be testable, and a container that scales to zero cannot answer its first request in that time |
| D21 | #3 | The unused Polly package and the claim were dropped; the hand-written retry loop stays | Replacing it would change behaviour, which the issue puts out of scope, and no test exists yet to ask for it |
| D22 | #5 | xUnit v3 for the unit tests, not the v2 package that the SDK template generates | The issue names xUnit; v3 is the line that receives new versions |
| D23 | #5 | The start date leaves the request to rent: the rental starts on the day after it is created, and a start date sent by a client is ignored, not refused | The test plan says "whatever the client sends"; a field that can only have one value is not a field |
| D24 | #5 | A return on the first day of the rental stays allowed and charges only the penalty; replaced in part by D133 (#257) | The statement does not forbid it |
| D25 | #6 | The clock is `TimeProvider` of .NET, read through one extension (`Today()`); validators and services receive it, entities receive the day as a parameter; audit timestamps keep reading the system time | The issue names `TimeProvider`; an interface of our own would repeat it; a timestamp is not a rule |
| D26 | #6 | "Today" is the day in the time zone of the host, as before; the year limit of a motorcycle, which read the UTC day, now reads the same day as the other rules | One answer to "what day is it"; which time zone the published environment uses is still to be set (see the result of #6) |
| D27 | #6 | Unit tests use fakes written by hand (a fixed clock, repositories in memory); no mocking library and no package with a fake clock | Few lines each; a mocking library would be a decision of its own |
| D28 | #6 | The check digits of the company number are not verified; `Driver.GetAge`, which nothing called, was removed | The issue leaves the check digits out unless a test shows the need, and none did; dead code that reads the clock would need a parameter nobody uses |
| D29 | #7 | The integration suite uses one PostgreSQL container (the image of the Compose file), empties the tables before each test and runs in one collection; the API runs in an environment called `Testing` | A database per test is slower and gives no more isolation here; `Development` would create the schema without the migrations |
| D30 | #7 | The broker is replaced in this suite by a publisher that records, and the clock by a fixed one; the retry, the repositories and the database are the real ones | The issue asks for a suite that needs no RabbitMQ; the event with a real broker is #8 |
| D31 | #7 | `Infrastructure` declares `Microsoft.EntityFrameworkCore.Relational` at the version it compiles against | Found by the first run of the suite; without it only a host that references the design package can load the library |
| D32 | #8 | The tests with a broker have a fixture of their own (PostgreSQL and RabbitMQ containers, real publisher and consumer); the fixture of #7 keeps no broker | The other tests stay fast and independent of RabbitMQ, as #7 asks |
| D33 | #8 | "No notification for another year" is proven by a second motorcycle of the cutoff year sent after it, not by waiting | A single consumer handles messages in order; no fixed sleep and no management API |
| D34 | #58 | Architecture principles in ADR 0005, enforced with ArchUnitNET and reflection, inside the unit test project | It checks cycles between namespaces, which the issue asks for; the issue wants one command with the unit tests |
| D35 | #58 | `UnitOfWork` moved from `Infrastructure.Data` to `Infrastructure.Repositories` | The smallest change that removes the cycle the first run found |
| D36 | #58 | New decision records are numbered from 0005; 0002 to 0004 stay with the issues whose titles name them | Renaming three issues would be a change of scope |
| D37 | #9 | One workflow with one job; the tests start their own containers on the runner; coverage by coverlet and ReportGenerator, shown in the job summary and kept as an artifact, with no threshold | The issue puts thresholds out of scope; a second definition of the containers would drift from the tests |
| D38 | #9 | The proof that a failing test fails the check was a second pull request, closed without merging and with its branch deleted | The criterion can only be shown on GitHub; nothing of it reaches `main` |
| D39 | #10 | CodeQL as a workflow file, not the default setup of the repository; C# analysed from source | Versioned, reviewed and pinned like the pipeline |
| D40 | #10 | Dependabot weekly and grouped; major versions of the .NET SDK ignored. Replaced in part by D135 | Less noise for one person; the LTS line is the decision of #4 |
| D41 | #11 | The API of the Compose file runs in the Development environment | Only there the schema is created at start and Swagger is on; #15 replaces both conditions |
| D42 | #11 | The smoke test registers a motorcycle and looks again after 15 seconds, beyond the health endpoint the issue asks for | `/health` answers 200 with no database and no broker; seen in the three deliberate breaks |
| D43 | #11 | The smoke test is a second job of the pipeline; base images of .NET follow the SDK rule in Dependabot (no major) | Independent of the test job, about one minute; the LTS line is the decision of #4 |
| D44 | #59 | The client agent is the Claude Code CLI run without a terminal, allowed only `curl`, `jq` and file writing | No agent code to maintain; the charter is the only input |
| D45 | #59 | The sandbox network is an internal Compose network plus a forward proxy with an allow-list, not a firewall inside the container | The agent container needs no capability; the list is one file |
| D46 | #59 | The findings of the first session with no issue became five issues; cancelling a rental on the day of booking was dismissed | Approved by the owner on 2026-12-22 (#129 to #133); cancellation was never a requirement |
| D47 | #130 | A return or a simulation needs a date; a return dated after today is still accepted, and finding 4.4 of the session is dismissed; replaced in part by D136 (#266) | Chosen by the owner on 2026-12-22: a rental starts on the day after it is created, so refusing a future date would leave no date to return on the day of the rental, and the public demonstration could not walk step 5 in one visit |
| D48 | #15 | What the start of the API does is chosen by three settings, not by the name of the environment: `Messaging:Provider` (None or RabbitMQ; an unknown value stops the start), `Swagger:Enabled` and `Database:MigrateOnStartup`. The versioned defaults are none, off and off | The same image must behave the same wherever it runs; a new provider (#23) is a new value |
| D49 | #15 | `/health` keeps its meaning (the process answers) and `/health/ready` is new: it asks the database and, when one is configured, the broker | A platform restarts a container whose liveness fails; a database that is down must not cause restarts. The broker check opens one connection each time it is asked |
| D50 | #15 | The migrations run at the start only when the setting is on (Development and the Compose file); elsewhere they are applied from outside the API | #18 applies them from the pipeline; two instances starting together must not both migrate |
| D51 | #15 | The passwords of the local services are random, written once by `init-env.sh` to a file that is not versioned; the Compose file has no default for them | The criterion says no password in the repository; the cost is one more command before the first start |
| D52 | #15 | The API of the Compose file runs as Production, with the three settings turned on by environment variables. Replaces D41 | What runs locally is what will run in the cloud |
| D53 | #21 | The rule of the notification is one handler of the application, behind an interface; it returns what it did (stored, not of the cutoff year, already handled) and the consumer of RabbitMQ only reads the message and calls it | #23 adds a transport without touching the rule; a general dispatcher of events would be built for one event |
| D54 | #21 | A notification keeps the id of the event it came from, in a new column that may be empty for rows stored before, with a unique index; the handler checks first and treats the refusal of the index as already handled | The pattern of ADR 0006: a rule that must hold under concurrency is kept by the database |
| D55 | #21 | The cutoff year is the setting `Notifications:CutoffYear`, 2024 when absent. The name of the queue, which has the year in it, was left as it is | Renaming a queue leaves messages behind in the old one; the name is a setting already |
| D56 | #22 | The worker is a console host with no HTTP endpoint (project `MotorcycleRental.Worker`), on the plain runtime image; it has no health endpoint, and a worker that cannot reach the broker stops, so the orchestrator restarts it | A web host only to answer a health check would bring HTTP to a process that scales by the queue; how the cloud checks it is decided with the hosting service (#12, #23) |
| D57 | #22 | One Dockerfile with two final stages (`worker` and the default, the API) instead of two files | The two images share the build stage and its cache; the commands of the API did not change |
| D58 | #22 | The worker refuses to start when `Messaging:Provider` is `None`, instead of idling | A worker with nothing to read is a mistake of configuration and should be seen at the start |
| D59 | #22 | The schema is still created by the API at its start in Compose; the worker waits for the API to start | Migrations move to the pipeline in #18; a second process applying them would race the first |
| D60 | #12 | Chosen by the owner on 2026-12-22, not under the standing instruction: the services and the region of ADR 0002 | Recorded here so the list is complete |
| D61 | #13 | Chosen by the owner on 2026-12-22: a budget of 10 dollars a month on the resource group, alerts at 50%, 80% and 100% | – |
| D62 | #13 | The scripts are Bash with the Azure CLI, and the budget is written through the REST interface | The CLI command for budgets cannot set who is alerted; infrastructure as code is Milestone 3 |
| D63 | #14 | Chosen by the owner on 2026-12-22: a managed identity inside the resource group (not an app registration), trusted for the main branch only, with Contributor on the resource group | The teardown removes it; a pull request cannot act on the cloud |
| D64 | #19, #20 | Chosen by the owner on 2026-12-22: the code and the tests of #19 and #20 are done before #18, by two agents; "verified at the public URL" stays open until the deploy exists | The path of the cloud is sequential and these two only need it for that last check |
| D65 | #16 | The Container Apps environment is of the workload profiles type with the Consumption profile only, not the type "Consumption only" that ADR 0002 names | The documentation calls that type legacy and says no plan management charge applies unless a Dedicated profile is used; the meter is still to be read in the cost analysis |
| D66 | #16 | The resources are declared in Resource Manager templates in JSON, deployed by the scripts of `infra/` | The Container Apps commands of the CLI and Bicep are downloads; a JSON template needs neither and has `validate` and `what-if`. Terraform is Milestone 3 |
| D67 | #16 | Two templates: the platform (it grants AcrPull) is deployed with the sign-in of the owner; the application is deployed by the pipeline, which keeps Contributor on the group | Chosen by the owner on 2026-12-22 at the stop of #16: the pipeline gets no wider role |
| D68 | #16 | The workspace of the logs has a daily cap of 0.15 GB and 30 days of retention | A month stays under the 5 GB that are free |
| D69 | #16 | The teardown was proven by running it against the first deployment, and everything was created again by the scripts | The criterion is only verifiable that way; the public URL changes when the environment is created again |
| D70 | #16 | The first request after the idle time waits for a replica to start (27 seconds measured); scale to zero is kept | It is what the issue and ADR 0002 ask; keeping one replica always on would leave the free grant. Shown to the owner at the next stop |
| D71 | #17 | The deploy starts by `workflow_run` when CI passes for a push to `main`, in its own workflow | The CI workflow, which runs on pull requests, gets no token for Azure |
| D72 | #17 | The smoke test requires the newest revision to be ready and asks `/health` at the address of that revision, then at the public URL | With one active revision the public URL answers with the old one while the new one fails |
| D73 | #17 | Roll back is the same workflow started by hand with the tag of an older image; a failed smoke test does not roll back by itself | One active revision is kept; going back is a decision of a person |
| D74 | #17 | The job is seen failing through an input of the workflow that changes the path the smoke test asks, not by merging a broken API | Breaking the published environment on purpose is not worth the proof |
| D75 | #18 | Chosen by the owner on 2026-12-23: the whole environment moves from East US 2 to North Central US | The free trial cannot create PostgreSQL in East US 2; the prices are the same and the API stays next to its database. The database alone is in Central US, the first region of the order the owner allowed (Central US, West US 3, Canada Central) after North Central US had no capacity for B1MS |
| D76 | #18 | Chosen by the owner on 2026-12-23: the database has no password; the server accepts Microsoft Entra tokens only, the applications sign in with their managed identity | Nothing to keep, rotate or leak; the cost is the dependency `Azure.Identity` and a setting |
| D77 | #18 | Chosen by the owner on 2026-12-23: the identity of the pipeline is the administrator of the database and applies the migrations in the workflow, before the deploy; the role of the applications only reads and writes rows | A failed migration stops the job with the old revision still in service; a fault in the API cannot change the schema |
| D78 | #18 | Chosen by the owner on 2026-12-23: public endpoint with the firewall open to Azure services only | A private network brings the fixed charge of the environment; the rule admits other customers of Azure, so the sign-in is what protects the data |
| D79 | #18 | PostgreSQL 16, the version of the Compose file and of the tests | The same engine in every environment |
| D80 | #18 | The smoke test of a deploy asks `/health/ready` | A deploy whose application cannot reach its database must fail |
| D82 | #18 | Chosen by the owner on 2026-12-23: the migrations are applied by a manual job of Container Apps, inside Azure, which the workflow deploys, starts and waits for | The deploy timed out connecting from the runner: since 2026-10-28 a runner of GitHub may be outside Azure and the firewall admits Azure only. Against opening the firewall to the address of the runner at each deploy (simpler, but the database is reachable from outside Azure for minutes and a rule may be left behind) and against the API applying the migrations (its role could then change the schema). Changes D77 in where the migrations run, not in who applies them |
| D83 | #18 | The migrations go to the job as one idempotent SQL script, made by `dotnet ef migrations script` when the image is built and applied with `psql`; the image of the job has no .NET | The form the documentation of the tool recommends for production; a small image; the script can be read before it runs |
| D84 | #18 | A roll back of the API applies no migration | The schema is not rolled back by an older image; a migration that must be undone is a new migration |
| D85 | #18 | The job signs in as the identity of the pipeline; the security of this path is evaluated before a beta version (the list is under IOC above) | Asked by the owner on 2026-12-23; it is RK-29 |
| D81 | #18 | The code of the sign-in by token was written by an agent on the branch of the issue and accepted after the diff was read and the suite and a deliberate break were run again | The owner asked for agents; the infrastructure, which needs the sign-in of the owner, stayed with the main session |
| D86 | #132 | Everything that is not a success is answered as problem details (RFC 9457) with `errors` by field; a success keeps its envelope (ADR 0007) | The envelope had no place for the name of a field and would change anyway; no screen reads the answers yet. Against the envelope with fields added: a shape of the project to learn |
| D87 | #132 | A creation answers 201 with `Location`; a refusal of a business rule answers 409; validation stays 400 | A client tells a mistake of the request from a refusal of a rule by the code. Against 422 and against 400 for both |
| D88 | #132 | The request is read field by field by a reader of the project, so every mistake is answered together | The reader of the framework stops at the first field it cannot convert. Against request types made of text only: the OpenAPI document would lose the types |
| D89 | #132 | Values only the database refused are refused by validators that match the columns; the request log writes the status the client received | Open points PA-9 and PA-10 of #163, both small and on the path of this issue |
| D90 | #164 | A rental is built by a factory of the domain that receives the driver and the motorcycle; the contracts of storage, messaging and retry live in the application (ADR 0005, principle 8) | The rule cannot be skipped by a new caller. Against keeping the checks in the service, held only by the order of the lines |
| D91 | #56 | The event of a registration is stored with the motorcycle and sent later by a dispatcher that the worker hosts, one at a time and in order (ADR 0008) | The API scales to zero and must hold no background work. Against the API hosting the dispatcher, and against sending in parallel with `SKIP LOCKED`, which loses the order |
| D92 | Milestone 1 | Chosen by the owner on 2026-12-26, not under the standing instruction: the Azure resources of #24, #23 and #166 wait until the sign-in of Milestone 2 is done; issues #180 and #181 created from open points PA-25 and PA-15 | The largest risk of the published API is that it has no authentication, and Milestone 2 starts with it. Recorded here so the list is complete |
| D93 | #73 | An optional `Idempotency-Key` on the rental and the return, stored in PostgreSQL for 24 hours, scoped by method and path, with 4xx replayed like a success (ADR 0009) | The issue asks the owner to choose; the owner told the assistant on 2026-12-24 to follow the recommended options and review them later. Against Redis (charged by the hour, nothing else needs it) and against storing only successes |
| D94 | #180 | The day of the business comes from the setting `Business:TimeZone`; a date sent with an offset is its day in that zone, and a date ending in `Z` is the day as written | The rule must not depend on the environment. Against `TZ` in the containers, and against reading `Z` as an instant, which changes answers in Brasilia |
| D95 | #185 | A birth date is a day of the calendar in the entity too: the hour and the kind are removed before the rule of age, so an accepted date ending in `Z` is answered without `Z`; the defect is recorded as a new risk, RK-30 | The validator already compared days, and the dates of a rental are days. Against refusing a date with an hour, which breaks a client that sends one; RK-30 against one more case of RK-22, to confirm |
| D96 | #138 | The response time is measured with k6, one user on the happy path, from a workflow run on demand; the server time is the header `Server-Timing` that the API now answers; one iteration of warm-up stays out of the percentiles, reading "with the instance running" of D20 as "after the first walk of the path" (ADR 0010) | The issue asks the owner to choose the tool. Against a script of its own, tools of one address, and the logs of the ingress, which arrive minutes later; the header is public, to confirm |
| D97 | Milestone 1 | Chosen by the owner on 2026-12-26, not under the standing instruction: issues #188 and #189 created from open points PA-31 and PA-34 | Two defects reproduced on `main` and not fixed without an issue. Recorded here so the list is complete |
| D98 | #189 | The return date is a day of the calendar in the entity, for the return and for the simulation: a date sent with an hour or ending in `Z` is answered as the day; recorded as a second occurrence of RK-30 | The column already stored a day and the later read answered it. Against a new risk, to confirm |
| D99 | Milestone 1 | Chosen by the owner on 2026-12-26, not under the standing instruction: issue #192 created from open point PA-40; the acceptance criteria of #188 corrected, and its guard is a lock of the row of the motorcycle taken by the change of plate, the delete and the creation of a rental | The first criteria said the two requests never both succeed, and changing the plate before renting is valid. A row version on the motorcycle does not hold the rule, because a rental does not change that row |
| D100 | #188 | The lock is `FOR UPDATE` with a limit of 3 seconds for each wait, and a wait that ends answers 409 with the sentence of #181; a request that waited for a delete answers 404, as in sequence (ADR 0011) | `FOR NO KEY UPDATE` does not stop the lock that the foreign key takes when a rental is inserted. The 404 changes open point PA-32, to confirm; whether the creation of a rental needs the lock is decided with a measurement in #192 |
| D101 | Milestone 1 | Chosen by the owner on 2026-12-26, not under the standing instruction: issues #194 and #195 created; the events of the outbox stay found by polling, and change data capture waits for a proven cost and for the baseline of #195 | A reader suggested measuring the age of the oldest waiting event; the owner asked for a small load test with a simple page before any change, to compare later |
| D102 | #188 | Confirmed by the owner on 2026-12-26, not under the standing instruction: a change of plate or a delete that waited for another delete answers 404, as in sequence (open point PA-32 closed) | It is what a request in sequence receives; the 409 of before said the motorcycle had changed when it was gone |
| D103 | #192 | The creation of a rental takes no lock of its own: BR-05 is kept by the foreign key of the rental against the `FOR UPDATE` of the change of plate and of the delete; the driver and the motorcycle are read in one command with their active rentals only; a test fixes the exact trips to the database (ADR 0011, change of 2026-12-26) | The API and the database are in two regions and each trip costs about 14 ms; the lock of #188 took the request from 3 to 7 trips. One outcome under a race changed: a change of plate that arrives after the rental read the motorcycle and before it is stored is done first, a valid order. To confirm (PA-42) |
| D104 | #194 | The state of the outbox is answered by the API at `/health/outbox`, outside `/health/ready`, public and outside the limit of requests: the number waiting, the age of the oldest in whole seconds and its attempts; the events stay found by polling, with the signs for change data capture named in ADR 0008 | The measure must not stop with the worker, and a late outbox does not make the API unable to serve. Against a metric (waits for #41) and a log of the worker alone (stops with it). The count grows with the line, to confirm. Since D198 the address is of the administrator, and no longer public |
| D105 | #195 | The baseline of the outbox is a local script (`perf/outbox-baseline.sh`) with its own database and virtual host, three small loads and an idle minute; the numbers to compare later are the delays at a steady rate, and the page says the burst did not repeat | The owner asked for a small test with simple documentation, to compare with change data capture later. Against a measurement at the published environment (no worker runs there until #23) and a larger load (not asked). The capacity of the dispatcher was not measured, to confirm |
| D106 | #201 | Chosen by the owner on 2026-12-27, not under the standing instruction: an issue is planned by an agent of the repository that carries the skill `bdd-tdd` and runs on Fable, and the form of a plan is checked by a script, in the pipeline for the plans a pull request adds. Under the standing instruction: the guard lets the agent finish after three refusals, and the checker does not read the content of a plan | An audit found that the skill was never invoked by an agent. A guard with no limit could hold an agent for ever, and the pipeline still refuses the plan. Nothing measures the quality of a plan yet (PA-49), to confirm |
| D107 | #203 | Chosen by the owner on 2026-12-27, not under the standing instruction: the planner of an issue runs on Opus, and an issue is created without a stop, with the text the planner writes | The cost of the model; the plan of a milestone and its last review stay with the session of the owner |
| D108 | #204 | The owner asked for a gate on what enters `main`; its choices are taken under the standing instruction: gitleaks as a binary with its checksum, with two rules of the repository; `git check-ignore` over the names a pull request touches, so `.gitignore` is the list of refused files; `dependency-review-action` on the change; a ruleset with no bypass and no approval that asks for a branch up to date (applied to the ruleset `main` on 2026-12-28); the file declares every field GitHub returns, with the extra approval for unattributed Copilot pull requests off, because zero approvals was decided | Each is free and needs no write permission. Against `gitleaks-action` (its licence and its write permission), a list of names of its own, NuGet Audit as an error (an advisory published overnight would stop every pull request and the deploy) and a branch behind `main` at the merge |
| D109 | #206 | The rule is in the entity: `ProcessReturn` receives the day of the business and refuses a return dated before it, answered 409 as the refusal before the start. To confirm: a motorcycle handed back on one day and registered on the next is charged for the next day, also across midnight of Brasilia, because the API has no caller it could trust for the earlier day until #28 and #29. Confirmed by the owner on 2026-12-29 (D149) | The pattern of the repository is that an entity receives the day as a parameter; a rule in the validator would answer 400 and put a business rule outside the domain |
| D110 | #209 | `/health/ready` and `/health/outbox` count against the limit of requests of the client address, as every other endpoint; of the health addresses, only `/health` stays outside. This changes the part "outside the limit of requests" of D104 and the scenario of #161 for these two addresses | Each of their requests makes the one replica and the one database work, and the checks of the platform ask only `/health`. Against an answer kept for some seconds (bounds whatever the number of addresses, at the cost of a cache and a late readiness), a lower limit of their own and a limit of requests at the same time. The bound is for each address, to confirm |
| D111 | #206 | A date before the start and before today gets the sentence of the start | Every answer that existed stays as it was |
| D112 | #206 | The sentence is fixed, with no day in it: "Return date cannot be before today. Send today's date or a later one". To confirm: a client in a time zone west of Brasilia, late in its evening, sends its own today and is refused without being told the day. The sentence is replaced by D147 | A day in the sentence needs a format of its own and is stale when a refusal is replayed by its `Idempotency-Key` on the next day |
| D113 | #206 | The simulation is not changed: it takes any date from the start on | Out of scope of the issue: it is a quote for a date the driver chooses (FR-23) |
| D114 | #206 | No new requirement or business rule: FR-25 gains the case and BR-20 the sentence about the day; the risk is a new row, RK-32, not foreseen | The issue asks to update them; RK-28 and RK-08 are about other causes |
| D118 | #208 | A driver stored before with digits of another script is kept and answered as stored; reads and rents as any driver | The row cannot be written in 0 to 9 without the risk of meeting the driver who has that number, and converting and joining are out of scope. Refusing to read it would stop a rental in progress from being returned |
| D119 | #208 | The number of such a driver, signed up again in 0 to 9, is accepted, as before | Finding it needs the conversion that is out of scope; it is written in RK-35 as what is left |
| D120 | #208 | A complete number in 0 to 9 followed by one more digit of another script is accepted: the extra character is removed, as a letter is | The rule is to count only 0 to 9; the criterion refuses other digits in place of them. What is stored is the number in 0 to 9, so the duplicate is still found |
| D121 | #210 | A request writes one entry, at its end; the path and the method are cut at 500 characters; the refusals by the limit write one warning for each window, for the process; an endpoint outside the limit writes no 200; the log files are 7 of 10 MB. A request cancelled before the limiter and over the limit counts as refused, told by a mark set after the limiter. The single entry was confirmed by the owner on 2026-12-27: a request that never ends leaves no entry. To confirm: the warning names no address | The longest path of the API is 477 characters; a warning for each address would grow with the addresses; for a client that had left, the framework leaves the status 200 and calls no rejection |
| D122 | #207 | The three lists answer the form of the page of the notifications, `items`, `page`, `pageSize`, `total`; the names `motorcycles` and `totalCount` are not kept beside them | No screen reads them yet, and one form for the four lists is cheaper to change now than later |
| D123 | #207 | The count and the page are two statements with no transaction: one more trip for the motorcycles and for the rentals of a driver (about 14 ms at the published API), and a total that may be of a moment before the page | A page past the end has no row to carry a total; it is the way the notifications already work |
| D124 | #207 | The available motorcycles are ordered by model and then by plate; the rentals of a driver by the time of creation, newest first, and then by id | An order with no ties, so that no row is repeated or skipped between pages; the plate is unique and means something to who reads the list |
| D125 | #211 | The consumer handles one event at a time; a failure that can pass gives the event back to the queue after a wait of 1 s, doubled up to 60 s, with no limit of attempts, and the others wait behind it; any other failure keeps three attempts and the dead-letter queue. The numbers are constants, not settings | The database fails for every event at once, the outbox makes the same choice, and nobody asked for another pace. A failure that is neither of the event nor passing is treated as today: PA-56 of [the progress page](milestone-1/roadmap-andamento.md) |
| D126 | #228 | Chosen by the owner on 2026-12-28, not under the standing instruction: a change that no request to the public URL can show is not checked there; its `result.md` says why, the tests are the proof, and everything goes in one pull request (the rule is in `CLAUDE.md`, "Working in a loop") | In #228 the second pull request, with that check and the records, cost 42% of the money and 52% of the time, and no request to the public URL showed the change |
| D127 | #232 | A CORS preflight counts in the limit every request of its address spends, at every address, `/health` included, with the same 429; the limiter runs a second time, before the CORS middleware, for a preflight only | One number bounds what one address makes the API do, and an ordinary request keeps its order, so its 429 keeps the CORS header; a limit of its own would be a second counter and setting |
| D128 | #232 | A browser may keep the answer of a preflight of an allowed origin for 10 minutes; the value is a constant beside the policy | A call that needs a preflight spends two requests of the limit; an origin taken off the list may go on sending for at most that time, without reading the answers |
| D129 | #255 | A record read by id or by identifier comes alone; the change of plate reads the active rental and the removal asks whether any rental exists, both after the lock; PA-19 stays with no new guard | Two locked readings instead of one; a new path that rents from a record read alone would be stopped only by the unique indexes of ADR 0006 |
| D130 | #256 | An endpoint outside the limit of requests (`/health`) is outside the limit of size too, and must not read a body; a test lists those endpoints | The client can no longer choose its status; a new endpoint outside the limit fails a test until this is thought about |
| D131 | #256 | The document of the API and its page count in the limit every request of an address spends | One opening of the page spends 9 of the 100 requests of a minute, 8 the next times; an address with few left gets an incomplete page |
| D132 | #256 | An expected refusal is logged by its message, chosen by the type of the exception | The log does not tell whether the check or the unique index refused (PA-58). Confirmed by the owner on 2026-12-28 |
| D133 | #257 | By the owner, 2026-12-28: a return on the first day counts as one day used, on every plan, and the penalty falls on the days left; the return stays allowed. Replaces the part of D24 that charges only the penalty | On the plans with no penalty the first day cost nothing |
| D134 | #257 | An early return with no penalty is told as "Early return detected. No penalty will be applied; the days used are charged."; early is decided by the days used against the days of the plan, not by the amount of the penalty | It keeps the opening words of the other early sentence, and stays right if a plan changes its penalty |
| D135 | Dependencies | By the owner, 2026-12-28: Dependabot opens no pull request for version updates, in any ecosystem; security updates stay on; new versions are looked for by hand at the end of each milestone. Replaces the weekly and grouped part of D40. Confirmed by the owner on 2026-12-29 (D145) | The automatic pull requests filled the owner's profile |
| D136 | #266 | By the owner, 2026-12-29: the last day a return accepts is the later of today and the expected end. Replaces the part of D47 that accepts any date after today | A mistyped year closed the rental at once with a charge of years, and a return cannot be undone |
| D137 | #266 | The refusal is one fixed sentence with no day in it. To confirm: a client east of Brasilia whose day has already changed sends its own today for a late rental and is refused without being told the day. Confirmed by the owner on 2026-12-29 (D149) | As D112: a day in the sentence needs a format and is stale when the refusal is replayed by its `Idempotency-Key` |
| D138 | #266 | The 400 "Return date is too far in the future" leaves the return and stays in the simulation | Kept before the entity it would answer first for distant dates. Without it, an amount that does not fit needs a rental more than 5,000 years late |
| D139 | #267 | Each port of the local stack is published on `127.0.0.1` only, one line for each, with no line for `::1` and no setting to open the stack. Confirmed by the owner on 2026-12-29 (D149) | A client that tries `::1` first waits about 2 s for each new connection on Windows (measured); the README gives `127.0.0.1` in the variables of the API |
| D140 | #267 | The check of the ports is a script of its own, `check-ports.sh`, called by the smoke test before it builds; it accepts `127.0.0.1` and `::1` | It reads the ports Compose publishes, so a service with `network_mode: host` is not seen; none exists |
| D141 | #267 | The local k6 of `perf/README.md` joins the network of the API container instead of asking the address of the host | The measurement no longer passes through the published port; a local number already says nothing about NFR-16 |
| D142 | #268 | Expired idempotency keys are removed by the API, after the answer of a request that took a key, 24 hours after the expiry. Confirmed by the owner on 2026-12-29 (D149) | No client waits for it, and it needs no worker, which is not published until #23. The other places are in ADR 0009 |
| D143 | #268 | Sent events are removed by the worker, in a service apart from the dispatcher, 7 days after they were sent. Confirmed by the owner on 2026-12-29 (D149) | A removal that is slow or fails does not delay the events; seven days leave time to read what failed. ADR 0008 |
| D145 | #273 | By the owner, 2026-12-29: D135 is confirmed, and D40 is replaced in part by it | New versions are looked for by hand at the end of each milestone |
| D146 | #273 | By the owner, 2026-12-29: a pull request may be merged with an acceptance criterion met in part, when `result.md` says so and the doubt is recorded as an open point | The rule is in the checklist of `CLAUDE.md` |
| D147 | #273 | By the owner, 2026-12-29: the refusal of a return dated before today is "Return date cannot be before today. Send today's date". Replaces the sentence of D112 | "or a later one" was false for a rental already late |
| D148 | #273 | The open risks are rated again at the end of Milestone 1: a mitigation delivered and kept by a test lowers the probability ([risk analysis](risk-analysis.md), section 6) | Section 6 of the register; to be confirmed by the owner |
| D149 | Milestone 1 | By the owner, 2026-12-29: D109, D137, D139, D142 and D143 are confirmed. PA-66 stays as it is, and so do PA-52 and PA-59; PA-56 is looked at again before #23; PA-65 goes away with the containers of its own of the characterization (#277) | The points waiting for him |
| D150 | #29, #39 | By the owner, 2026-12-29: the resource of another driver answers 404 (#29); a change of plate also invalidates the cache (#39) | Choices the two issues needed |
| D151 | Method | By the owner, 2026-12-29: what is checked at the public URL after a deploy opens no second pull request; the proof is a comment on the issue, without the address, `result.md` and the records go in the first one, and a failed check reopens the issue | The rule is in "Working in a loop" of `CLAUDE.md` |
| D152 | #276 | The new checks are steps at the end of the job "Build and test", not a job of their own | The job is already required: they stop a merge with no change of the ruleset and no renamed job |
| D153 | #276 | The whole roadmap is compared with GitHub each Monday and by hand, in a workflow of its own that is not a required check | Every pull request already prints every difference; a daily run would repeat the same news |
| D154 | #276 | The code references are checked in `README.md`, `CLAUDE.md`, `docs/*.md`, `docs/guide/*.md` and `docs/adr/*.md`, found at each run; the folders of the issues are left out | A fixed list goes stale in silence; the folders of the issues are records of a moment |
| D155 | #275 | A plate in small letters or with spaces around it is accepted on both paths, at the registration as at the change of plate, and is kept in capital letters. The recommendation of the issue, taken with no approval step; to be confirmed by the owner | The documents state only the two formats. The registration and the change of plate to another plate refuse nothing they accepted before (one exception: a change to the own plate written with spaces answered 200 and is now 409, as without spaces), and going back is one rule. Refusing on both would break a client that changes a plate in small letters |
| D158 | #277 | The characterization of the API brings its own database and broker, with the images read from the Compose file; it uses no password file and no container of the development stack | The script dropped the development database at each run; one place names the version of an image |
| D161 | #279 | The warnings of the audit become errors in `MotorcycleRental/Directory.Build.props`, only with the property the step "Restore" of the pipeline passes. Replaces the choice of #204 (D108), by decision of the owner: a vulnerable package brought by another one now stops a merge | A local restore is as before, the errors the SDK already has stay, and an exception sits beside the setting. An advisory published overnight stops every pull request and the push to `main`: accepted by the owner |
| D162 | #279 | A restore that could not read the advisories (`NU1900`, `NU1905`) fails in the pipeline | A check that read nothing does not pass, as the secret scan of the gate; the way out is to run the job again |
| D163 | #279 | The build of the image restores without the property | An advisory published between the pipeline and the deploy does not stop a deploy halfway. The automatic deploy waits for the pipeline, which refuses what was known then; a deploy by hand with no tag does not wait for it |
| D164 | #278 | Only the factory `ApiResponse.Failure` is removed; the value `Failure` of `ErrorKind` stays | The issue names the factory. No code can now create that kind; `ErrorAnswer` still answers 500 to any kind it does not name. Removing the value is a change of one line in the enumeration |
| D167 | #280 | Each operation lists the refusals it expects, of four named kinds; the single place is a static method that receives the logger of the service | Every difference of before stays visible where the operation is, and no constructor and no log category changes |
| D168 | #280 | A refusal returned without an exception stays outside the single place and unlogged; the handler of the worker stays as it was | Logging it would be a new entry, and the issue changes none |
| D169 | #280 | No architecture test forbids a `catch` in a service; the rule is a pattern in `CLAUDE.md`, proved by a search | The compiler writes a `catch` in every `async` method, so the test would be fragile. A forgotten case may still get the right status (the middleware answers 409 for a rule or an invalid operation, 404 for a record not found, 500 for the rest), so status tests do not show it: the log gets an Error with its stack instead of the Warning, and the answer is not kept under the `Idempotency-Key`, against ADR 0009, so a repeated request runs again |
| D170 | #281 | A dated section may be added at the end of an accepted record when the decision still stands; the accepted text is not edited, and a decision that is replaced gets a new record | Four records already had such sections; a new record for each small change costs more than it tells |
| D171 | #281 | A use case with its endpoints and no screen counts as existing | The screens have their own issues, which the page names beside these use cases (#34, #36); UC-01 and UC-02 already count as existing with no screen, and the requirements served are met |
| D172 | #281 | The guide of the API keeps paths that run, each request with its answer; lists of errors are left to the document of the API | A script sends every request of the guide; a list of errors written by hand goes stale |
| D173 | #282 | The threat model is `docs/threat-model.md`, in English, with threats `TM-nn` and boundaries `TB-n`; it states no count by identifier for the checker of the artifacts and cites files, never line numbers | It is a page of the whole project; `TM` is not a kind the checker knows, and a line number moves with each change of the file |
| D174 | #282 | A threat has one of three states: treated (closed issue or record, and the file or test that keeps it), accepted (where the owner accepted it) or open (an open issue); a threat treated in part is two rows | One state for each row can be checked by command; an open point is not an acceptance |
| D175 | #282 | The progress of Milestone 2 is in `docs/milestone-2/roadmap-andamento.md`, with tasks numbered from T58 | A session needs one page to resume from, and the one of Milestone 1 is a record that closes; "T9" keeps one meaning |
| D176 | #305 | Chosen by the owner on 2026-12-29: no approval is asked on a pull request, and what is left of the gate of `main` (RK-33) is accepted | A one-person project: there is no second reviewer. Not chosen: asking for an approval, or a further control over changes to the gate itself |
| D177 | #305 | Chosen by the owner on 2026-12-29: a secret in a form that the scanner does not know (RK-11) is accepted | He took the recommendation put to him; the known forms stay refused. Not chosen: a further check for other forms |
| D178 | #308 | Chosen by the owner on 2026-12-29: the Azure environment is turned off and nothing is deleted; the owner is warned one day before the database turns itself on again, 7 days after the stop | Nothing has to be created again, and the disk and the registry stay within the 12 free months. Not chosen: removing everything |
| D179 | #308 | Chosen by the owner on 2026-12-29: until the migration, what was checked at the public URL after the deploy is checked on the local Compose stack, before the merge | Everything works locally first and the cloud comes at the end; nothing answers at a public URL meanwhile |
| D180 | #308 | Chosen by the owner on 2026-12-29: a Milestone 5, Migration to Azure, after Milestone 2 is tested and #48 is done, with the resources in Terraform, and before Milestone 4. #23, #25, #30, #40, #166 and #304 are moved to it, and #308 and #309 are created in it | The cloud work of the issues stays in one place, so that none of it is lost. #24, #56 and #57 stay in Milestone 1 with their local part |
| D181 | #26, #29, #30 | Chosen by the owner on 2026-12-29: Keycloak is the local identity provider now; the provider of the published environment is chosen in the migration (#30); everything runs locally and at no cost, with nothing created or turned on in Azure; only a person who signed in registers as a driver, once and for themself | Prices and limits read today would be old by the migration. Not chosen: naming the published provider now |
| D182 | #26 | A role reaches the API in one claim at the top level of the access token, `roles`, a list with `admin` and `driver`; the API reads the name from a setting, and the token names `moto-rental-api` as its audience (ADR 0003) | The API does not learn which provider wrote it. Not chosen: the nested place of Keycloak (`realm_access`), and roles by client |
| D183 | #26 | Who creates an account gets the role `driver` by itself and nobody gets `admin` by signing up; the two people of the demonstration come from the realm file; locally an access token lasts five minutes and one client uses the password grant (ADR 0003) | #27 needs a token with no browser; the grant is a deviation from RFC 9700, on a client of the machine only. Not chosen: the API giving roles through the administration of Keycloak, and no role for drivers. Confirmed by the owner on 2026-12-29: a new account becomes a driver and never an administrator, and the password grant is only local. The other parts were not asked |
| D184 | #39, #312 | Chosen by the owner on 2026-12-29: the Redis cache (#39) is deferred, and #312 makes the list of the available motorcycles cheaper first, by an index and a simpler total. #39 comes back if the target of 100 ms is missed even after #312 | [Measured](milestone-2/039-redis-cache/measurement.md): with 300 motorcycles the list meets the target, and in the database alone the two changes were about 13 times faster at 100,000. When #39 comes back, its cache of the plans is looked at again: they read no database and answer in 0.1 to 0.2 ms. Not chosen: starting #39 now |
| D185 | #44 to #48 | Chosen by the owner on 2026-12-29: Milestone 3 (Terraform and local Kubernetes) is no longer optional | Milestone 5, the migration to Azure, depends on it (D180) |
| D186 | #27 | Taken in the work, by the recommended option of ADR 0003, and told to the owner on 2026-12-29, that the passwords are random in `.env`; the owner asked for no change: the versioned realm file names the two test people, their roles and that they are for tests, and `init-env.sh` makes their passwords | The repository is public, and question 12 of the threat model asks for no versioned credential. The third criterion of #27 is met in part (PA-94). Not chosen: the passwords in the realm file |
| D187 | #84 | One home for each fact of the architecture: `docs/architecture.md` has the running parts, the local deployment, the tables, the endpoints and the qualities, and links the pages that have the rest. It is in English, cites files and never line numbers, and states no count by identifier | Three pages about architecture would repeat each other, and a line number moves with each change |
| D188 | #84 | The architecture overview describes the local stack, as it is and as Milestone 2 leaves it; the cloud is only linked | Everything is local first and Azure is Milestone 5 (D179, D180, D181) |
| D189 | #84 | No checked file with the document of the API and no separate contract test: the choice of the LCO gate is kept, and looked at again in the plan of #31 | `ApiDocumentTests` already fails on a new or removed operation or field, and no client exists yet. Not chosen: the generated document as a versioned file |
| D190 | #85 | A system use case describes the platform as Milestone 2 leaves it: what the code does not have says "planned (#n)", an open choice says "decided in #n" and takes no side, each flow has a label, and an exception gives the status and the sentence the API answers today | The prototype and the test cases need the target; without the mark a reader would take it for what exists. Not chosen: only what the code does today |
| D191 | #85 | 19 system use cases, 15 detailed and 4 in one line (correct a plate, remove a motorcycle, store a notification, follow a request) | The 15 are what the screens, the payment and the live updates of Milestone 2 need. Not chosen: every one detailed, and one for each endpoint |
| D192 | #85 | The use case points stay as the estimate of 2026-12-22; the recount with the system use cases is told in a dated note, with the weights that would change | A transaction is a step or an exception (D10), a number that grows when a refusal is written in more detail, not when the product does. Not chosen: replacing the total |
| D193 | #27 | The accounts of Keycloak live in a database of their own in the PostgreSQL of the local stack, created at each start when it is missing | The accounts last exactly as long as the drivers, and one command erases both. Not chosen: a volume of its own, which one prune could erase alone; a script of the image of PostgreSQL, which runs only on an empty volume |
| D194 | #27 | The issuer of the local tokens is `http://localhost:8180/realms/moto-rental` for everybody, and who is inside the network of Compose reads the keys at `http://keycloak:8080` | The browser and the API reach Keycloak by different addresses, and the token has one issuer. #28 gives the API the two addresses apart |
| D195 | #86 | One functional test case for each flow of the 15 detailed system use cases: the main flow, each alternative and each exception. The shared refusals get no case; one table points each to the test that proves it | The criterion says one case per flow, and the exceptions are what the screens have to show. Not chosen: main and alternative flows only; the shared refusals repeated in each use case |
| D196 | #86 | A case is one row at the level of the platform, what is answered and what is stored, with a state: automated, partly automated, no test or planned (#n), or checked by a script when no .NET test reaches it. What the screen shows is left to #88 | A test of a part of a flow is not proof of the flow; without "partly" the page would claim more than the tests do. Not chosen: automated or not |
| D197 | #86 | The page lists the cases each open issue should receive and the missing tests of what is built, for the owner to approve. No issue is edited and no test is written | It is what the issue leaves out of its scope. Not chosen: edit the issues at once |
| D198 | #28 | The API is closed by default: an endpoint with no mark asks for a signed-in caller. Public are `/health`, `/health/ready`, the plans and, where it is turned on, the document of the API; `/health/outbox` is of the administrator. Who signs up has the role `driver`, and the 409 that says a company number or a licence is registered stays (PA-97). An administrator reads drivers and rentals, and does not sign up, rent or return for a driver | Forgetting a mark must not open an endpoint. Not chosen: the available motorcycles open to everybody (they show plates, and the query is the heaviest); one sentence for every refusal of the sign-up, which stops telling what to correct; the administrator doing everything |
| D199 | #87 | The prototype of the screens is in English and shows a sentence of the API as the API writes it; where that sentence speaks of the protocol, or none exists yet, the screen has words of its own, marked in its README. The language of the real screens is PA-98 | The repository, the artifacts and the refusals are in English, and a refusal has no code to translate by. Not chosen: Portuguese, which would show English refusals or invented translations |
| D200 | #87 | The prototype is one page with plain scripts and no dependency, opened by a double click. Each state has a name and an address; what is typed is not read, the main button leads to the success and every other state is chosen in the bar of the prototype | #88 can point to a state by its name, and there is no rule to keep equal to the API. Not chosen: Angular with a fake backend, a page that applies the rules, one file for each screen |
| D201 | #87 | PA-92 and PA-93 are shown with a switch between their options and neither is settled; the other open choices show the simplest reading, marked "Not decided". The panel of SUC-19 is not drawn | The owner answers while looking. SUC-19 belongs to the operator, and its panel is chosen in #41 and #43. Not chosen: drawing only the recommended option |
| D202 | #28 | A token is believed by its signature, issuer, audience and expiry, with 30 seconds of tolerance between clocks; the setting `Authentication:Issuer` decides alone which issuer. Keys that cannot be read answer 500: a call to the provider ends after 5 seconds and the request stops waiting after 10. A public endpoint does not read the token | The default tolerance of .NET, 5 minutes, doubles the life of a token; the library alone also accepts the issuer of the document of the provider; with 401 a person with a good token is told to sign in again at a provider that is down. The owner was not asked about the 30 seconds |
| D203 | #28 | The entry of a request in the log says who called, by the `sub` of the token, and nothing else of the person. The scripts that start the API with no Keycloak use a small test issuer in Node (`docs/tools/test-issuer.mjs`) | An opaque id tells who did it with no personal data. Not chosen: a table of audit; a setting that turns the protection off, which is what could be left on by mistake |
| D204 | #88 | The end-to-end test runs in one browser engine; which one is chosen in #38. Other browsers and screen sizes stay a declared gap | The option recommended by the test plan: one person maintains it, and no requirement names a browser. Not chosen: two or three engines, which multiply the time and the failures of the pipeline |
| D205 | #88 | One UI test case for each state of the prototype and one for the menu of each role. A state of an option that was not chosen keeps its case, marked as not automated | The criterion asks every state, and the case says why no test of the real screens comes from it. Not chosen: leave those states out; one case for each walk |
| D206 | #88 | A case of the sign-in and of the menu is a component test of #32, and a state that changes by itself is one of #70; the rest goes to the issue of its screen | #32 builds the sign-in and the signed-in shell, and #70 the live channel. Not chosen: leave the states of the sign-in with no test of their own |
| D207 | #29 | A driver is tied to the person who signed up by the `sub` of the token, stored in `Drivers.Subject`: written once, with a unique index, and empty in the drivers stored before | One read and no new table; the issuer is always the same, and an e-mail proves nothing locally (ADR 0003). Not chosen: a table of people; the `sub` as the key of the driver; the e-mail |
| D208 | #66 | A charge is identified by its rental and asked for with a request that can be repeated; only 422 ends the attempts. The confirmation is one kind of event, `payment.confirmed`, signed with its id and the time of the attempt, with 5 minutes of tolerance. The platform answers 2xx when sending again would change nothing, and an error otherwise ([ADR 0012](adr/0012-payment-events-and-live-updates.md)) | A lost answer cannot become two charges, and a wrong setting that is corrected needs no hand work. Not chosen: a new id for each attempt; an `Idempotency-Key` that expires; a second kind of event |
| D209 | #66 | A payment is `Waiting`, `Paid` or `Refused`, apart from the state of the rental. With no confirmation it waits with no end and the platform asks for the same charge each hour, which makes the provider send its event again. Only a signed event marks it as paid | One way to paid. Not chosen: giving up after some days; marking as paid by the answer of the charge; marking by hand |
| D210 | #66 | The live channel is SignalR over WebSocket only, with one address for each role; each change is a row stored in the commit of its fact, and every instance reads the new rows each second. The messages are hints, and the state is read by the API at each connection. An exception to D91: the API reads in the background, only while somebody is connected (PA-105) | A notice never delays or refuses a request. More is built than anything measured asks for (PA-105). Not chosen: polling; server-sent events; plain WebSocket; `LISTEN` and `NOTIFY`; Redis; Azure SignalR Service |
| D211 | #29 | The key of idempotency counts for one person: the `sub` enters the hash of the scope. An answer stored before is given to nobody ([ADR 0009](adr/0009-idempotency-key.md)) | ADR 0009 left the caller for when a sign-in exists. The table does not change |
| D212 | #29 | The code of a driver (`Identifier`) is its `Id` as text, made by the platform. An `identifier` or a `driverId` that a client of before sends is ignored | It carries out the answer of the owner to PA-92 with no new query and no rule of uniqueness. Not chosen: a short code or a sequence, which tells how many drivers exist |
| D213 | #29 | A driver finds their registration at `GET /api/drivers/me`, for the role `driver`. The list of the rentals of an id that no driver has answers 404, and not an empty list | With an empty list, an id of another driver would answer apart from one that does not exist. Not chosen: the `sub` accepted at the address of the id; 200 with nothing |
| D214 | #29 | Who has the role `admin` reads any driver and any rental; the photo, the rental, the simulation and the return are only for the driver themself, also for who has both roles | It keeps D198: the administrator does not act for a driver. Not chosen: a filter of the framework, which does not know the record; a global filter of EF Core, which hides rows from the checks of the documents |
| D215 | #66, #69, #70 | Chosen by the owner on 2026-12-30: a rental never paid blocks nothing in Milestone 2 (PA-104). The live channel stays, with the exception to D91 (PA-105), in two steps of #70, each measured: the screens first read the state from time to time, then are told by the channel and keep reading as a reserve, more spaced. The 5 s and the 60 s are choices, not of the owner and not measured | A lost notice costs one question, and the two ways can be compared by a number. Not chosen: a block of a new rental while one is unpaid |
| D216 | #67 | The payment simulator is a sixth project that references no other and that no project of `src/` references, with a target of its own in the same Dockerfile; its tests are in the two test projects that exist (principle 9 of [ADR 0005](adr/0005-architecture-principles.md)) | One language, one suite and one coverage. Not chosen: a Node program; endpoints inside the API, a sender controlled from inside; a test project of its own, one more step in the pipeline |
| D217 | #67 | Its controls answer at an address apart: two web servers in one process, each with its port and its secret (8090 for the charges and 8091 for the controls, on the machine only) | Who reaches the charges does not reach the controls (TM-50). Not chosen: one server with two paths; one server that tells the ports apart by the header `Host`, which the caller writes; a second program |
| D218 | #67 | The charges are kept in memory only, and the id of the event is made from the id of the rental, so it is the same after a restart. After one, the platform is answered 201 again, an event on its way comes back with the next request of the platform, and a refused charge is forgotten (PA-107) | F6 and F18 of [ADR 0012](adr/0012-payment-events-and-live-updates.md) still hold. Not chosen: a file for each charge; a database. Both only save a wait of up to one hour in a simulator |
| D219 | #67 | A test chooses one mode of delivery at a time, for all charges, until it is changed (`PUT /mode`) | Not chosen: a switch for each behaviour, with combinations nobody asked for; a mode by rental or amount, refused by the record; a mode that ends after one use, which two charges compete for |
| D220 | #29, #67 | Chosen by the owner on 2026-12-30: the drivers stored before the sign-in stay with no person, seen only by the administrator (PA-103). For now nothing checks that the company number and the licence of a sign-up are of who sends it, looked at again before real people use the platform (PA-106). The payment simulator forgets its charges when it restarts (PA-107) | Nothing more is built. Not chosen: an endpoint that ties or returns for such a driver; an approval of each driver by the administrator, or an outside check of the number; a file or a database for the charges |
| D221 | #24 | `Storage:Provider` is `Folder` or `AzureBlob`, and absent means `Folder`. The Compose file uses `AzureBlob` with the emulator Azurite. `/health/ready` does not ask the storage (PA-108) | The scripts that start the API with no emulator keep working, and the API serves everything else with the storage down. Not chosen: the emulator always needed; no default, with which the same scripts and the templates of `infra/` change |
| D222 | #24 | A photo that takes the place of another removes every photo that the driver had before it, after the save. The driver has a row version: of two photos sent together one is stored and the other is refused with the 409 that exists ([ADR 0006](adr/0006-concurrency.md), PA-109) | What a failure left goes with the next photo, with no scheduled job. Without the version, a removal could take the photo that the driver has. Not chosen: a lock of the row, which holds a transaction while 5 MB travel; a rule of expiry of the storage, which would remove the current photo too; one fixed name for each driver |
| D223 | #24 | The first bytes have to be of the format of the extension: PNG, BMP or JPEG. The database keeps the name of the photo, and the API answers the address of its own endpoint, which reads the photo for the driver and for the administrator. The links to the temporary folder become null in the migration. A size is written in MB or KB | The storage stays private and the check of #29 decides at each reading. Not chosen: a signed address of the storage, which whoever has it reads until it expires |
| D224 | #327 | `X-Content-Type-Options: nosniff` on every answer; `X-Frame-Options: DENY` and a `Content-Security-Policy` only on the addresses under `/swagger`, the one page a browser renders | Not chosen: the policy on every answer (an answer in JSON runs nothing, and the issue asks it for the page); a package of security headers |
| D225 | #327 | The policy of that page: its own files, images in `data:` too, the one style written inside it (the colours of the logo of Swagger UI, by its hash) and a call to the origin of `Swagger:TokenUrl`, where the sign-in asks for the token; nothing else, with no `unsafe-inline` and no `unsafe-eval` | Loosened only for a violation seen in a browser: the logo was the one (#327). Not chosen: `unsafe-inline`, which would allow any style; leaving the logo without its colours. A new version of Swagger UI that changes that text needs the new hash |
| D227 | #89 | A collaboration enters when a part other than the API and PostgreSQL takes part in it, now or in Milestone 2: seven of them, and ten use cases stay out, each with its reason. The registration of a motorcycle and the start of a rental are two collaborations, and the return with its payment and its live update is three, cut where one process stops and another starts by itself | Only the registration stores an event today, and one drawing of the whole return would have hidden the points where the work waits. Not chosen: the three of the issue as they are named; one for each use case |
| D228 | #89 | The items are `COL-01` to `COL-07`, a kind of `check-artifacts.mjs` that must trace to a `SUC-`. The page describes the platform as Milestone 2 leaves it, and each range of steps says `exists`, with its file, or `planned`, with its issue | The pipeline keeps the first criterion of the issue. Not chosen: no identifier, which leaves nothing for #320, #68 and #69 to point to |
| D229 | #89 | The page of the collaborations is the home of the ports, of the order of the calls and of the states of a rental. The states of a payment and the error contract are there in the shortest form, and their home stays ADR 0012 and ADR 0007 | Nothing is written twice as if it were two sources, and a script compares what is repeated with its home |
| D233 | #31 | The types of the client of the front end are written by hand, one operation at a time, by the issue that uses it. D189 is kept: no checked file with the document of the API and no contract test here; #33 looks at it again | `/health` is the only call, and it is not in the document of the API, so nothing generated would be used. Not chosen: generating the types of every operation now, with a versioned document and one more check in the pipeline |
| D234 | #31 | The page is served by nginx in a container of its own, reads its configuration at run time and calls the API directly, at another origin. It sends a strict `Content-Security-Policy`, `nosniff` and `X-Frame-Options: DENY`; the styles are in `styles.css` and not in the components | The issue asks the API to accept that origin. Not chosen: nginx passing `/api` to the API, which gives every visitor one address in the limit of requests; the API serving the files; the address fixed in the build. A style in a component is written inside the page, which the policy refuses |
| D235 | #31 | Vitest, which the CLI brings, and angular-eslint with its accessibility rules. The pipeline has a job of its own, "Front end": install, audit of what reaches the browser, lint, tests, build | Not chosen: Karma or Jest; steps inside "Build and test"; the audit of the tools of the build in the job, whose advisories would stop unrelated work |
| D236 | #32 | The tokens stay in the memory of the page, never in a storage of the browser. `sessionStorage` keeps two things with no token: what the code flow needs while the person is at the provider, and a mark that this tab was signed in. After a reload, a tab with the mark goes to the provider with `prompt=none` and comes back signed in, to the same address, with nothing typed. Signing out clears the page first and then ends the session at the provider, whose address takes the ID token (`id_token_hint`) and no other | A script in the page, or who opens the tools of the browser, takes a token from a storage with one line. Not chosen: `sessionStorage` and `localStorage`; a server of ours with a cookie no script reads, the strongest, which needs a server between the page and the API and is looked at again in #30; a hidden frame of the provider, which the policy refuses. The comparison is in the [plan](milestone-2/032-angular-login/plan.md). TM-46 |
| D237 | #32 | `oidc-client-ts` 3.5.0 (2026-03-13, Apache 2.0, no peer dependency, brings only `jwt-decode`), behind a port of our own. The token is renewed only when the API answers 401, with the refresh token, one renewal at a time | It has no tie to a version of Angular or to one provider (driver 4 of ADR 0003), and its storage is chosen by us. Not chosen: `angular-auth-oidc-client` and `angular-oauth2-oidc`, whose major has to follow Angular's; `keycloak-js`, tied to Keycloak while #30 has not chosen; writing the protocol ourselves. A timer that renews by itself was not chosen: it keeps the session of an absent person alive, and FT-004 asks for the 401 |
| D238 | #32 | The page asks the provider for its document, with 5 s of limit, before it sends the person there. The issuer is a setting (`OIDC_ISSUER`), and the policy allows calls to that address and what is under it; the name of the client, `moto-rental-web`, is in the code | Without the question, a provider that is down shows the error page of the browser and not UT-005. One setting feeds the page and the policy, so they cannot disagree. The name of the client becomes a setting in #30 if the published provider needs another |
| D239 | #57 | A rental of a driver who has not sent the licence photo is refused with 409 and "The photo of your driving licence was not received. Send it before renting". It is told after the registration, the category and the active rental, and before what is wrong with the motorcycle | Every rule of the driver is a 409 (ADR 0007), and what the driver cannot solve comes first. Not chosen: 422, which here is a key reused with another body; 400, a mistake in a field |
| D240 | #57 | Every answer that carries a driver has `cnhImageReceived`, true when the database has the name of a photo | The storage is not asked: no trip more, and a rental does not depend on it |
| D241 | #57 | The photo is asked only when a rental is created. An active rental with no photo is read, simulated and returned, and a driver stored before gets no exemption | Refusing a return would keep a motorcycle from coming back |
| D245 | #303 | Chosen by the owner on 2026-12-30: the rule of a return stays. The driver confirms their own return, and one registered before its day charges the amount of the declared day, as the simulation does. D136 stays, and so does what D47 kept: a return on the day the rental is created, with a later date. The limit is accepted: nothing checks that the motorcycle came back, so with a later date, or with the date of today and the motorcycle kept, the days after it are not charged and the motorcycle is free for another rental. To look at again before real people use the platform (RK-32, TM-14) | The scenario is fictional and no code changes, so the demonstration still fits in one visit. Not chosen: the administrator confirms the return, the only option that closes both forms, at the cost of a new issue, one more screen and a driver who waits, with #37 and #320 waiting for it; only the date of today, which closes the first form alone and leaves no rental and return in one visit |
