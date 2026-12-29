# V12: statements about today and where each one is checked

First read at commit 7351f2b by the security agent; read again against `main` at f01b212, which changed the deploy and the sign-in check workflows and three pages, and no code. The last column is of the second agent. The answer of the reviewer, line by line, is a comment on the pull request of this issue. The second agent also found the statements of sections 2, 3 and 4 true, except the one of TB-9, corrected since, and the acceptances at the LCO gate (TM-01, TM-04, TM-29) true.

| Statement | Where | Second agent |
|---|---|---|
| The API does not ask who calls (TM-01, TM-03, TM-04) | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs`, no authentication, `[Authorize]` or fallback policy in `MotorcycleRental/src` | true |
| Which routes are of the administrator and which of the driver | `MotorcycleRental/src/MotorcycleRental.Api/Controllers` | true |
| The personal data of a driver | `MotorcycleRental/src/MotorcycleRental.Application/DTOs/Driver/DriverResponse.cs` | true |
| Nothing shows that a document is of who sends it (TM-02) | `docs/risk-analysis.md`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs` | true |
| Nothing records who did an operation (TM-05) | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services` | true |
| The idempotency key does not carry the caller (TM-06) | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs`, `docs/adr/0009-idempotency-key.md` | true |
| The state of the outbox is three numbers, public (TM-07) | `MotorcycleRental/src/MotorcycleRental.Api/Health/OutboxStateEndpoint.cs`, D104 in `docs/milestones.md` | true |
| No origin is allowed by default (TM-08) | `MotorcycleRental/src/MotorcycleRental.Api/Cors/CorsSettings.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CorsTests.cs` | true |
| Limit of requests and of size (TM-09) | `MotorcycleRental/src/MotorcycleRental.Api/Limits/LimitSettings.cs`, `MotorcycleRental/src/MotorcycleRental.Api/Limits/RateLimiting.cs`, `MotorcycleRental/src/MotorcycleRental.Api/Limits/RequestSizeMiddleware.cs` | true |
| Lists come in pages (TM-10) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/Pages.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ListPagesTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ReadWithoutRentalsTests.cs` | true |
| A field sent many times (TM-11) | `MotorcycleRental/tests/MotorcycleRental.UnitTests/Api/RequestBodyFormatterTests.cs` | true; the source was changed and read again |
| Expired keys are removed (TM-12) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Idempotency/IdempotencyStore.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/IdempotencyStoreTests.cs` | true |
| The rules of the date of a return and their known limit (TM-13, TM-14) | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs`, `docs/risk-analysis.md` | true |
| A document takes the digits 0 to 9 only (TM-15) | `MotorcycleRental/tests/MotorcycleRental.UnitTests/Domain/DriverDocumentTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/DriverSignUpTests.cs` | true |
| Concurrent requests are held by the database (TM-16) | `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ConcurrencyTests.cs`, `docs/adr/0006-concurrency.md` | true |
| No ceiling on the bill (TM-17) | `docs/adr/0002-azure-services-and-cost.md`, `infra/bootstrap.sh` | true, with a reservation: the record speaks of after the free trial |
| An unexpected error shows no inside detail (TM-18) | `MotorcycleRental/src/MotorcycleRental.Api/Errors/ErrorAnswer.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ErrorStatusTests.cs` | true |
| The published database has no password (TM-19) | `infra/database.json`, `infra/api.json`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/ManagedIdentityDatabase.cs` | true in the template |
| The application does not change the tables (TM-20) | `MotorcycleRental/migrator/database-roles.sql`, `MotorcycleRental/migrator/run.sh` | true |
| The database can be reached from any address of Azure (TM-21) | `infra/database.json`, D78 in `docs/milestones.md` | true |
| The commands the code writes itself send values as parameters | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Idempotency/IdempotencyStore.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories` | true |
| An event is stored, confirmed and delivered again without a second copy (TM-24, TM-25) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/EventQueueTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/OutboxTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/MotorcycleRegistrationTests.cs` | true; the sources were added and read again |
| A good event can be set aside with no warning (TM-26) | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs`, `docs/risk-analysis.md` | true |
| An event holds no personal data | `MotorcycleRental/src/MotorcycleRental.Domain/Events/MotorcycleCreatedEvent.cs` | true |
| Only the worker sends and reads | `MotorcycleRental/src/MotorcycleRental.Worker/WorkerHost.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/DependencyInjection.cs` | true |
| The published environment has no broker | `infra/api.json` | true in the template |
| The name of a photo is made by the server and stays in the folder (TM-28) | `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Infrastructure/TempStorageServiceTests.cs` | true |
| A photo is accepted by its extension and kept in a temporary folder (TM-29) | `MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs` | true |
| A replaced photo stays; the API returns no photo (TM-30, TM-31) | no call of `DeleteFile` in `MotorcycleRental/src`, `docs/risk-analysis.md`, `MotorcycleRental/src/MotorcycleRental.Application/DTOs/Driver/DriverResponse.cs`, `docs/milestones.md` | true |
| The pipeline has no stored key and is trusted for `main` only (TM-32, TM-33) | `infra/github-identity.sh`, `.github/workflows/deploy.yml`, D63 and D67 in `docs/milestones.md` | true; the acceptance of TM-33 was partial: the row is open (#305), read again |
| Six checks, no bypass, no approval (TM-34, TM-35) | `.github/rulesets/main.json`, D108 and D176 in `docs/milestones.md` | true in the file; the acceptance first cited did not support TM-35; the owner accepted it on 2026-12-29 (D176) |
| The deploy is started by hand only, and the Azure sign-in check too | `.github/workflows/deploy.yml`, `.github/workflows/azure-login.yml` | true |
| The owner turned the Azure environment off until the migration (section 1) | `.github/workflows/deploy.yml`, `.github/workflows/azure-login.yml`, `README.md` | true, by the comments of the two workflows |
| The owner chose Keycloak as the local provider (section 6) | told by the owner on 2026-12-29; `docs/Estudos/guia-de-estudo.md` (#307) and the plan of #282 | true: not in `main` when first read, named by the study guide since |
| Secrets are looked for (TM-36) | `.github/workflows/gate.yml`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/VersionedSettingsTests.cs` | true |
| A vulnerable package stops the restore (TM-38) | `.github/workflows/ci.yml`, `MotorcycleRental/Directory.Build.props` | true |
| Tools and base images are not audited (TM-39) | `MotorcycleRental/Dockerfile`, `docs/risk-analysis.md` | true |
| The registry is closed to anonymous access (TM-40) | `infra/platform.json` | true in the template |
| From zero to one replica, HTTPS only | `infra/api.json` | true in the template |
| Three identities | `infra/platform.json`, `infra/migration-job.json`, `infra/github-identity.sh` | true |
| The local ports answer to the machine only (TM-42) | `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/smoke-test.sh` | true |
| The client agent is isolated (TM-43) | `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/client-agent/proxy/allowed-hosts` | true |
| Local passwords are random | `MotorcycleRental/init-env.sh`, `MotorcycleRental/docker-compose.yml` | true |
| The method and the path of a request are cleaned before they are logged (TM-52) | `MotorcycleRental/src/MotorcycleRental.Application/Common/LogValue.cs`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/LogValueTests.cs` | true; first found false as "each value", corrected and read again |
| One log entry for each request (TM-53) | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestLogTests.cs` | true |
| The daily cap of the log (TM-54) | `infra/platform.json`, `docs/risk-analysis.md`, `docs/milestones.md` | true |
| 404 for the resource of another is a decision with no code yet | D150 in `docs/milestones.md` | true |
