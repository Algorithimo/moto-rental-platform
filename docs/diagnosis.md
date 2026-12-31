# Diagnosis: the code against the happy path

Written on 2026-12-22 for issue #1, from commit `3dd2bc3`. It is a record of the code of that day, with later notes; what the code does today is in [process.md](process.md).

The product scenario (an administrator registering motorcycles, drivers renting them) is portfolio fiction. The code described here is real. This page states what the code does today against the six steps of the goal in [roadmap.md](roadmap.md); it fixes nothing.

**How to read it.** Every statement was checked by opening the code, and cites the file and line. Nothing was started, so run-time behaviour is "read, not run" unless marked otherwise. The one command that was run is the build (output in [issues/001-diagnosis/evidence](issues/001-diagnosis/evidence/)). No usage number appears here because none was measured.

## Summary

| Step | Covered today | Main gap | Issues |
|---|---|---|---|
| 1. Administrator signs in and registers a motorcycle | Registration, validation, unique plate | No authentication at all | #28, #29 |
| 2. Event and notification for the cutoff year | Publish, consume, store | Nothing open in the code (the event that could be lost after the commit was resolved by #56; no way to read notifications was resolved by #20, to be verified at the public URL; #20 is closed; the year fixed in code and the rule mixed with RabbitMQ code were resolved by #21, the consumer inside the API process by #22) | #56, #21, #22, #20 |
| 3. Driver signs up and sends the licence photo | Sign-up, validation, upload endpoint | Storage is a local folder with an invented URL (resolved by #24); photo not required to rent | #24, #57 |
| 4. Driver sees motorcycles and plans, starts a rental | Rental creation with its rules | No endpoint for available motorcycles or plans (resolved by #19, to be verified at the public URL; #19 is closed); start date rule differed (resolved by #5); not safe under concurrent requests (resolved by #64) | #19, #5, #64 |
| 5. Return with penalty or extra days | The calculation | There was no test, a return before the start gave negative days and the end date was never recorded (all three resolved by #5) | #5 |
| 6. Operator follows a rental end to end | Log lines and a request identifier | No traces, no metrics, nothing crosses the broker | #41, #42, #43 |

## Step 1: the administrator signs in and registers a motorcycle

**Covered**

- Registration, list with plate filter, read, plate change and removal exist under `api/admin/motorcycles`: `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:11`, routes at lines 29, 47, 67, 85 and 103.
- The plate format is validated in the request (`MotorcycleRental/src/MotorcycleRental.Application/Validators/CreateMotorcycleRequestValidator.cs:34`) and again in the domain (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/Plate.cs:23`). **Changed by #275:** the request no longer has a format of its own, it asks the rule of the domain.
- A second motorcycle with the same plate is refused by a check before saving (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:63`) and by a unique index (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/MotorcycleConfiguration.cs:38`).
- A motorcycle with rental records cannot be removed (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:245`), and its plate cannot change during an active rental (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Motorcycle.cs:30`).

**Missing or diverging**

- **No authentication.** The pipeline calls only `UseAuthorization` (`MotorcycleRental/src/MotorcycleRental.Api/Program.cs:119`); no authentication scheme is registered and no controller carries an authorization attribute (search saved in evidence: no match for `Authorize`, `AddAuthentication` or `JwtBearer`). "Signs in" does not exist: anyone who reaches the API is the administrator. Issues #26 to #30. Note of 2026-12-29: since #28 the API asks for a token of the identity provider, and each endpoint for a role; the rest is #29 and #30.
- The check for a duplicate plate and the save are two separate steps; the unique index is what really protects, and its violation is not translated into a business answer (no handling of a unique violation anywhere: search saved in evidence). Read, not reproduced. **Resolved by #64:** the violation is now answered as "Plate already exists".

## Step 2: the registration publishes an event; a consumer stores a notification

**Covered**

- When the diagnosis was made the service published a "motorcycle created" event after saving, through an interface (`IMessagePublisher`). Since #56 it stores the event with the motorcycle (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:91`) and the worker sends it, with a RabbitMQ implementation of the same interface (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs:41`).
- A background consumer reads the queue, tries each message up to a fixed number of times with a growing wait (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs:124`, line 165) and sends a message that keeps failing to a dead-letter queue (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs:194`). Since #211 it handles one message at a time (line 53), and a message that failed for a reason that can pass stays in the queue, with no limit of attempts (line 104).
- The event is stored when the year of the motorcycle matches. Since #21 that rule is in the application, with no type of the broker (`MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs:25`), and the consumer only hands the message over (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs:217`); the same event is stored once.

**Missing or diverging**

- **The event could be lost. Resolved by #56.** The motorcycle was committed first and the event was published afterwards, outside any transaction, so a publication that failed after its retries left a motorcycle with no event. Now the motorcycle and the event are committed together (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:92`), and a dispatcher in the worker sends the waiting events in order until the broker confirms each one (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/OutboxRepository.cs:49`).
- **The cutoff year was fixed in code** as 2024. Resolved by #21: it is the setting `Notifications:CutoffYear`, 2024 when absent (`MotorcycleRental/src/MotorcycleRental.Infrastructure/DependencyInjection.cs:50`).
- **The consumer ran inside the API process. Resolved by #22.** It is now registered only by the worker (`MotorcycleRental/src/MotorcycleRental.Infrastructure/DependencyInjection.cs:97`), a process with no HTTP endpoint (`MotorcycleRental/src/MotorcycleRental.Worker/WorkerHost.cs:22`); since #56 the API neither reads nor publishes. Since #21 the rule the consumer applied is behind an interface of the application, so another transport only has to call it.
- **The broker is chosen by one setting. Changed by #15.** The setting is now `Messaging:Provider`, with the values `None` and `RabbitMQ` (`MotorcycleRental/src/MotorcycleRental.Infrastructure/DependencyInjection.cs:59`, and lines 94 and 114 for the worker); an unknown value stops the start. The versioned settings choose `None` (`MotorcycleRental/src/MotorcycleRental.Api/appsettings.json:16`), so the API starts with no broker. Since #56 it needs none: it stores its events, and the publisher, which is only in the worker, connects at the first publication (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs:81`). With `RabbitMQ` chosen, the consumer connects when the host starts and rethrows on failure (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs:44`, line 70). Without a reachable broker the consumer fails at start, and an unhandled failure of a background service stops the host by default in this runtime. Since #22 that host is the worker: the API has no consumer and stays up, answering 503 on `/health/ready` and, since #56, 201 on a registration (`docs/milestone-1/056-outbox/evidence/after-no-broker.txt`; it was 500).
- **A stored notification cannot be read.** No controller or application service mentions the stored events (search saved in evidence); they are reachable only through the repository. Issue #20. **Resolved by #20:** `GET /api/admin/notifications` lists them, newest first, in pages (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/NotificationsController.cs:31`).
- Nothing stops the same event from being stored twice if the broker delivers it twice (no event identifier is checked before saving). Read, not reproduced. **Resolved by #21 and #56:** the consumer checks the id of the event, a unique index is the guard, and every delivery of one event carries the same id.

## Step 3: a driver signs up and sends the licence photo

**Covered**

- Sign-up and read exist under `api/drivers` (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:85`, lines 46 and 62).
- Company number and licence number are validated (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/CNPJ.cs:19`, `MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/CNH.cs:19`), the driver must be 18 or older (`MotorcycleRental/src/MotorcycleRental.Application/Validators/CreateDriverRequestValidator.cs:32`), and both numbers are unique by check (`MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs:64`, line 70) and by index (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/DriverConfiguration.cs:39`, line 56).
- The photo is sent to its own endpoint (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:108`), and storage sits behind an interface (`IStorageService`).

**Missing or diverging**

- **Storage is temporary.** The only implementation writes to a folder beside the running process (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs:16`), returned an address nothing served, and its download returned an empty stream until #278 removed it with the delete, which nothing called either. In a container that scales to zero the files disappear. Resolved by #24 (2026-12-30): with `Storage:Provider` set to `AzureBlob`, as in the Compose file, the photos are in Blob Storage (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs:30`); the folder stays as the default.
- **The file name comes from the client** and is joined to the folder path. Read, not tested: a name with parent-folder segments is not rejected. Issue #24. Fixed by #158: the server makes the name, reading only the extension of the one sent (`MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs:180`), and the storage refuses a name that resolves outside its folder (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs:92`).
- **Only the extension is checked** (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs:31`, in the domain since #164). Resolved by #24: the first bytes have to be of the format of the name. Until then the content of the file was not inspected and, beyond "not empty" (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:118`), the only limit is of size, since #161: a photo over `RequestLimits:MaxPhotoBytes` is refused with 413 (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:123`).
- **The photo is not required to rent.** The rental checks the licence category and nothing about the photo (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:78`). Issue #57.

## Step 4: the driver sees available motorcycles and plans and starts a rental

**Covered**

- A rental is created by `POST api/rentals` (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:110`).
- Only a driver with category A or AB rents (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:64`); a driver with an active rental is refused (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:82`); a motorcycle with an active rental is refused (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Motorcycle.cs:46`). Since #164 the entity refuses all three when it is built (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:62`).
- The plans are 7, 15, 30, 45 and 50 days (`Domain/Enums/RentalPlan.cs`) with a daily rate each (`MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs:15`).

**Missing or diverging**

- **No endpoint lists available motorcycles.** The query exists only in the repository (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/MotorcycleRepository.cs:48`) and no service or controller calls it (search saved in evidence). The only list is the administrator's (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:29`). Issue #19. **Resolved by #19:** `GET /api/motorcycles/available` calls that query (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/AvailableMotorcyclesController.cs:28`).
- **No endpoint listed plans and prices**; they existed only inside the entity. **Resolved by #19:** the prices are one catalogue of the domain (`MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs:15`), read by the rental calculation and by `GET /api/rentals/plans` (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:31`).
- **The start date differed from the rule. Resolved by #5.** The code accepted any date after today, sent by the client; now the rental starts on the day after it is created and the request carries no date (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:48`).
- **Not safe under concurrent requests.** "Has an active rental" is read from memory after loading (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:70`, `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Motorcycle.cs:53`), then the rental is saved (`MotorcycleRental/src/MotorcycleRental.Application/Services/RentalService.cs:95`, line 96). The rental indexes are not unique (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/RentalConfiguration.cs:97`, line 100), and there is no transaction, lock or concurrency token (search saved in evidence). Read, not reproduced: two requests at the same moment can both pass the check. **Reproduced and resolved by #64:** 12 requests gave 12 rentals; two partial unique indexes now allow one active rental per motorcycle and per driver (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/RentalConfiguration.cs:104`).

## Step 5: on return, the total with the penalty or the extra-day charge

**Covered**

- Simulation and return exist (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:142`, line 176) and share one calculation (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:109`).
- Early return: the days used plus a penalty over the unused days, 20% on the 7-day plan and 40% on the 15-day plan (`MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs:15`, line 16). Late return: the plan total plus a fixed amount per extra day (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:138`).

**Missing or diverging**

- **No test covered any of it. Resolved by #5** for the rental rules: unit tests by example (`MotorcycleRental/tests/MotorcycleRental.UnitTests/Domain/RentalPricingTests.cs:11`).
- **A return before the start gave negative days. Resolved by #5:** it is refused (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:112`).
- **The other plans have no penalty** for early return: 30, 45 and 50 days fall into a default of zero (`MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs:17`). The original statement defines penalties only for 7 and 15 days, so this was recorded as a rule to confirm, not as a defect. Confirmed by the owner at the LCO gate and fixed by a test in #5.
- **The end date was never recorded. Resolved by #5:** the return sets it (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:100`, `MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/RentalPeriod.cs:31`).
- **A double return is refused only by a check in memory** (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:84`); two returns at the same moment can both pass. Read, not reproduced. **Reproduced and resolved by #64:** 12 returns were accepted with 12 amounts; the version of the row now refuses the second writer.
- The status "cancelled" exists (`Domain/Enums/RentalStatus.cs`) and nothing sets it. No issue: recorded as dead code for #3.

## Step 6: the operator follows a rental end to end

**Covered**

- Structured log lines to the console and to a file (`MotorcycleRental/src/MotorcycleRental.Api/Program.cs:38`, both written by `MotorcycleRental/src/MotorcycleRental.Api/Telemetry/LogLines.cs` since #41), and a request identifier returned in a header (`MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs:48`).
- Two health endpoints since #15: `/health` says the process answers and has no checks behind it, and `/health/ready` asks the database and, when one is configured, the broker (`MotorcycleRental/src/MotorcycleRental.Api/Program.cs:89`, lines 134 and 135). Before #15 there was only the first. Note of 2026-12-29: there are three since #194; `/health/outbox` tells how late the outbox is (`MotorcycleRental/src/MotorcycleRental.Api/Program.cs:137`).

**Missing or diverging**

- **No traces and no metrics.** No OpenTelemetry package is referenced (search saved in evidence). Issue #41.
- **The request identifier does not cross the broker**: the event carries no correlation, so a registration and its notification cannot be joined. Issue #42.
- **There is no panel.** Issue #43.

## What blocks publishing, outside the six steps

| Finding | Evidence | Issue |
|---|---|---|
| The runtime was .NET 9, out of support. **Resolved by #4**: .NET 10 | `MotorcycleRental/src/MotorcycleRental.Api/MotorcycleRental.Api.csproj:4` | #4 |
| No test project (resolved: unit tests by #5 and #6, integration tests by #7), no pipeline (resolved by #9), no image of the API; Compose starts only the database, its admin tool and the broker (resolved by #11: `MotorcycleRental/Dockerfile`, and the API is a service of the Compose file) | `MotorcycleRental/docker-compose.yml:4`, lines 23 and 36; tracked files in evidence | #5 to #9, #11 |
| User names and passwords in versioned settings (resolved by #15: the settings files carry none, checked by a test, and the Compose file reads its passwords from a file that is not versioned, written by `MotorcycleRental/init-env.sh`) | `MotorcycleRental/docker-compose.yml:9` | #15 |
| The API documentation page was enabled only in the Development environment (resolved by #15: the setting `Swagger:Enabled`) | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs:118` | #15 |
| The schema was created by `EnsureCreated` in Development, which conflicts with migrations applied by a pipeline (resolved by #15: the migrations run at start only when `Database:MigrateOnStartup` is on; applying them from the pipeline is #18) | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs:152` | #15, #18 |
| Any origin could call the API (resolved by #159: only the origins of the setting `Cors:AllowedOrigins`, none in the versioned settings) | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs:113` | #159 |
| The README claimed retry with Polly; the package was referenced and never used, and retry is a hand-written loop. **Resolved by #3**: package and claim removed, the README describes the loop | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Services/RetryService.cs:30` | #3 |
| The README claimed "100%" and readiness for production, and its sample plate was rejected by the validation. **Resolved by #3** | `README.md:1` | #3 |
| The README and the original statement named the company that issued the challenge. **Resolved by #3** in the files; the name remains in the git history | `README.md:1`, `MotorcycleRental/docs/README.md:1` | #3 |
| Generated files were versioned in the Domain project, and a file in `Domain/Services` held an empty class. **Resolved by #3**: files removed | `MotorcycleRental/src/MotorcycleRental.Domain/MotorcycleRental.Domain.csproj:1` | #3 |

## Corrections to what was written before this diagnosis

- `CLAUDE.md` said the API does not start without a reachable RabbitMQ because the publisher connects in its constructor. The effect stands, but the cause at start is the consumer; and there is a way out that was not recorded: an empty `RabbitMQ:HostName` selects a publisher that only logs and registers no consumer. The line under "Known hurdles" was completed in the same pull request.
- [process.md](process.md) lists ten divergences. This diagnosis confirms them and adds none; the divergence about concurrency also applies to the duplicate plate check of step 1.

## Not verified

- Nothing was run except the build. Whether the API starts, and how it fails without the broker, was read and not observed; #4 observed the start with no broker, #11 observed the API in a container with a wrong broker and a wrong database ([evidence](issues/011-dockerfile/evidence/02-smoke-test-can-fail.txt)), and #15 changes it.
- The race conditions were concluded by reading. #64 reproduced them with tests before the fix was chosen ([evidence](issues/064-concurrency/evidence/01-defect-reproduced.txt)).
- The file name with parent-folder segments was not tried. #24 tests it. Note of 2026-12-29: fixed by #158, as told above.
