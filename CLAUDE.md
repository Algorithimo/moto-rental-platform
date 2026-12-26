# Working rules for this repository

These rules apply to anyone, human or AI assistant, planning or implementing work here. They take precedence over personal defaults.

## This file evolves

This file is the onboarding document of the project and is read in full at the start of every session. It grows with the work:

- When an obstacle costs time and can happen again, record it under "Known hurdles" with its solution, in the same pull request as the issue where it appeared.
- When an issue settles a way of doing something, record it under "Patterns".
- Record only what cannot be learned by reading the code. Principles and commands belong here; inventories of classes do not, because they go stale. Long explanations go to `docs/` with a link.
- The repository is public. Facts about one person's machine go to `CLAUDE.local.md`, which is not versioned.
- How to carry this setup to another repository is in [docs/readme-claude-setup.md](docs/readme-claude-setup.md); update it when the structure changes.

## The project

A motorcycle rental API that started as a back-end coding challenge and is being evolved into a published full-stack product. The goal, the phases and the order of work are in [docs/roadmap.md](docs/roadmap.md); what the code does today, with its actors, business rules and known divergences, is in [docs/process.md](docs/process.md). The requirements are numbered in [docs/requirements-specification.md](docs/requirements-specification.md), the risks in [docs/risk-analysis.md](docs/risk-analysis.md), and the kinds of test and the quality gate in [docs/test-plan.md](docs/test-plan.md). The scenario is fictional; what is built is real. Never write invented usage numbers as if they were results, and keep public text free of the name of the company that issued the challenge.

State on 2026-12-22, from the diagnosis of #1 ([docs/diagnosis.md](docs/diagnosis.md), the code against the six steps of the goal, with file and line): .NET 10 solution (LTS, since #4; the SDK is pinned to 10.0.x by `global.json`) in `MotorcycleRental/` with five projects. `Api` (controllers, startup) and `Infrastructure` (EF Core with PostgreSQL, RabbitMQ, file storage) depend on `Application` (services, validators) and `Domain` (entities, value objects, pricing rules); `Domain` depends on nothing. `Worker` (since #22) is a process with no HTTP endpoint that hosts, on the same `Application` and `Infrastructure`, the dispatcher of the outbox and the consumer of events; since #56 the API only stores the events. Registration, sign-up, rental and return work as code; unit tests cover the rental and return rules (#5), the value objects, the request validators and the use of the clock (#6); integration tests run the API in memory against PostgreSQL in a container (#7) and the motorcycle event through RabbitMQ in a container (#8); a CI workflow builds and runs the whole suite on every pull request and push to `main` (#9); the API and the worker have container images (one Dockerfile, two targets) and are services of the Compose file, checked by a smoke test in the pipeline (#11); what the API does at its start is chosen by settings, and the versioned settings carry no credential (#15); there is no authentication. The README states only what the code does, each claim with its file (#3).

## Commands

Run from the repository root. Each command here was run and worked on the date shown; update the line when it changes.

| Purpose | Command | Checked |
|---|---|---|
| Build | `dotnet build MotorcycleRental/MotorcycleRental.sln` | 2026-12-24: 0 errors, 16 warnings with `--no-incremental` (an incremental build reports 0 warnings, because nothing is recompiled) |
| Test | `dotnet test MotorcycleRental/MotorcycleRental.sln` (the quality gate until #9; save the output in `evidence/`). Docker must be running: the integration suite starts its own PostgreSQL and RabbitMQ containers and removes them | 2026-12-26: 319 unit and 221 integration pass |
| Run the steps of the pipeline locally | The commands of `.github/workflows/ci.yml`, in order, from the repository root (Release build, both test projects with coverage, `dotnet tool restore`, `dotnet reportgenerator ...`); output goes to `TestResults/` and `coverage/`, both ignored | 2026-12-22: all exit 0; line coverage 63.4% |
| See the checks of a pull request | `gh pr checks <number> --watch` | 2026-12-22: "Build and test" and "Container smoke test" pass in about one minute each |
| Unit and architecture tests (no Docker) | `dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests` | 2026-12-26: 319 pass |
| Write the local passwords | `bash MotorcycleRental/init-env.sh` writes `MotorcycleRental/.env` (ignored by git) with a random password for each local service; it keeps a file that exists. Every Compose command needs it | 2026-12-22 |
| List local dependencies | `docker compose -f MotorcycleRental/docker-compose.yml config --services` | 2026-12-22: postgres, pgadmin, rabbitmq, api, worker |
| Start everything in containers | `bash init-env.sh` and then `docker compose up -d --build --wait`, in `MotorcycleRental/`; the API answers on port 8080 as Production, with the migrations at start, Swagger and RabbitMQ turned on by settings in the Compose file | 2026-12-22: `/health/ready` 200 (through the smoke test) |
| Smoke test of the image | `bash MotorcycleRental/smoke-test.sh` (its own Compose project and volumes, removed at the end; the development stack must be stopped, because container names and ports are the same) | 2026-12-22: passes in about one minute (it asks `/health/ready` since #15); since #22 it also waits for the worker to store the notification of a motorcycle of the cutoff year (since #56 through the outbox); fails on a root user, a wrong broker host (of the API or of the worker) and a wrong database host |
| Characterize the API (golden master) | With `MotorcycleRental/.env` written and `postgres` and `rabbitmq` of the Compose file up (the script reads the passwords from that file): `bash docs/issues/004-dotnet10/run.sh net10.0 <name>`; writes responses, rows, schema and the start with no broker to `docs/issues/004-dotnet10/evidence/<name>-*`, to compare with `diff` against a run made before a change. It drops the development database first | 2026-12-22: 35 steps, net9.0 and net10.0 identical; since #22 it starts the worker next to the API; it runs the binaries that are built, so build first (`dotnet build`) when the last build was of changed code; since #15 the schema has the table of the migrations; since #56 it prints how many events the outbox sent and holds |
| Exploratory session of the client agent | `ANTHROPIC_API_KEY=... bash MotorcycleRental/client-agent/run.sh [driver\|administrator]` (the credential stays with the owner; see `MotorcycleRental/client-agent/README.md`) | 2026-12-22: one session as driver, 53 requests, report in `docs/issues/059-client-agent/evidence/`. From PowerShell call the bash of Git by its full path |
| Prepare the Azure account (resource group and budget) | `bash infra/bootstrap.sh`, after `az login` (the owner signs in); safe to run again. Settings by environment variable: `RESOURCE_GROUP`, `LOCATION`, `BUDGET_AMOUNT`, `BUDGET_EMAIL` | 2026-12-22: run twice, one group in East US 2 and one budget with three alerts |
| Remove everything from Azure | `bash infra/teardown.sh` (asks for the name of the group; `--yes` does not ask) | 2026-12-22: 0 groups and 0 resources with the tag of the project left; with the Container Apps environment it takes about 27 minutes |
| Create the identity of the pipeline | `GITHUB_REPOSITORY=<owner/name> bash infra/github-identity.sh`, after `infra/bootstrap.sh`, with `az` and `gh` signed in; safe to run again. Then `gh workflow run azure-login.yml --ref main` and `gh run list --workflow azure-login.yml --limit 1` | 2026-12-22: the workflow signs in on `main` and lists only the resource group of the project |
| Create what the applications run on | `bash infra/platform.sh`, after `infra/bootstrap.sh`, with the sign-in of the owner (it grants a role); safe to run again. It deploys `infra/platform.json`: registry, identity of the applications, identity of the migrations (no role), workspace of the logs, Container Apps environment | 2026-12-22: run on an empty subscription and again, exit 0; about three minutes |
| Create the database | `bash infra/database.sh` (`DATABASE_LOCATION` when it cannot be in the region of the rest; an existing server keeps its region), after `infra/platform.sh` (the identity of the migrations, `id-moto-rental-migrate`, becomes the administrator; another administrator is left as it is); safe to run again. `bash infra/remove-database-administrator.sh <identity>` takes one out, after the migration job handed over what it owns. It deploys `infra/database.json`: a PostgreSQL flexible server with Microsoft Entra sign-in only, one database, the firewall rule for Azure services | 2026-12-24: run after #162 and again, exit 0; the administrator is `id-moto-rental-migrate`, the identity of the pipeline was removed |
| Apply the migrations to the published database | Done by the deploy workflow: `bash infra/migrate-database.sh <registry>.azurecr.io/moto-rental-migrator:<tag>` deploys the migration job with that image (`docker build --target migrator`), starts it, waits and prints its log; `DATABASE=<wrong name>` shows it failing; `PREVIOUS_ADMIN_IDENTITY=<identity>` once, when the administrator changes, hands over what that one owns ([runbook](docs/issues/162-migration-identity/plan.md)). The migrator against a throwaway PostgreSQL 16, no Azure: `bash docs/issues/162-migration-identity/local-transition-test.sh`. Locally, against any PostgreSQL: `dotnet tool restore`, then `ConnectionStrings__DefaultConnection=... dotnet ef database update --project MotorcycleRental/src/MotorcycleRental.Infrastructure --startup-project MotorcycleRental/src/MotorcycleRental.Api` | 2026-12-23: the job applied 5 migrations to the empty database in about one minute, and none when run again; the script takes two to eight minutes, most of it waiting for the log. 2026-12-24 (#162): the hand-over ran once with `PREVIOUS_ADMIN_IDENTITY`, then the job with the new identity alone, 5 before and 5 after |
| Deploy the API | Since #17 every merge to `main` is deployed after CI passes (`gh run list --workflow deploy.yml --limit 3`). By hand: `gh workflow run deploy.yml --ref main` (build, push, deploy, smoke test); to roll back, add `-f tag=<full commit of an image in the registry>`. By hand: `az acr login --name <registry>`, `docker push`, then `bash infra/deploy-api.sh <registry>.azurecr.io/moto-rental-api:<tag>`, which prints the public URL | 2026-12-23: the workflow passed on `main` in about four minutes, the migration job included; `/health`, `/health/ready` and Swagger 200 at the public URL |
| Smoke test of a deploy | `bash infra/smoke-test-api.sh <registry>.azurecr.io/moto-rental-api:<tag>`, after `az login`: the app runs that image, the newest revision is ready, `/health` 200 at the address of the revision and at the public URL | 2026-12-22: passes; fails on another image name and with `HEALTH_PATH=/health-broken` |
| See whether the API is scaled to zero | `az rest --method get --url "https://management.azure.com/subscriptions/<id>/resourceGroups/rg-moto-rental/providers/Microsoft.App/containerApps/ca-moto-rental-api/revisions?api-version=2025-07-01" --query "value[].properties.replicas"` | 2026-12-22: 0 between seven and twelve minutes after the last request |
| Rebuild process diagrams | `node docs/process/build.mjs` | 2026-12-19 |
| Check the code references of a page | `node docs/issues/001-diagnosis/check-references.mjs [page]` (default `docs/diagnosis.md`); read the printed lines against the text, because an existing line is not yet the right line | 2026-12-22: diagnosis 96 references, process model 27, 0 broken |
| Check the artifacts of the method | `node docs/tools/check-artifacts.mjs` (identifiers, references between pages, stated counts, traces; exit code 1 on a problem) | 2026-12-23: BR 22, UC 15, FR 34, NFR 16, DR 5, RK 29, 0 problems. A page owns a kind of identifier when it states "Counts by identifier: UC 15"; rows of other pages that open with that identifier are references |
| Test the artifact checker | `node --test docs/tools/check-artifacts.test.mjs` (name the file: this Node takes a folder as a file) | 2026-12-22: 9 pass |
| View the roadmap | serve `docs/` over HTTP and open `roadmap.html` | 2026-12-19 |

## Patterns

- External services sit behind an interface of the application (`Application/ExternalServices`: `IMessagePublisher`, `IStorageService`, `IRetryService`); a new provider is a new implementation, selected by configuration. Only repositories and the unit of work are interfaces of the domain (principle 8 of ADR 0005, enforced by a test).
- What the platform does with an event is a handler of the application with no type of a broker (`Application/Notifications`); the consumer of a transport only reads the message and calls it. A handler is safe to call twice with the same event: it checks the id of the event, and a unique index is the guard when two deliveries arrive together.
- An event is stored by the use case, in the same commit as the fact it tells (`_unitOfWork.Outbox.AddAsync(... .ToOutboxMessage())`), and never published by it: the API only records, the worker sends (`AddOutboxDispatcher`) and consumes (`AddMotorcycleEventConsumer`), and the publisher is registered only there. A new event needs a line in `Application/Outbox/StoredEvents.cs`. Delivery is at least once and in order, one dispatcher at a time; a publisher returns only when the broker confirmed ([ADR 0008](docs/adr/0008-transactional-outbox.md)). Where no worker runs, events wait.
- To test with the broker down, `ApiWithBrokerFixture.WithTheBrokerStoppedAsync` stops the broker inside its container: a container that stops and starts again changes its port. The integration tests build the host of the worker with `WorkerHost.CreateBuilder` and start it next to the API (`ApiWithBrokerFixture`), so a notification test crosses two hosts as it does two processes.
- Application services return `ApiResponse<T>`. Everything that is not a success becomes HTTP in one class, `Errors/ErrorAnswer.cs` of the API: problem details, with `errors` by field or a `detail` ([ADR 0007](docs/adr/0007-error-shape-and-status-codes.md)). No controller or middleware writes a refusal of its own; a creation is answered with `HandleCreation` (201 and `Location`).
- A mistake in a request is told by field and all together: `RequestBodyFormatter` reads the body field by field and runs the validator over what it read. A validator is therefore called with fields missing, so the fields of a request are nullable and the validator says what is required. A value that the database would refuse (length, NUL character, amount) is refused by a validator or by the service, with the name of the field.
- Integration tests read a refusal only through `Support/Refusals.cs` (`AssertInvalid`, `AssertRefused`, `AssertNotFound`, `AssertProblem`). `EveryEndpointTests` discovers the endpoints, so a new one is checked for the shape with no new test.
- A result that is not a success states its kind (`ErrorKind`) where it is created; `ErrorAnswer` translates the kind only, never the words of a message. An unexpected exception leaves the service and is answered 500 by the error middleware. A place that answers 404 has a test of its own, seen failing when the kind is changed on purpose (#163).
- Business rules with invariants live in the domain (value objects such as plate, CNPJ and licence; pricing in `Rental`, with the prices of the plans in one catalogue, `Domain/Pricing`, that the calculation and the endpoint of the plans both read; the accepted formats of the licence photo), not in controllers, services or adapters. A rental is built only by `Rental.Create(driver, motorcycle, ...)`, which refuses what breaks a rule; both are read with their rentals (`GetByIdAsync`). In a unit test about something else, `Support/Renting` gives one.
- Dates of the domain are days of the calendar: `RentalPeriod` removes the time of day and the time zone. The day a rental is created is a parameter of the entity, supplied by the service, so the rules are tested without a clock.
- "Today" is asked in one place: `TimeProvider`, through the extension `Today()` of the application layer. Validators and services receive the clock in their constructor; an entity receives the day as a parameter. Audit timestamps (`CreatedAt`, `UpdatedAt`, the time of an event) are not rules and read the system time. In unit tests the clock is `FixedClock` and the repositories are the fakes of `Support/`.
- Unit tests are named after the scenario they prove, in `MotorcycleRental/tests/MotorcycleRental.UnitTests` (xUnit v3). A test of behaviour that already exists starts green; it is then shown failing by changing the rule on purpose.
- The principles of the architecture are in [ADR 0005](docs/adr/0005-architecture-principles.md), each with the test that enforces it (`tests/MotorcycleRental.UnitTests/Architecture`). A new rule of structure is a new principle there and a new test, seen failing against a deliberate violation.
- Integration tests are in `MotorcycleRental/tests/MotorcycleRental.IntegrationTests`: `ApiFixture` starts one PostgreSQL container for the suite, applies the migrations, and hosts the API in the environment `Testing` with the broker and the clock replaced. Test classes share one collection, empty the tables before each test, and assert both the answer of the API and the stored row. A setting that `Program.cs` reads before the host is built is overridden with `UseSetting`. Tests that need the broker use `ApiWithBrokerFixture` (real publisher and consumer). A test of something asynchronous polls with `Eventually` and never sleeps a fixed time; to prove that something did not happen, it sends a second message that must be handled after and waits for that one.
- The pipeline is one workflow, `.github/workflows/ci.yml`, with actions pinned to a commit and the version in a comment. A step is added there only after its command was run locally. Coverage is reported, not enforced.
- The image is checked by a smoke test that uses the stack as a client would (health, user of the process, one registration, still up later), in its own job of the pipeline. `/health` alone proves little here: it answers 200 with no database and no broker.
- Before a milestone closes, the client agent runs one exploratory session (`MotorcycleRental/client-agent/`); every finding of its report is linked to an issue or dismissed with a reason in the `result.md` of the issue that ran it. A finding is a claim of the agent until a test reproduces it.
- What the API does at its start is a setting, never the name of the environment: `Messaging:Provider`, `Swagger:Enabled`, `Database:MigrateOnStartup` (the table is in the README). `/health` says the process answers; `/health/ready` asks the database and the configured broker. A test of the start gets its own host from `ApiFixture.NewHost`.
- No credential in a versioned file: the settings files are guarded by `VersionedSettingsTests`, the Compose file reads `MotorcycleRental/.env`, and a test container makes up its secret at each run.
- Dependencies are proposed by Dependabot (`.github/dependabot.yml`, weekly, grouped) and the code is analysed by CodeQL (`.github/workflows/codeql.yml`). A pull request of Dependabot is merged like any other: checks green, and a major version only after its notes were read.
- A rule that must hold under concurrent requests is kept by the database (a unique index, or the version of the row), not by a check in the service; `UnitOfWork` turns the violation into a business refusal with the same message as the sequential check ([ADR 0006](docs/adr/0006-concurrency.md)). Its test fires requests together against the real database (`ConcurrencyTests`).
- An endpoint that must not be applied twice when a client repeats a request takes the mark `[Idempotent]` on its action, and nothing else ([ADR 0009](docs/adr/0009-idempotency-key.md)): `IdempotencyMiddleware` claims the `Idempotency-Key`, runs the endpoint with the answer written to memory, keeps every answer below 500 and replays it, and the document describes the header. Before marking an endpoint, look at what its answer holds: it is stored for 24 hours. A test about a client that leaves, or about an empty header, uses the real web server (`UseKestrel(0)` on the host of `ApiFixture.NewHost`): the one in memory ends the call only after the operation and drops empty headers.
- Cloud resources are created by the scripts of `infra/`, never by hand in the portal, inside one resource group with the tag `project=moto-rental-platform`; the teardown removes the group and checks the tag. No subscription identifier or address is written in the repository: the scripts read them from the signed-in CLI.
- The pipeline signs in to Azure by OIDC with a managed identity that trusts the `main` branch only and holds Contributor on the resource group only; a workflow that touches Azure therefore runs on `main` or on demand, never on a pull request. Identifiers are repository variables; the repository has no secret.
- A cloud resource is declared in a Resource Manager template in JSON (`infra/*.json`) and deployed by a script; before the first deploy the template passes `az deployment group validate` and `what-if`. What grants a role is in the template of the platform, deployed with the sign-in of the owner; what the pipeline deploys grants nothing. The application pulls its image with its own managed identity (AcrPull on the registry only).
- A deploy is checked at the address of the new revision, after requiring that the newest revision is the ready one: the public URL goes on answering with the old revision while a new one fails to start. A roll back is a deploy of an older image by the same workflow, not a switch of traffic.
- The published database has no password. The server accepts Microsoft Entra tokens only: the applications sign in with their managed identity (`Database:Authentication=ManagedIdentity`, the token source behind `IDatabaseTokenProvider`) as a role that reads and writes rows; the migrations are applied before each deploy by a job that runs inside Azure (`infra/migration-job.json`, image of the target `migrator`) and signs in as `id-moto-rental-migrate`, the only administrator, an identity with no role on any resource; the identity of the pipeline has no role in the database; the workflow only starts the job and waits. The tables belong to `migrations_owner`, a role with no login that the job works as (`set role`), never to an administrator: what an administrator owns blocks its removal. The migrations travel as one SQL script made when the image is built, which skips what the database already has. A new table needs no new grant: the default privileges of `MotorcycleRental/migrator/database-roles.sql` cover it.
- The public URL belongs to the Container Apps environment and changes when the environment is created again; nothing versioned depends on it: the scripts and the workflow read it from the deployment.
- Diagrams are generated: change the model in `docs/process/build.mjs` and rebuild; do not edit `.bpmn` or `.svg` by hand.

## Known hurdles

| Hurdle | Solution |
|---|---|
| The characterization held a wrong number for five issues: a late return answered parts that did not add up to its total, recorded since #4 and found by a stranger in #59 (#131). | A golden master proves that nothing changed, not that it was right. When a characterization is first recorded, read the numbers against the rules once. |
| Unit tests passed while the answer of the API changed: a date gained a time zone offset, because `DateTime.Today` is a local time (#5). | After a change in the domain, run the characterization script and read the `diff`; a difference nobody intended is a defect. |
| The characterization recorded an empty file because RabbitMQ was not accepting connections yet and the API stopped. | `run.sh` now refuses to start until PostgreSQL and RabbitMQ answer; wait and run again. |
| Adding or removing a line in a source file moves every `path:line` reference to it in `docs/` (removing one `using` from `Program.cs` moved six). | After changing a file that the pages cite, run the reference checker for each page and read the printed lines. |
| A finding about an issue written from its title was wrong (#80 said #64 did not cover a case that its acceptance criteria name). | Before saying what an issue does or does not cover, read its body with `gh issue view`. |
| `docs/roadmap.html` does not discover issues: the list is embedded in the file and only open/closed status is read from GitHub. | When an issue is created, add it to `ISSUES` in `roadmap.html` at its place in the order of work, and update the phase row in `roadmap.md`. When an issue is closed, add its number to `SNAPSHOT.closed` (and the date) in `roadmap.html`: that saved status is what the page shows when GitHub does not answer. |
| GitHub shows `.html` as source and does not render `.bpmn`. | Markdown pages embed the generated `.svg`; the HTML roadmap is opened locally. |
| With `Messaging:Provider` set to `RabbitMQ` and no reachable broker, the worker stops at its start, because the consumer gives up at the first connection, and events wait in the outbox with no error anywhere else. | Start the Compose dependencies before the worker, and start the worker again after a broker that was down at its start (a broker that stops later is recovered from). Since #56 the API registers motorcycles without the broker; only `/health/ready` still answers 503. The worker refuses to start with the provider `None`. |
| Running the API locally writes the licence photos to `temp-storage/` under the folder it was started from. | The folder is ignored by git since #4; durable storage is #24. |
| A Compose volume created before #15 holds the old fixed password of the database, so the API cannot sign in with the new random one; and a development database created before #15 has tables but no migration history, so the migrations at start fail with "relation already exists". | Once per machine: `docker compose down --volumes` in `MotorcycleRental/` (it deletes the local data), then start again. |
| `docker compose` fails with "run bash init-env.sh in this folder first". | The Compose file has no default password since #15: run `bash MotorcycleRental/init-env.sh` once. The smoke test and the client agent script do it themselves. |
| Three small edits showed as whole-file diffs (#6): the source files mix LF and CRLF, some with a byte order mark, and an editing tool rewrote every line ending. | After editing a source file, read `git diff --stat`; a small change with a diff the size of the file is a change of line endings. Restore the endings before committing. |
| The solution built and the API ran, but another host of `Infrastructure` (the integration tests) failed to load `Microsoft.EntityFrameworkCore.Relational`: the version came only through a private package reference of the API (#7). | A project declares the packages it compiles against; a new host (test project, worker) is started once before it is trusted. |
| A message published before the consumer has declared and bound its queue is dropped by the exchange, so a test that registers a motorcycle right after the host starts can fail for no reason of its own (#8). | The broker fixture polls until the queue has one consumer before each test (`ConsumerIsListeningAsync`). Since #56 the publisher asks for the confirmation and marks the message as mandatory, so a dropped one is a failed attempt: a confirmation alone does not tell, because the exchange also confirms what no queue receives. |
| A new migration made the local test of #162 fail its numbers: it states how many tables and migrations there are (#56). | Update the counts in `docs/issues/162-migration-identity/local-transition-test.sh` in the pull request that adds the migration. |
| With coverage collection on, an architecture test failed only in the pipeline configuration: the coverage tool adds a reference to `netstandard` to the assembly it instruments (#9). Found by running the commands of the workflow locally before the first push. | Run a new pipeline step locally with the exact command first. A command piped to `grep` or `tail` hides its exit code: use `set -o pipefail` or read the summary line. |
| `file(...).text()` followed by `write`, the edit tool and `dotnet ef migrations add` each changed the line endings or the byte order mark of source files (again in #64). | Edit source files byte for byte (or with `sed`), and after generating a migration restore the endings of the model snapshot before committing; `git diff --stat` must show only the lines meant. |
| In PowerShell, `bash` is the one of WSL and fails with "execvpe(/bin/bash) failed" when no distribution is installed (#59). | Call the bash of Git by its full path: `& "C:\Program Files\Git\bin\bash.exe" <script>`. |
| The agent CLI refused the certificate chain of the model provider inside its container ("SELF_SIGNED_CERT_IN_CHAIN") although `curl`, `openssl` and Node accepted it; the check of the sandbox had asked only with `curl` (#59). | The image sets `NODE_EXTRA_CA_CERTS` to the certificate store of the system. Check a path with the program that will use it, not with a stand-in. |
| A value that starts with a slash is rewritten by Git Bash for any program, not only `az`: `gh workflow run ... -f health_path=/health-broken` sent a path of the local disk, and the run failed for the wrong reason (#17). | Prefix the command with `MSYS_NO_PATHCONV=1`; and read the line of the log of a failure seen on purpose, not only its colour. |
| A path that starts with a slash, passed to `az` from Git Bash, is rewritten as a Windows path; and `az consumption budget create` cannot set who is alerted (#13). | The scripts of `infra/` call `az rest` with a full `https://management.azure.com/...` URL. In a session opened before the CLI was installed, `az` is not on the `PATH`: open a new one. |
| The first sign-in of the pipeline failed with "AADSTS700213: No matching federated identity record": GitHub writes the subject of its token with the numeric identifiers of the owner and of the repository (`repo:owner@id/name@id:ref:refs/heads/main`), and the credential had the names alone (#14). | `infra/github-identity.sh` reads the identifiers with `gh api`. When a sign-in fails, the log of `azure/login` prints the "subject claim" it presented: compare it with `az identity federated-credential list`. A credential is proven only by a run on `main`. |
| The characterization showed a daily rate nobody had changed: the script runs the binaries already built, and the last build had been of a value changed on purpose to see a test fail (#19). | Build before running `run.sh`; and when work is handed to an agent, run the suite, a deliberate break and the characterization yourself before accepting its report. |
| The first deployment of the database failed with "The value of the 'Version' should be in: []": a free trial subscription is restricted from creating some services in some regions, East US 2 among them (#18). | Ask the capabilities of the service for the region before choosing it (`.../providers/Microsoft.DBforPostgreSQL/locations/<region>/capabilities`): a "reason" in the answer means restricted. Ask after the resource provider is registered; before that the answer is the general one. |
| Paragraphs in Portuguese added to the README in #16 and #17 went to `main` with their accents as single Latin-1 bytes: the helper that edits byte for byte wrote the new text in that encoding, and GitHub showed broken characters (#18). | After an edit that adds text with accents, check the file is valid UTF-8 (`iconv -f utf-8 -t utf-8 <file> > /dev/null`); the ship step now refuses a staged file that is not. |
| A region accepted the database and then failed with "RegionalAllocationFailed" (no capacity for the size), which no query shows beforehand; and the failed server left its name taken in that region, so the next region answered "already exists in location" although the service listed no server (#18). | The name of the server is derived from the region too, and `infra/database.sh` takes `DATABASE_LOCATION`. Create the resource that can be refused first, before moving everything else to a region. |
| The first deploy with the database timed out when the workflow connected to it: since 2026-10-28 a Linux runner of GitHub may run outside Azure, and the firewall rule "Azure services" admits Azure only (#18). | Nothing in a workflow connects to the database: what needs the database runs inside Azure (the migration job). GitHub advises against allowing the address ranges of its runners. |
| The log of a Container Apps job reaches the workspace one to five minutes after the job ends, and a JMESPath `rows[][0]` over rows that are lists flattens them and returns nothing (#18). | `infra/migrate-database.sh` decides by the status of the execution and waits for the log only to print it; the query is `rows[*][0]`. |
| Resource Manager refuses the function `reference` in the name of a resource (#18). | Pass the value as a parameter that the script reads from Azure. |
| Deleting the resource group takes close to half an hour once it holds a Container Apps environment, and a command awaited for ten minutes looks hung (#16). | Let `infra/teardown.sh` run in the background and poll `az group exists`; the script itself waits and then checks that nothing is left. |
| The first request after the idle time took 27 seconds: the API scales to zero and a replica has to start (#16). | A check of the public URL retries for up to two minutes (the workflow does); a time of answer is measured on the second request. |
| The diagrams in `docs/process.md` describe the code as it was when drawn; they go stale silently. | An issue that changes a drawn behaviour updates the model and the divergence table in the same pull request. |
| The characterization and the API failed with "password authentication failed for user postgres" although `MotorcycleRental/.env` and the setting of the container held the same password, while `psql` inside the container signed in: the volume had been initialised with another password, and a connection from inside the container is trusted without one (#158). | Set the password of the volume from the file, keeping the data: `docker exec motorcycle_rental_db sh -c 'psql -U postgres -c "ALTER USER postgres PASSWORD '\''$POSTGRES_PASSWORD'\''"'`. Only when the data can go: `docker compose down --volumes`. |
| After the machine shut down during a build, tests failed reading `appsettings.json` ("'0x00' is an invalid start of a value") and the index of a worktree was corrupt (#158). | Delete `bin/` and `obj/` of the solution and build again; rebuild a corrupt index with `git reset` (it keeps the working tree). |
| Two runs of the characterization over the same code differed: since #158 the name of a stored photo is random (#160). | The scenario masks it as `<generated-name>`. A value made at random by the server is masked in `scenario.mjs` in the pull request that introduces it. |
| A rebase stopped with "Aborting commit due to empty commit message": the messages of the commits started with `#160`, and git reads a line that starts with `#` as a comment (#160). | Start a commit message with a word, not with `#`; to continue such a rebase, `git commit --cleanup=verbatim -m "..."` and `git -c core.commentChar=';' rebase --continue`. |
| A test of the versioned settings failed after the unit tests referenced the worker: the `appsettings.json` of the second host overwrote the one of the API in the output folder (#165). | A test project that references two hosts turns off the transitive copy of content and copies by name the files it reads (`MotorcycleRental.UnitTests.csproj`). |
| A deliberate violation written as `_ = typeof(X)` was erased by the compiler, and the architecture test passed proving nothing (#165). | Make the violation use the type in a way that survives compilation: pass it to a method or call a member. |
| The characterization was identical while four statuses had no test: it proves only what its scenario walks through (#163). | When a change replaces behaviour that came for free by a choice made at each place, write a test for each place and break each one on purpose; do not count on the golden master for a path its scenario does not take. |
| The identity of the migrations could not be made the administrator by itself: the tables belonged to the administrator that created them, only an owner alters a table, and the service refuses to remove an administrator whose role owns something (#162). | The tables belong to a role that cannot sign in (`migrations_owner`), and the migrator hands over what a previous administrator owned. Before changing who administers a managed database, ask who owns its objects, and prove the change on a local PostgreSQL with administrators that are not superusers (`docs/issues/162-migration-identity/local-transition-test.sh`). |
| A test about a client that closes the connection passed for the wrong reason: the web server in memory ended the call only when the operation gave up, a minute later, and the retry ran as a first request. On the real web server the same test showed an empty 201 kept and replayed (#73). | Read how long a new test takes: a minute is a timeout that nobody meant. What depends on the connection is tested with `UseKestrel(0)`. |
| The characterization of a branch differed from the one of `main` in every date and in a number of days, although the branch touched no date: the scenario counts "today" in UTC and the API takes the day of the machine, and the two runs were on each side of 21:00 local, when the day of UTC changes (#56). | Compare two runs made on the same side of that hour: run `main` again next to the branch. The same difference is a question of the product, left to the owner: in a container the day of the API is the day of UTC. |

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
- Scenarios are written as text in the issue and become tests named after the scenario. Adopting a Gherkin runner would be a separate decision recorded in an ADR.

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
3. Implement, open the pull request, check the finish line (see "Checklist before merging"). If it fails, fix and repeat.
4. When the finish line is met, write `result.md`, merge the pull request, update `main`, delete the branch and go to the next issue.

The finish line is outside the code and is verified, not declared: acceptance criteria met and CI green on the pull request; from #16 on, also the behaviour answering at the public URL. Before CI exists (#9), the check is the local command, with its output saved in the issue folder.

### Standing authorization

The repository owner authorizes, inside the loop and without asking: commit on the issue branch, push, open the pull request and merge it into `main` once the finish line is met. Commits are never made directly on `main`.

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
| Changing the scope of an issue, or creating an issue | The reason and the proposal. |
| A brake | What was tried. Brakes: the same failure three times in a row, or an acceptance criterion that turns out not to be verifiable. |

Browser and computer use are only for checking the application (local or public URL, demo users). Cloud portals, real credentials and payment screens stay with the owner.

## Checklist before merging

The finish line of the loop, in one place. Every item is checked, not assumed:

- [ ] Each acceptance criterion of the issue is met, with its proof in `evidence/`.
- [ ] Tests pass and CI is green on the pull request (before #9: the local command, output saved in `evidence/`).
- [ ] The whole suite is green, not only the tests of the issue: this is the quality gate.
- [ ] The diff was reviewed against `plan.md`; what differs from the plan is explained in `result.md`.
- [ ] From #16 on: the behaviour was verified at the public URL.
- [ ] No secret, credential or personal data in the diff.
- [ ] The pull request body says `Closes #N`, so the merge closes the issue.
- [ ] `plan.md` and `result.md` are in the issue folder.
- [ ] If a drawn behaviour changed: `docs/process` model and divergence table updated.
- [ ] If a defect was found: the risk register is updated (once it exists).
- [ ] If an artifact of the method changed: its traceability table and counts are checked.
- [ ] If an issue was created or closed out of order: `docs/roadmap.html` and `docs/roadmap.md` updated.
- [ ] If something cost time and can happen again: recorded under "Known hurdles"; if a way of doing things was settled: under "Patterns"; if a command changed: "Commands".

## Issue folder

Every issue gets a folder when work on it starts, committed in the same pull request as the work:

```
docs/issues/NNN-short-name/     NNN is the issue number with three digits
  plan.md      practice chosen and why, then scenarios, test plan or verification list
  evidence/    command outputs, screenshots, whatever proves the acceptance criteria
  result.md    what was done, what changed from the plan, what was learned
```

The folder is the place to review the issue later. No secrets or personal data go into it.

## Learning is a goal

Learning the practices is a goal of this project. At the start of each milestone, assess for every issue whether another practice fits better than the one named, show the options and trade-offs to the repository owner, and wait for the choice. The note "Before starting" in each issue is answered at that moment, for the whole milestone. The first use of each practice is reviewed in the `result.md` of its issue and shown at the next stop (see "Where the loop stops").
