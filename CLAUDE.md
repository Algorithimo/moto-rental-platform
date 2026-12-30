# Working rules for this repository

These rules apply to anyone, human or AI assistant, planning or implementing work here. They take precedence over personal defaults.

## This file evolves

This file is the onboarding document of the project and is read in full at the start of every session. It grows with the work:

- When an obstacle costs time and can happen again, record it under "Known hurdles" of the guide of its area, with its solution, or here when it can hit any task ("Read before you start" names the guides), in the same pull request as the issue where it appeared.
- When an issue settles a way of doing something, record it under "Patterns", and a command under "Commands", in the same way.
- Record only what cannot be learned by reading the code. Principles and commands belong here; inventories of classes do not, because they go stale. Long explanations go to `docs/` with a link.
- The repository is public. Facts about one person's machine go to `CLAUDE.local.md`, which is not versioned.
- How to carry this setup to another repository is in [docs/readme-claude-setup.md](docs/readme-claude-setup.md); update it when the structure changes.

## The project

A motorcycle rental API that started as a back-end coding challenge and is being evolved into a published full-stack product. The goal, the phases and the order of work are in [docs/roadmap.md](docs/roadmap.md); what the code does today, with its actors, business rules and known divergences, is in [docs/process.md](docs/process.md). Its parts, tables and endpoints are in [docs/architecture.md](docs/architecture.md). The requirements are numbered in [docs/requirements-specification.md](docs/requirements-specification.md), the risks in [docs/risk-analysis.md](docs/risk-analysis.md), and the kinds of test and the quality gate in [docs/test-plan.md](docs/test-plan.md). The scenario is fictional; what is built is real. Never write invented usage numbers as if they were results, and keep public text free of the name of the company that issued the challenge.

State on 2026-12-30 (it started from the diagnosis of #1, [docs/diagnosis.md](docs/diagnosis.md), a record of the code of 2026-12-22 against the six steps of the goal, with file and line): .NET 10 solution (LTS, since #4; the SDK is pinned to 10.0.x by `global.json`) in `MotorcycleRental/` with six projects. `Api` (controllers, startup) and `Infrastructure` (EF Core with PostgreSQL, RabbitMQ, file storage) depend on `Application` (services, validators) and `Domain` (entities, value objects, pricing rules); `Domain` depends on nothing. `Worker` (since #22) is a process with no HTTP endpoint that hosts, on the same `Application` and `Infrastructure`, the dispatcher of the outbox and the consumer of events; since #56 the API only stores the events. `PaymentSimulator` (since #67) plays the payment provider, with no real money: it shares no code with the others, and the platform does not talk to it yet (#320, #68). Registration, sign-up, rental and return work as code; unit tests cover the rental and return rules (#5), the value objects, the request validators and the use of the clock (#6); integration tests run the API in memory against PostgreSQL in a container (#7) and the motorcycle event through RabbitMQ in a container (#8); a CI workflow builds and runs the whole suite on every pull request and push to `main` (#9); the API and the worker have container images (one Dockerfile, a target for each) and are services of the Compose file, checked by a smoke test in the pipeline (#11); what the API does at its start is chosen by settings, and the versioned settings carry no credential (#15); the licence photos are kept in an emulator of Blob Storage, one for each driver, checked by their content and read back by the driver and the administrator (#24); a driver rents only after sending it (#57); Keycloak, the local identity provider, is a service of the Compose file with two test people (#27), and the API believes only a token of it: closed by default, a role for each endpoint (#28). A driver is the person who signed in and reaches only what is theirs; the administrator reads any (#29). The front end (#31) is the Angular 21 application of `web/`, the service `web` of the Compose file, served by nginx at `http://localhost:4200`: a person signs in through Keycloak and sees the areas of their role (#32): the administrator lists and registers motorcycles (#33), the other screens are still to come (#34 to #37), and `/status` says whether the API answers. The published environment on Azure is turned off since 2026-12-29 until Milestone 5 (migration to Azure). The README states only what the code does, each claim with its file (#3).

## Read before you start

The commands, patterns and hurdles of each area are in its guide. Open the one of your task first; the ones below are for every task.

| When the task | Read |
|---|---|
| touches Azure or a deploy, or is checked at the public URL; adds a migration; adds or updates a package; measures the response time or may change it | [docs/guide/cloud.md](docs/guide/cloud.md) |
| writes an integration or an architecture test; changes the domain or what the API answers; touches the front end (`web/`); runs the API, the worker or the containers; adds a project or a package; checks code written by an agent; closes a milestone | [docs/guide/testing.md](docs/guide/testing.md) |
| changes the pipeline | both of the above |
| plans any of #26 to #30 (read it before writing the plan), or changes who may do what, a component or a boundary of trust | [docs/threat-model.md](docs/threat-model.md) |
| changes a page, a diagram, the roadmap, a checker of `docs/tools/`, the planner or its guard | [docs/guide/pages.md](docs/guide/pages.md) |

## Commands

Run from the repository root. Each command was run and worked on the date shown; update the line when it changes.

| Purpose | Command | Checked |
|---|---|---|
| Build | `dotnet build MotorcycleRental/MotorcycleRental.sln` | 2026-12-24: 0 errors, 16 warnings with `--no-incremental` (an incremental build reports 0 warnings, because nothing is recompiled) |
| Test | `dotnet test MotorcycleRental/MotorcycleRental.sln` (the quality gate until #9; save the output in `evidence/`). Docker must be running: the integration suite starts its own containers of PostgreSQL, RabbitMQ and the photo storage and removes them | 2026-12-30: 754 unit and 782 integration pass |
| See the checks of a pull request | `gh pr checks <number> --watch` | 2026-12-29: the six checks then required by `.github/rulesets/main.json` are listed and pass; the file asks for seven since #31, "Front end" the seventh, applied right after its merge |
| Unit and architecture tests (no Docker) | `dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests` | 2026-12-30: 754 pass |
| Write the local passwords | `bash MotorcycleRental/init-env.sh` writes `MotorcycleRental/.env` (ignored by git) with a random password for each local service and test person, the secrets of the payment simulator and the key of the photo storage; in a file that exists it adds only what is missing. Every Compose command needs it, so run it again when one says so | 2026-12-30 |
| Lint, test and build the front end | In `web/`: `npm ci`, `npm run lint`, `npm test`, `npm run build` | 2026-12-30: 229 tests pass, lint and build exit 0 |
| Start everything in containers | `bash init-env.sh` and then `docker compose up -d --build --wait`, in `MotorcycleRental/`; the API answers on port 8080 as Production, with the migrations at start, Swagger and RabbitMQ turned on by settings in the Compose file, and Keycloak on port 8180 | 2026-12-29: exit 0 in about one minute with the images already there |
| Get a token of a test person | `bash MotorcycleRental/get-token.sh admin` (or `driver`), with the stack up; `--claims` prints the content instead | 2026-12-29: `roles` is `["admin"]` and `["driver"]` |
| Check the code references of a page | `node docs/issues/001-diagnosis/check-references.mjs [page ...]` (with no page given, it reads `README.md`, `CLAUDE.md`, `docs/`, its guides, ADRs and milestone folders, as the pipeline does); read the printed lines against the text, because an existing line is not yet the right line | 2026-12-30: 169 references, 0 broken |
| Check the artifacts of the method | `node docs/tools/check-artifacts.mjs` (identifiers, references between pages, stated counts, traces; exit code 1 on a problem) | 2026-12-30: BR 22, UC 15, FR 34, FT 119, NFR 16, DR 5, RK 46, SUC 19, UT 106, COL 7, 0 problems. A page owns a kind of identifier when it states "Counts by identifier: UC 15"; rows of other pages that open with that identifier are references |
| Check the form of a plan | `node docs/tools/check-plan.mjs docs/milestone-N/<folder>/plan.md` (the approach line and the sections it asks for, not their content; exit code 1 on a problem; the pipeline runs it on the plans a pull request adds) | 2026-12-27: the plan of #201, 0 problems |

## Patterns

- External services sit behind an interface of the application (`Application/ExternalServices`: `IMessagePublisher`, `IStorageService`, `IRetryService`); a new provider is a new implementation, selected by configuration. Only repositories and the unit of work are interfaces of the domain (principle 8 of ADR 0005, enforced by a test).
- The front end reads its configuration when it starts (`/config.json`, which nginx answers from the environment), never from the build. Its styles are in `web/src/styles.css` and not in a component, which Angular writes inside the page and the policy refuses. A new address that the page calls enters `connect-src` of `web/nginx.conf.template`. When two settings have to agree (the address in `/config.json` and the origin the API accepts, for example), the smoke test gets a check that compares them (#31).
- The tokens are in the memory of the page and in no storage (only the ID token leaves it, in the address of the sign-out), and `Session` (`web/src/app/auth/session.ts`) is the one place that has them (#32). A new screen is a route with a role inside the shell (`web/src/app/area/areas.ts`, from which the menu is made too); it does not treat 401 or 403, which the interceptor does, renewing the token once for all the requests that wait; a renewal that the provider refuses or does not answer ends the session in the page (PA-119). It reads any other error with `api/refusal.ts`. The rules of a form are a copy of the ones of the API, whose sentences the browser check of the screen compares (#33). Only `oidc-provider.ts` imports the library of the protocol. A test makes its token with `auth/testing.ts`: a written one is refused by the gate.
- The fixtures of a test of a screen are a real answer of the API, the envelope of a success (`success`, `data`, `message`, `errors`) included: the type of `http.get<T>` checks nothing, and tests written from the type agree with the mistake of the type (#33). A new screen is also run against the running API before it is called done.
- What the platform does with an event is a handler of the application with no type of a broker (`Application/Notifications`); the consumer of a transport only reads the message and calls it. A handler is safe to call twice with the same event: it checks the id of the event, and a unique index is the guard when two deliveries arrive together.
- An event is stored by the use case, in the same commit as the fact it tells (`_unitOfWork.Outbox.AddAsync(... .ToOutboxMessage())`), and never published by it: the API only records, the worker sends (`AddOutboxDispatcher`) and consumes (`AddMotorcycleEventConsumer`), and the publisher is registered only there. A new event needs a line in `Application/Outbox/StoredEvents.cs`. Delivery is at least once and in order, one dispatcher at a time; a publisher returns only when the broker confirmed ([ADR 0008](docs/adr/0008-transactional-outbox.md)). Where no worker runs, events wait.
- The payment simulator (`src/MotorcycleRental.PaymentSimulator`) is written as a program of somebody else: no reference in either direction (a test keeps it), and what the platform needs of the contract is written again on its side, from [ADR 0012](docs/adr/0012-payment-events-and-live-updates.md). What a test changes in it is at the port of the controls, never at the one of the charges, and it stays out of the network of the client agent (#67).
- The licence photos are behind `IStorageService`, chosen by `Storage:Provider`: `Folder`, the default, or `AzureBlob`, what the Compose file uses with the emulator. The order of `DriverService.UpdateCNHImageAsync` is what keeps one photo for each driver: list what is stored, upload, save, and only then remove what was listed. A refusal removes only the photo just sent; a failure that does not say whether the save was made removes nothing, and the next photo cleans. It holds because the driver has a row version: without it a removal could take the current photo. The save is outside the retry service, and what the database keeps is the name, never an address (#24).
- A list answers `PagedResult<T>` (`items`, `page`, `pageSize`, `total`), takes `PageRequest`, whose validator its service receives, and is cut in the database by `ToPageAsync` (`Infrastructure/Repositories/Pages.cs`), which asks for an ordered query: give it an order with no ties (#207).
- Application services return `ApiResponse<T>`. Everything that is not a success becomes HTTP in one class, `Errors/ErrorAnswer.cs` of the API: problem details, with `errors` by field or a `detail` ([ADR 0007](docs/adr/0007-error-shape-and-status-codes.md)). No controller or middleware writes a refusal of its own; a creation is answered with `HandleCreation` (201 and `Location`).
- A use case that can be refused by an exception runs inside `ExpectedRefusal.HandledAsync` and lists what it expects (`Rule`, `LastGuard`, `Conflict`, `DeletedMeanwhile`); what is not in the list leaves the service, and the error middleware answers it by its type (409 for a rule or an invalid operation, 404 for a record not found, 500 for the rest, `ErrorAnswer.From`; a `BadHttpRequestException`, which comes from reading the request and not from a service, keeps its own status), with an Error and its stack in the log and nothing kept under the `Idempotency-Key` (against ADR 0009); a status test does not tell; a service has no `catch`. A new pair of operation and exception takes a row in `EachOperationRefusalTests` (#280).
- A mistake in a request is told by field and all together: `RequestBodyFormatter` reads the body field by field and runs the validator over what it read. A validator is therefore called with fields missing, so the fields of a request are nullable and the validator says what is required. A value that the database would refuse (length, NUL character, amount) is refused by a validator or by the service, with the name of the field. Of a field sent more than once the last value counts, and each field is converted once (#212).
- The API is closed by default (#28): an endpoint with no mark asks for a signed-in caller, a new one takes `[Authorize(Policies.X)]` or `[AllowAnonymous]` and a row in `AuthorizationMatrixTests`, which fails without it. No setting turns the protection off: with no `Authentication:Issuer` the API does not start, and a script that has no Keycloak uses `docs/tools/test-issuer.mjs`. The log says who called by the `sub` of the token, and no name, e-mail or token (D198, D202 and D203; how to test it is in the [testing guide](docs/guide/testing.md)).
- The page of Swagger is served under a `Content-Security-Policy` that lets it load its own files, call the token endpoint and apply one style by its hash, the one of the logo (`SecurityHeadersMiddleware`, #327). The tests read the header, and none proves that the page renders under it: after an update of Swashbuckle, or for a new page that a browser renders, open it with the console of the browser open.
- What belongs to a driver is checked where the record is read (#29): the service receives a `Caller`, made by the controller with `User.Caller()`, and asks `Caller.MayRead(driver)` to read and `Driver.BelongsTo` to change; what is of another is answered as what does not exist, with the same sentence. An endpoint with an id that a driver may call has a row in `CrossDriverTests.Rows`, which fails without it. Who a driver is never comes from the body of a request.
- A result that is not a success states its kind (`ErrorKind`) where it is created; `ErrorAnswer` translates the kind only, never the words of a message. An unexpected exception leaves the service and is answered 500 by the error middleware. A place that answers 404 has a test of its own, seen failing when the kind is changed on purpose (#163).
- Business rules with invariants live in the domain (value objects such as plate, CNPJ and licence; pricing in `Rental`, with the prices of the plans in one catalogue, `Domain/Pricing`, that the calculation and the endpoint of the plans both read; the accepted formats of the licence photo), not in controllers, services or adapters. A rental is built only by `Rental.Create(driver, motorcycle, ...)`, which refuses what breaks a rule (the licence photo among them, #57, asked only here: an active rental with no photo is returned as any other); to rent, both are read by `WithPartiesAsync` with their active rental, and a reading by id or identifier brings none (#255). In a unit test about something else, `Support/Renting` gives one.
- Dates of the domain are days of the calendar: `RentalPeriod` removes the time of day and the time zone, and `Driver` does the same with a birth date, before it compares it. The day a rental is created, and the day a return is registered, are parameters of the entity, supplied by the service, so the rules are tested without a clock.
- "Today" is asked in one place: `TimeProvider`, through the extension `Today()` of the application layer. It is the day of the business, not of the machine (#180): the API registers a `BusinessClock`, whose local zone is the setting `Business:TimeZone`; a host that comes to ask the day registers it too (the worker does not ask, and has the clock of the system). A date sent with an offset is read as a day in that same zone (`SentDateConverter`). A test of a rule about the day gives the instant and the zone, never the ones of the machine; through the API it proves the rule with two zones, because one of them may be the zone of the machine. Validators and services receive the clock in their constructor; an entity receives the day as a parameter. Audit timestamps (`CreatedAt`, `UpdatedAt`, the time of an event) are not rules and read the system time. In unit tests the clock is `FixedClock` and the repositories are the fakes of `Support/`.
- Unit tests are named after the scenario they prove, in `MotorcycleRental/tests/MotorcycleRental.UnitTests` (xUnit v3). A test of behaviour that already exists starts green; it is then shown failing by changing the rule on purpose.
- The principles of the architecture are in [ADR 0005](docs/adr/0005-architecture-principles.md), each with the test that enforces it (`tests/MotorcycleRental.UnitTests/Architecture`). A new rule of structure is a new principle there and a new test, seen failing against a deliberate violation.
- What the API does at its start is a setting, never the name of the environment: `Messaging:Provider`, `Swagger:Enabled`, `Database:MigrateOnStartup` (the table is in the README). `/health` says the process answers; `/health/ready` asks the database and the configured broker; `/health/outbox` tells how late the outbox is and is never part of the readiness, because the API serves while nothing sends. Of the health addresses, only `/health` is outside the limit of requests (#209), except for a preflight, which counts there too (#232): a script that polls the other two spends the limit of its address. An endpoint outside that limit is outside the limit of size too, so it must not read a body (#256). A test of the start gets its own host from `ApiFixture.NewHost`.
- No credential in a versioned file: the settings files are guarded by `VersionedSettingsTests`, the Compose file reads `MotorcycleRental/.env`, and a test container makes up its secret at each run.
- A sentence of a refusal says what happened and what the customer can do; `RefusalSentencesTests` reads the texts of the compiled projects and refuses "An error occurred" outside the answer 500 (#181).
- The document of the API has one source for each thing (#133): its text is the XML comments of the actions, requests, answers and enumerations; only what `OpenApi/DocumentFacts` names is filled from the code, written there as `{{name}}` (plans and prices, photo formats, sizes, the page size, the notified year, the time zone, the date of the examples); the ages (18, 100), the lengths of texts, the digits of the company number and of the licence (14, 11) and the year 1900 are text in the comments, which no test of the document compares with the rule: change them together with their validator (and the domain rule, where there is one); a required field is asked of the validator, never marked with `[Required]`; the shape of the refusals and 413, 415 and 429 come from `RefusalDocumentation`, so an action declares only refusals of its own. A new endpoint with no description fails `ApiDocumentTests`.
- A rule that must hold under concurrent requests is kept by the database (a unique index, or the version of the row), not by a check in the service; `UnitOfWork` turns the violation into a business refusal with the same message as the sequential check ([ADR 0006](docs/adr/0006-concurrency.md)). Its test fires requests together against the real database (`ConcurrencyTests`).
- A rule about a motorcycle and its rentals is checked inside `IMotorcycleRepository.WithLockedAsync`, which locks the row before reading it with its active rental, and the removal inside `WithLockedForRemovalAsync`, which tells whether any rental exists ([ADR 0011](docs/adr/0011-motorcycle-row-lock.md)); a wait over three seconds answers 409. The creation of a rental takes no lock (#192): its foreign key meets the `FOR UPDATE` of the others, so neither is weakened. A test that forces the order of two requests holds the commit of one (`HeldTransaction`) until the other is seen waiting in the database; a test that awaits a second request while the first holds the lock waits for itself.
- A trip to the published database costs about 14 ms, because it is in another region: the time of a request is first the number of its trips. `RentalCreationTripsTests` lists the ones of the creation of a rental, exactly; when it goes red, look for a way to send the new command together with another before changing the list. A local time does not show this: `docs/milestone-1/192-rental-creation-time/measure.mjs` counts the trips and adds the distance (#192).
- An endpoint that must not be applied twice when a client repeats a request takes the mark `[Idempotent]` on its action, and nothing else ([ADR 0009](docs/adr/0009-idempotency-key.md)): `IdempotencyMiddleware` claims the `Idempotency-Key`, runs the endpoint with the answer written to memory, keeps every answer below 500 and replays it, and the document describes the header. Before marking an endpoint, look at what its answer holds: it is stored for 24 hours. A test about a client that leaves, or about an empty header, uses the real web server (`OnTheWebServer()` on the host of `ApiFixture.NewHost`): the one in memory ends the call only after the operation and drops empty headers.
- A request writes one entry to the log, at its end, and `RequestLoggingMiddleware` alone decides it (#210): a refusal by the limit writes none (one warning for each window), and an endpoint taken out of the limit of requests also stops writing its 200. An expected refusal is logged by its message and without the exception; what nobody expected keeps its stack (#256). A value of the request goes to the log through `LogValue.CleanAndCut`.
- An issue is planned by the agent `planejador` (`.claude/agents/planejador.md`), which has the skill `bdd-tdd` preloaded, or by whoever plans after invoking that skill by name: a skill is loaded only when it is invoked, and naming it here does not do that (#201). The form of a plan is checked by `docs/tools/check-plan.mjs`, in the pipeline for each `plan.md` a pull request adds. The guard of the agent (`.claude/hooks/planner-guard.mjs`) refuses a write outside the plan of an issue and sends the agent back, three times at most, while a plan it wrote fails; the hooks of an agent run only after the workspace trust dialog of the folder was accepted. The agent runs on Opus; asked for a new issue, it returns the text and whoever called it creates the issue.
- A pull request is refused by `.github/workflows/gate.yml` when a commit of it brings a secret or a password in a form the scanner knows (the examples of what passes are in RK-11), a path of a user's folder, text in UTF-16 with a byte order mark or a file that a `.gitignore` names, or when it adds a package or an action with a known vulnerability. The restore of "Build and test" fails on a vulnerable package too, direct or brought by another, also one nobody touched: the way out is in "When an advisory stops the pipeline" of the [cloud guide](docs/guide/cloud.md). An exception for a content goes only in `.gitleaks.toml`, with its reason, a path and a value; for a file name, in a line with `!` in `.gitignore`. Every commit counts, so a secret removed later is still refused. A redacted output of the scanner pasted as evidence is refused too (`Password=` followed by the word it prints): write `<redacted>`. A job renamed in a workflow is renamed in `.github/rulesets/main.json` too; how to do it, and the way out of a blocked merge, are in [docs/readme-claude-setup.md](docs/readme-claude-setup.md).

## Known hurdles

| Hurdle | Solution |
|---|---|
| Adding or removing a line in a source file moves every `path:line` reference to it in `docs/` (removing one `using` from `Program.cs` moved six). | After changing a file that the pages cite, run the reference checker for each page and read the printed lines. A second number written as "line N" or "lines N and M" is checked too and printed under the path before it, but the checker proves only that the line exists: moving the `path:line` references alone, by hand or by script, leaves these behind (#207). |
| A finding about an issue written from its title was wrong (#80 said #64 did not cover a case that its acceptance criteria name). | Before saying what an issue does or does not cover, read its body with `gh issue view`. |
| `docs/roadmap.html` does not discover issues: the list is embedded in the file and only open/closed status is read from GitHub. | When an issue is created, add it to `ISSUES` in `roadmap.html` at its place in the order of work, and update the phase row in `roadmap.md`. The pull request that closes an issue already adds its number to `SNAPSHOT.closed` (and the date) in `roadmap.html`: that saved status is what the page shows when GitHub does not answer. The pipeline checks it with `check-roadmap.mjs` ([pages guide](docs/guide/pages.md), #276). |
| A tool that rewrote every line ending made a change of three lines a diff of the whole file (#6, #64). | `.gitattributes` stores and checks out text as LF, so a CRLF written by a tool is not committed (except in a file with a lone CR, which git takes for binary and does not convert); the evidence folders of the issues are not converted (#274). A checkout made before keeps CRLF in a working file until git writes it again. A byte order mark is still content: after an edit, `git diff --stat` must show only the lines meant. `git config blame.ignoreRevsFile .git-blame-ignore-revs` makes `git blame` skip the normalizing commit (GitHub does it by itself). |
| In PowerShell, `bash` is the one of WSL and fails with "execvpe(/bin/bash) failed" when no distribution is installed (#59). | Call the bash of Git by its full path: `& "C:\Program Files\Git\bin\bash.exe" <script>`. |
| A rebase stopped with "Aborting commit due to empty commit message": the messages of the commits started with `#160`, and git reads a line that starts with `#` as a comment (#160). | Start a commit message with a word, not with `#`; to continue such a rebase, `git commit --cleanup=verbatim -m "..."` and `git -c core.commentChar=';' rebase --continue`. |
| A refusal of the database that Npgsql counts as passing (a lock timeout, `55P03`) reached `UnitOfWork` inside one exception more than a unique violation does, so a filter on `DbUpdateException` missed it and the answer was 500 (#188). | Filter `InvalidOperationException` whose inner exception is the `DbUpdateException`, and see the test red first. |
| The output of a failing test, pasted as evidence, held the full path of the local folder in every line of a stack trace: the name of the user of the machine and of the folder, in a public repository. The reviewer found it before the first push, and the commits of the branch were rewritten (#185). | Before committing evidence, search it for the path of the machine (`grep -rn "Users" docs/milestone-N/<folder>/evidence`) and replace the prefix by `<repo>`. A path that reached a pushed commit stays in the history. |
| Comments in two services said that a change to a rental of the record would refuse the save, and a plan of causes copied them; the save went through (#181). `DbSet.Update` on a record already tracked marks that record, not the related ones, so only its own removal conflicts. | Prove each cause with a test that reaches it before writing what it answers; a comment about concurrency is a claim. |
| A stricter rule in the constructor of a value object would have made drivers already stored unreadable: EF Core runs that public constructor at each read of a row, and the API answered 409 (#208). | Give the value object a private constructor with no parameters, which EF Core prefers, and prove it with a test that writes the old row by SQL and reads it through the API. |
| With coverage collection on, an architecture test failed only in the pipeline configuration: the coverage tool adds a reference to `netstandard` to the assembly it instruments (#9). Found by running the commands of the workflow locally before the first push. | Run a new pipeline step locally with the exact command first. A command piped to `grep` or `tail` hides its exit code: use `set -o pipefail` or read the summary line. |
| A value that starts with a slash is rewritten by Git Bash for any program, not only `az`: `gh workflow run ... -f health_path=/health-broken` sent a path of the local disk, and the run failed for the wrong reason (#17). | Prefix the command with `MSYS_NO_PATHCONV=1`; and read the line of the log of a failure seen on purpose, not only its colour. |
| After the machine shut down during a build, tests failed reading `appsettings.json` ("'0x00' is an invalid start of a value") and the index of a worktree was corrupt (#158). | Delete `bin/` and `obj/` of the solution and build again; rebuild a corrupt index with `git reset` (it keeps the working tree). |
| A commit made in a temporary clone carries the global e-mail of git, not the one set in the repository: the sample commits of #204 were pushed to the public repository with an address that was not meant to be there. | In a clone made for samples, set `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` to what `git config user.email` answers in the repository, and read `git log --format='%ae %ce'` before the first push. Rewriting the branch does not remove the commit: the pull request keeps it. |
| A commit cited in an `evidence/` folder written until the rewrite of 2026-12-30 is not found in a clone: it rewrote the history to correct the e-mail of the author, and the code of almost every commit changed. The pages were updated; the evidence is a record and was not. | Open the old code on GitHub, where the pull requests keep it, and find the new commit by its message and date. A clone or branch made before it is not merged or pushed: it would bring the old history back. |
| A folder of code named `home` made the gate refuse the pull request: the rule `machine-user-path` reads an import or a path of it as the folder of a user, and every commit counts, so renaming later does not clean the branch (#31). | Before naming a folder `home` or `users`, read the rule in `.gitleaks.toml`. A false positive takes an exception there, with the file and the value. |

## Method

The project follows a reduced OpenUP roadmap: 40 steps in four phases (Conception, Elaboration, Construction, Transition), with a development process and a test process in parallel that exchange artifacts. `docs/scope.md` lists the artifacts, complete and reduced, and `docs/milestones.md` records each go or no-go (both written by #76).

- Every artifact is derived from the previous approved one, never from memory, and ends with a traceability table. Counts stated in an artifact are checked by script before being shown: the page states them in a line "Counts by identifier: BR 22", and `node docs/tools/check-artifacts.mjs` compares.
- On 2026-12-22 the owner told the assistant to proceed with the recommended option of each artifact without waiting for an approval of each one. Such artifacts are marked "accepted under the owner's standing instruction", every decision taken inside them is added to the list in `docs/milestones.md`, and the owner confirms or rejects them together at the gate of the phase. The other stops below still apply.
- A phase ends in a gate decided by the owner: LCO (end of Conception), LCA (end of Elaboration), IOC (end of Construction). The quality gate of IOC is the whole suite green.
- The code and the backlog existed before the method was adopted, so Conception is written from the diagnosis of #1 and the as-is processes, and Milestones 0 and 1 are built before LCA because the walking skeleton comes first.
- An issue of code follows the short path of the method: `plan.md` is the execution plan, and the diff is reviewed against it before merging.
- A defect found is compared with the risk analysis: the register is updated in the same pull request (a foreseen risk that happened, or a risk nobody foresaw).
- Public text refers to the origin of the method only as "the reference software factory".

## Issue planning follows the approach of the issue

Every issue carries an approach label and an **Approach** section at the top of its body. Planning starts by reading it and opens only the sections that apply. The issue itself is the specification (why, scope, out of scope, acceptance criteria).

| Label | When | Planning starts with |
|---|---|---|
| `bdd+tdd` | The issue changes behaviour a user or API client perceives, with more than one case | **Behaviour (BDD)**: Given/When/Then scenarios for the normal case, boundaries and errors, at least one per acceptance criterion. Then **Test plan (TDD)**. |
| `tdd` | Code with logic but no business scenario (adapter, startup configuration, route guard) | **Test plan (TDD)**: the tests to write, their level (unit, integration, end to end) and order. |
| `verification` | The deliverable is a document, decision, pipeline or cloud resource | A verification list: command, expected output or URL, using the practice named in the issue. |

Practices for `verification` issues: architecture decision record (decisions), characterization or golden master (changes where no tests exist yet), infrastructure testing pyramid (cloud resources), smoke test (pipelines and containers), documentation by reader need (docs), derived artifact with traceability (artifacts of the method), executable prototype (screens before they are coded).

To classify a new issue, ask in order: does it change perceived behaviour with several cases? Then `bdd+tdd`. Otherwise, does it write code with logic? Then `tdd`. Otherwise `verification`.

## Rules

- Do not write scenarios or unit tests for an issue that does not need them, and do not invent a scenario to satisfy a template.
- If BDD or TDD is requested for an issue whose approach does not call for it, say so and explain why before doing anything else; proceed only if the owner still wants it.
- When implementing with TDD: one test at a time, red, green, refactor. Test public behaviour, not implementation details. Database, broker, clock and external services sit behind interfaces in unit tests.
- For a defect, first write the test that reproduces it, then fix it.
- No production code without a test that asked for it.
- Scenarios are written as text in `plan.md` of the issue folder (the issue body links to it) and become tests named after the scenario. Adopting a Gherkin runner would be a separate decision recorded in an ADR.

## Context before a decision

Before any decision (a practice, a library, a design, a change of scope), show the repository owner: how it is today, how it would be after, the options and the cost of each. Then wait for the choice. Architecture decisions are recorded in an ADR.

## Defects

- First write the test that reproduces the defect.
- Find the commit that introduced it with `git bisect`, using that test as the check, and read `git blame` and the commit message to understand why the code is the way it is. Prove the root cause with this evidence before fixing.
- This only works with small commits on a build that always passes: one commit per red, green, refactor cycle, never a commit that breaks the build.

## Working in a loop

The loop runs across the issues of one milestone, in dependency order, and stops at the points listed below.

One turn, for each issue:

1. Take the next open issue of the milestone whose dependencies are closed and create its folder (see "Issue folder").
2. Plan by the approach of the issue and record the plan in `plan.md`. The plan does not wait for approval; this includes the approval steps of the `bdd-tdd` skill, which become records in `plan.md`.
3. Implement, open the pull request, check the part of the finish line that comes before the merge (see "Checklist before merging"). If it fails, fix and repeat.
4. Write `result.md` and the records in the same pull request (the roadmap already showing the issue as closed), merge it when that part is met, update `main`, delete the branch and go to the next issue.

The finish line is outside the code and is verified, not declared. Before the merge: the acceptance criteria are met ("Checklist before merging" says when in part is enough), a behaviour is checked on the local Compose stack with its proof in `evidence/`, and CI is green on the pull request. Before CI exists (#9), the check is the local command, with its output saved in the issue folder. A change that no request can show is proved by its tests, and `result.md` says so and why.

Since 2026-12-29 the published environment is off: there is no deploy to wait for. The rule of the public URL comes back in Milestone 5: after the merge the deploy passes and the behaviour answers at the public URL, told in a comment on the issue, without the address; no second pull request is opened, and an issue whose check fails is reopened.

### Standing authorization

The repository owner authorizes, inside the loop and without asking: commit on the issue branch, push, open the pull request and merge it into `main` once the part of the finish line that comes before the merge is met. Commits are never made directly on `main`.

An issue found necessary inside the loop is also created without asking, with the text the planner wrote; the owner is told in the report of the turn (number, title, why), and it enters `docs/roadmap.html` and `docs/roadmap.md` in the pull request of the work that found it.

### Where the loop stops

| Stop | What is shown to the owner |
|---|---|
| Start of a milestone | Its issues, the practice named in each, the alternatives and trade-offs. The owner chooses; the loop starts after the answer. |
| First time a practice is used in the project | No stop of its own since 2026-12-22: how the practice worked is written in `result.md` of that issue ("What was learned about the practice") and shown together at the next stop. |
| End of a milestone | Review of what was delivered, issue by issue, the test results per requirement and the risk register re-rated. |
| End of a phase of the method (LCO, LCA, IOC) | The artifacts of the phase, the decisions taken under the standing instruction, the practices used for the first time, and the question: go or no-go. |
| The prototype of the screens | The prototype running, before UI test cases or screen code are written from it. |
| The problem shows that another practice fits better | The practice found and why. The choices made at the start of the milestone stay open to change. |
| Creating or changing any Azure resource | What will be created and what it costs. |
| Changing the scope of an issue | The reason and the proposal. |
| A brake | What was tried. Brakes: the same failure three times in a row, or an acceptance criterion that turns out not to be verifiable. |

Browser and computer use are only for checking the application (local or public URL, demo users). Cloud portals, real credentials and payment screens stay with the owner.

## Checklist before merging

The finish line of the loop, in one place. Every item is checked, not assumed, before the merge:

- [ ] Each acceptance criterion of the issue is met, with its proof in `evidence/`. A pull request may be merged with a criterion met in part when `result.md` says so and the doubt is recorded as an open point.
- [ ] Tests pass and CI is green on the pull request (before #9: the local command, output saved in `evidence/`).
- [ ] The whole suite is green, not only the tests of the issue: this is the quality gate.
- [ ] The diff was reviewed against `plan.md`; what differs from the plan is explained in `result.md`.
- [ ] A behaviour that changed was checked on the local Compose stack, or `result.md` says that no request can show the change (the public URL waits for Milestone 5: "Working in a loop").
- [ ] No secret, credential or personal data in the diff.
- [ ] The pull request body says `Closes #N`, so the merge closes the issue.
- [ ] `plan.md` and `result.md` are in the issue folder.
- [ ] If a drawn behaviour changed: `docs/process` model and divergence table updated.
- [ ] If a defect was found: the risk register is updated (once it exists).
- [ ] If an artifact of the method changed: its traceability table and counts are checked.
- [ ] `docs/roadmap.html` and `docs/roadmap.md` show the issue as closed, and any issue created.
- [ ] If something cost time and can happen again: recorded where "This file evolves" says, and so is a way of doing things that was settled or a command that changed.

## Issue folder

Every issue gets a folder when work on it starts, committed in the same pull request as the work. It goes in `docs/milestone-N/`, N being the number in the title of the issue's milestone on GitHub; the folders of Milestone 0 stay in `docs/issues/`, and the pages of the whole project stay in `docs/`.

```
docs/milestone-N/NNN-short-name/     NNN is the issue number with three digits
  plan.md      a line "Approach: bdd+tdd|tdd|verification"; sections "## Practice" and
               "## Alternatives considered"; then "## Behaviour (BDD)" and "## Test plan (TDD)",
               "## Test plan (TDD)" alone, or "## Verification list"
  evidence/    command outputs, screenshots, whatever proves the acceptance criteria
  result.md    what was done, what changed from the plan, what was learned
```

The folder is the place to review the issue later. No secrets or personal data go into it.

## Learning is a goal

Learning the practices is a goal of this project. At the start of each milestone, assess for every issue whether another practice fits better than the one named, show the options and trade-offs to the repository owner, and wait for the choice. The note "Before starting" in each issue is answered at that moment, for the whole milestone. The first use of each practice is reviewed in the `result.md` of its issue and shown at the next stop (see "Where the loop stops").
