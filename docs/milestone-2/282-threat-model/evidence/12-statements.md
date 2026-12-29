# V12: statements about today and where each one is checked

First read at commit 7351f2b by the security agent; read again against `main` at f01b212, which changed the deploy and the sign-in check workflows and three pages, and no code. The last two columns are of the two checkers.

| Statement | Where | Second agent | Reviewer |
|---|---|---|---|
| The API does not ask who calls (TM-01, TM-03, TM-04) | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs`, no authentication, `[Authorize]` or fallback policy in `MotorcycleRental/src` | | |
| Which routes are of the administrator and which of the driver | `MotorcycleRental/src/MotorcycleRental.Api/Controllers` | | |
| The personal data of a driver | `MotorcycleRental/src/MotorcycleRental.Application/DTOs/Driver/DriverResponse.cs` | | |
| Nothing shows that a document is of who sends it (TM-02) | `docs/risk-analysis.md`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs` | | |
| Nothing records who did an operation (TM-05) | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services` | | |
| The idempotency key does not carry the caller (TM-06) | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs`, `docs/adr/0009-idempotency-key.md` | | |
| The state of the outbox is three numbers, public (TM-07) | `MotorcycleRental/src/MotorcycleRental.Api/Health/OutboxStateEndpoint.cs`, D104 in `docs/milestones.md` | | |
| No origin is allowed by default (TM-08) | `MotorcycleRental/src/MotorcycleRental.Api/Cors/CorsSettings.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CorsTests.cs` | | |
| Limit of requests and of size (TM-09) | `MotorcycleRental/src/MotorcycleRental.Api/Limits/LimitSettings.cs`, `MotorcycleRental/src/MotorcycleRental.Api/Limits/RateLimiting.cs`, `MotorcycleRental/src/MotorcycleRental.Api/Limits/RequestSizeMiddleware.cs` | | |
| Lists come in pages (TM-10) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/Pages.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ListPagesTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ReadWithoutRentalsTests.cs` | | |
| A field sent many times (TM-11) | `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestMistakeTests.cs` | | |
| Expired keys are removed (TM-12) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Idempotency/IdempotencyStore.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/IdempotencyStoreTests.cs` | | |
| The rules of the date of a return and their known limit (TM-13, TM-14) | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs`, `docs/risk-analysis.md` | | |
| A document takes the digits 0 to 9 only (TM-15) | `MotorcycleRental/tests/MotorcycleRental.UnitTests/Domain/DriverDocumentTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/DriverSignUpTests.cs` | | |
| Concurrent requests are held by the database (TM-16) | `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ConcurrencyTests.cs`, `docs/adr/0006-concurrency.md` | | |
| No ceiling on the bill (TM-17) | `docs/adr/0002-azure-services-and-cost.md`, `infra/bootstrap.sh` | | |
| An unexpected error shows no inside detail (TM-18) | `MotorcycleRental/src/MotorcycleRental.Api/Errors/ErrorAnswer.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ErrorStatusTests.cs` | | |
| The published database has no password (TM-19) | `infra/database.json`, `infra/api.json`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/ManagedIdentityDatabase.cs` | | |
| The application does not change the tables (TM-20) | `MotorcycleRental/migrator/database-roles.sql`, `MotorcycleRental/migrator/run.sh` | | |
| The database can be reached from any address of Azure (TM-21) | `infra/database.json`, D78 in `docs/milestones.md` | | |
| The commands the code writes itself send values as parameters | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Idempotency/IdempotencyStore.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories` | | |
| An event is stored, confirmed and delivered again without a second copy (TM-24, TM-25) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/EventQueueTests.cs` | | |
| A good event can be set aside with no warning (TM-26) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs`, `docs/risk-analysis.md` | | |
| An event holds no personal data | `MotorcycleRental/src/MotorcycleRental.Domain/Events/MotorcycleCreatedEvent.cs` | | |
| Only the worker sends and reads | `MotorcycleRental/src/MotorcycleRental.Worker/WorkerHost.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/DependencyInjection.cs` | | |
| The published environment has no broker | `infra/api.json` | | |
| The name of a photo is made by the server and stays in the folder (TM-28) | `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Infrastructure/TempStorageServiceTests.cs` | | |
| A photo is accepted by its extension and kept in a temporary folder (TM-29) | `MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs` | | |
| A replaced photo stays; the API returns no photo (TM-30, TM-31) | no call of `DeleteFile` in `MotorcycleRental/src`, `docs/risk-analysis.md`, `MotorcycleRental/src/MotorcycleRental.Application/DTOs/Driver/DriverResponse.cs` | | |
| The pipeline has no stored key and is trusted for `main` only (TM-32, TM-33) | `infra/github-identity.sh`, `.github/workflows/deploy.yml`, D63 and D67 in `docs/milestones.md` | | |
| Six checks, no bypass, no approval (TM-34, TM-35) | `.github/rulesets/main.json`, D108 in `docs/milestones.md` | | |
| The deploy is started by hand only, and the Azure sign-in check too | `.github/workflows/deploy.yml`, `.github/workflows/azure-login.yml` | | |
| The owner turned the Azure environment off until the migration (section 1) | `.github/workflows/deploy.yml`, `.github/workflows/azure-login.yml`, `README.md` | | |
| The owner chose Keycloak as the local provider (section 6) | the plan of #282 (`docs/milestone-2/282-threat-model/plan.md`); no other page or issue of the repository says it yet | | |
| Secrets are looked for (TM-36) | `.github/workflows/gate.yml`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/VersionedSettingsTests.cs` | | |
| A vulnerable package stops the restore (TM-38) | `.github/workflows/ci.yml`, `MotorcycleRental/Directory.Build.props` | | |
| Tools and base images are not audited (TM-39) | `MotorcycleRental/Dockerfile`, `docs/risk-analysis.md` | | |
| The registry is closed to anonymous access (TM-40) | `infra/platform.json` | | |
| From zero to one replica, HTTPS only | `infra/api.json` | | |
| Three identities | `infra/platform.json`, `infra/migration-job.json`, `infra/github-identity.sh` | | |
| The local ports answer to the machine only (TM-42) | `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/smoke-test.sh` | | |
| The client agent is isolated (TM-43) | `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/client-agent/proxy/allowed-hosts` | | |
| Local passwords are random | `MotorcycleRental/init-env.sh`, `MotorcycleRental/docker-compose.yml` | | |
| A value is cleaned before it is logged (TM-52) | `MotorcycleRental/src/MotorcycleRental.Application/Common/LogValue.cs`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/LogValueTests.cs` | | |
| One log entry for each request (TM-53) | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestLogTests.cs` | | |
| The daily cap of the log (TM-54) | `infra/platform.json`, `docs/risk-analysis.md`, `docs/milestones.md` | | |
| 404 for the resource of another is a decision with no code yet | D150 in `docs/milestones.md` | | |
