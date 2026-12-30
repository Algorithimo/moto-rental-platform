# Plan of #24: the licence photo in Blob Storage, with a local equivalent in Compose

Approach: bdd+tdd

Issue: [#24](https://github.com/Algorithimo/moto-rental-platform/issues/24). It meets FT-041 and FT-042, and #323 leaves FT-048 to it. Everything is local and free: nothing is created on Azure, and `infra/` and `.github/` are not touched. Planned from `main` at 1926d7a.

## Practice

**Specification by example**, the practice the issue names: the rules are few, each has a clear example, and the examples become tests with the same name. It was kept because the hard part is what happens when a step fails between two stores (the database and the storage), and that is what scenarios tell best.

The storage is a real emulator in a container in the integration tests, as PostgreSQL and RabbitMQ are, and a fake in the unit tests.

### How it is today, read in the code

| Subject | Today | Where |
|---|---|---|
| Storage | A folder under the current directory; the only operation is the upload | `Infrastructure/Storage/TempStorageService.cs`, `Application/ExternalServices/IStorageService.cs` |
| Acceptance | By the extension of the name | `Domain/ValueObjects/LicencePhotoFormats.cs` |
| Replacement | The link changes; the previous photo stays (TM-30) | `DriverService.UpdateCNHImageAsync` |
| Reading back | No endpoint | `DriversController` |
| Two photos together | The last to save wins. `Driver` has no row version, so **only a removed driver is a conflict**: SUC-10 E6 and FT-048 say more than the code does. Confirmed: the only `IsRowVersion` is in `RentalConfiguration.cs`, line 92 | `DriverConfiguration.cs`, `UnitOfWork.cs` |
| Retry of the save | None: `DriverService` does not receive `IRetryService` | `DriverService.cs` |

### What is built

1. **The provider is chosen by a setting**, in the way of `MessagingProviderSetting`: `Storage:Provider` is `Folder` (also when absent) or `AzureBlob`; another value stops the start. `AzureBlob` needs `Storage:ConnectionString`, and stops the start without it. Compose and the integration tests use `AzureBlob`.
2. **`IStorageService` gains three operations** beside the upload, and the upload returns the name it stored, not an address:

   | Operation | Contract |
   |---|---|
   | `UploadFileAsync(stream, name, contentType)` | Stores, or throws |
   | `ListAsync(folder)` | The names under a folder; empty when there is none. Throws when the storage does not answer |
   | `ReadAsync(name)` | The whole content, or null when it is not there |
   | `TryRemoveAsync(names)` | Never throws. A name that is not there counts as removed. At the first failure it stops, logs one warning and leaves the rest for the next photo |

   The `catch` of the removal is in the adapter, because a service has none (pattern of `CLAUDE.md`).
3. **The blob adapter**: one container, `licence-photos`, created with no public access by the first operation that needs it. It throws what the SDK throws (`RequestFailedException` for an HTTP error, `AggregateException` after a retry, `OperationCanceledException` for a limit of time), and the middleware answers the three with 500: `ErrorAnswer` gives 409 only to `BusinessRuleException` and `InvalidDomainOperationException`. `TryRemoveAsync` catches the three. The upload is `UploadAsync(Stream, BlobUploadOptions)` with no `Conditions`, which writes over a blob of the same name; the overload with `(Stream, bool)` is not used, because it can throw when a retry finds the blob already there.
4. **Limits of the client of the storage, set in code**: `Retry.NetworkTimeout` of 5 seconds for each try and `Retry.MaxRetries` of 1, which is two tries with about 0.8 seconds between them. A list, an upload, a removal or the start of a read on a storage that does not answer fails in about 11 seconds. **The whole of a read has a limit of its own, 12 seconds**, by a `CancellationToken` made inside the adapter: a read that stops in the middle of the content is opened again by the SDK up to five times, whatever `MaxRetries` says, and would take about 30 seconds. Twelve lets the two tries of the start finish first.
5. **The order of an upload**: read the driver; check the photo; **list the names in the folder of the driver**; upload the new one; save the reference; remove the names listed. No transaction is open while the storage is asked.
6. **The driver gains a row version** (`xmin`, as `Rental` has, [ADR 0006](../../adr/0006-concurrency.md)).
7. **The column `CNHImageUrl` keeps only the name of the blob** (`cnh/{driver}/{32 hexadecimal digits}.png`). The answer of the API gives in `cnhImageUrl` the address that reads the photo, `/api/drivers/{id}/cnh-image`, or null when there is none.
8. **`GET /api/drivers/{id}/cnh-image`**, for `Policies.DriverOrAdministrator`, with `Caller.MayRead`.
9. **The photo is accepted by its name and by its content**: an extension of the list (`.png`, `.bmp`, `.jpg`, `.jpeg`) and a content of that same format.

### Why the list is read before the upload

It is what bounds the storage to one photo for each driver after each photo accepted, with no clock and no scheduled job. Everything in the list was there before the photo of this request, and the list is read after the driver:

- the previous photo and what an earlier failure left are in it, and go;
- a photo sent by a request that read the driver after this one saved is not in it, because it was uploaded later: it is never removed by mistake;
- a photo of a request that read the driver before this one saved may be in it, but the version refuses that request, so no reference points to it.

This holds only while the row version exists: the two come together.

### Decisions taken, with the recommended option

| # | Decision | Reason |
|---|---|---|
| D221 | `Storage:Provider` is `Folder` or `AzureBlob`; absent means `Folder`. Compose uses `AzureBlob` with the emulator Azurite. `/health/ready` does not ask the storage | The scripts that start the API with no emulator (the characterization of #4, the guide of #281, the measurements of `perf/`) keep working unchanged. The API serves everything else with the storage down, so taking it out of service would be worse; the same reason as the outbox |
| D222 | A photo that takes the place of another removes it after the save; the driver has a row version, so of two photos sent together one is refused with the 409 that exists | The text of SUC-10 E6 becomes true and no answer is new. Without the version, a removal could take the photo that the driver has |
| D223 | The content decides with the extension; the database keeps the name and the answer gives the address of the endpoint; links to the temporary folder become null; sizes are written in MB and KB in the refusal and in the document | See the sections below |

**Links of the temporary folder.** The migration writes null where `CNHImageUrl` starts with `/temp-storage/`. Those files were in the disk of a container and are gone with it; a reference that points to nothing would say "photo received" to the screen and answer 404 when read. The driver sends the photo again. Going back (`Down`) does not restore them.

**Extension and content that do not agree** (a JPEG named `cnh.png`) are refused, with the sentence of the other formats. The issue asks for the content "not only" the extension, and FT-047 refuses a name with no extension.

**The signature of each format**: PNG, the eight bytes `89 50 4E 47 0D 0A 1A 0A`; JPEG, `FF D8 FF`; BMP, `42 4D` and, at byte 14, a size of header that exists (12, 40, 52, 56, 64, 108 or 124), because two letters alone are the start of ordinary text.

**The size in the sentence.** The owner approved "5 MB" for the 413. `DocumentFacts.Size` writes "MiB" today. One formatter serves both, and writes MB, KB or bytes.

## Alternatives considered

**Practice**

| Option | Why not |
|---|---|
| `tdd` alone, seen as an adapter | The client sees new formats, refusals, one endpoint and one conflict |
| `verification` by infrastructure tests | No cloud resource in this issue; the container is checked in the list at the end |

**Where the photo is when no emulator runs**

| Option | Cost | Decision |
|---|---|---|
| The folder stays as a provider, and is the default | One small class that exists already | Chosen |
| The emulator is always needed, and the folder is deleted | `run.sh` of #4, `run-guide.sh` of #281 and `perf/outbox-baseline.sh` need a container more | No |
| No default: the API does not start without the setting | The same scripts change, and so does `infra/`, which this issue does not touch | No |

**How the previous photo goes**

| Option | Cost | Decision |
|---|---|---|
| Remove everything the driver had before this photo, after the save | One list for each photo | Chosen: it also cleans what a failure left |
| Remove only the photo the driver pointed to | Smaller, but what a lost answer or a failed removal left stays for ever | No |
| Expiry by a rule of the storage | A rule by age would remove the current photo too, unless each one is marked | No |
| A scheduled cleaning | A job, its clock and its tests | No |
| Always the same name for the driver | No second blob. But the photo changes before the database does, a half write loses the old one, and two formats need two names | No |

**Two photos at the same moment**

| Option | What the client gets | Decision |
|---|---|---|
| Row version | One is stored; the other gets the 409 that exists | Chosen: one line and no wait |
| Lock of the row of the driver, as [ADR 0011](../../adr/0011-motorcycle-row-lock.md) | Both 200, the second takes the place of the first; over three seconds, 409 | No: a transaction open while 5 MB travel to the storage, or two readings |
| As today, last one wins | Both 200 | No: the removal could take the photo the driver has. The text would be corrected instead of the behaviour |

**Reading back**

| Option | Decision |
|---|---|
| The API reads and answers the bytes | Chosen: the check of #29 decides at each reading, and the storage stays private |
| A signed address of the storage | No: whoever has the address reads until it expires, and the browser would need to reach the storage |
| Streaming from the storage to the client | No: a failure half way would come after the 200. With at most 5 MB, the whole content is read first |

## Behaviour (BDD)

D1 is a driver, D2 another one, A an administrator, as in the [functional test cases](../../functional-test-cases.md). "Stored" always says the two places: the database and the container.

### Sending a photo

1. **A photo of each format is stored in the private container** (criteria 1 and 3, FT-041)
   - Given D1 registered, with no photo
   - When D1 sends a PNG, a BMP, a `.jpg`, a `.jpeg` (each in a run of its own)
   - Then 200, and `cnhImageUrl` is `/api/drivers/{D1}/cnh-image`
   - And the container has one blob under `cnh/{D1}/`, with the bytes sent and the content type of the format, never the one the client declared
   - And the column has only its name, and of the other columns of the driver only `UpdatedAt` changed, as at every save (`AppDbContext.cs`)
2. **A name with path segments stays in the folder of the driver** (criterion 2, FT-041)
   - Given D1 registered
   - When a PNG named `../../../../escaped.png`, `/tmp/x.png`, `C:\x.png` or `..\..\x.png` is sent
   - Then 200, and the only blob of the container is `cnh/{D1}/` and a name the platform made
3. **The largest photo is accepted**: 5 MB exactly, 200, stored whole.
4. **A photo over the limit**: one byte more gives 413, "The photo is larger than 5 MB". Nothing is stored and the driver keeps what they had (FT-045).
5. **A content that is not of the format of the name is refused** (FT-047)
   - When `cnh.gif` with a GIF, `cnh` with no extension, `cnh.png` with text, `cnh.png` with a JPEG, `cnh.bmp` with a text that starts with "BM", or a `cnh.png` of three bytes is sent
   - Then 400, in the field `file`, "Invalid image format. Only PNG, BMP and JPEG are allowed". Nothing is stored
6. **The photo of another driver**: D2 sends a photo to the address of D1: 404, "Driver not found"; nothing is stored. The administrator with no role of driver: 403, as today.

### Taking the place of the previous photo

7. **The previous photo is removed** (FT-042)
   - Given D1 with a PNG
   - When D1 sends a BMP
   - Then 200; the driver has the BMP; the container has one blob of D1, the BMP, and the blobs of D2 are the same
8. **A refused photo does not touch the previous one**: after scenarios 4 and 5 with a photo already there, D1 still reads the first.

### Failures of the storage

9. **The storage is down**
   - Given D1 with a photo, and a storage that refuses connections
   - When D1 sends another
   - Then 500, "An error occurred while processing your request", as any failure nobody expected; the Error and its stack are in the log
   - And the database and the container are as before: D1 still has the first photo when the storage comes back
10. **The storage accepts the connection and does not answer**
    - Then the same 500, after the two tries of the first operation that got no answer (about 11 seconds), and not after a wait with no end
    - And the reference is not changed. Nothing in the database was held: another change of D1 is done meanwhile
11. **The storage fails half way through the upload**: 500, the reference is not changed. If a blob was left, no reference points to it, and the next photo accepted removes it.
12. **The answer of the upload is lost after the blob was stored**: the client of the storage tries once more and writes the same blob over itself. 200, one blob.
13. **The removal of the previous photo fails, or does not answer**
    - Then 200: the new photo is stored and is the one of D1. When the storage does not answer, the 200 comes after the two tries
    - And one warning is in the log; the previous blob is still in the container, and nothing gives its address
    - And when D1 sends a third photo, the container ends with that one only
14. **The previous photo was already removed by somebody else**: 200, no warning.
15. **The rest of the API with the storage down**: signing up, renting and `/health/ready` answer as before.

### Failures of the save

16. **Another photo of the same driver is saved meanwhile** (FT-048, SUC-10 E6)
    - Given D1 with a photo P0; the request of P1 has read the driver
    - When P2 is sent and saved, and then P1 is saved
    - Then P2 gets 200 and P1 gets 409, "The driver was changed or deleted by another request. Read it again and repeat the operation"
    - And D1 has P2, and the container has P2 only: the refused request removed its own blob
    - And P1 sent again gets 200 and takes the place of P2
17. **Several photos of one driver fired together**: each gets 200 or 409, at least one 200, no 500. The reference of D1 points to a blob that exists, with the bytes of one of the accepted ones. A blob that another request uploaded and could not remove is allowed, and goes with the next photo.
18. **The driver was removed meanwhile**: 409 with the same sentence, as today, and the blob of the request is removed.
19. **The removal of the refused blob fails too**: still the 409, one warning; the blob goes with the next photo.
20. **The save fails before the database does it** (connection dropped): 500, the reference is the previous one. The new blob is **not** removed, because the API cannot tell this from the next scenario; it goes with the next photo.
21. **The database saves and its answer is lost**
    - Then 500, and the new reference is stored
    - And the blob it points to is there: D1 reads the new photo. The previous blob is left, and goes with the next photo
22. **The save waits for a row that somebody else holds and does not get it** (no operation of the platform holds one; a person at the database can)
    - Then 500 when the command of the database times out, as every save of a driver today; the reference is the previous one
23. **A return and a photo of the same driver at the same moment**: both 200, in the two orders. The version of the driver does not reach its rentals.

### The client

24. **The client gets no answer and sends the photo again**: 200, it takes the place of the one before, and one blob is left. The state `photo-error` of the prototype already says so.
25. **The client leaves after sending the whole photo**: the work goes on to the end, because the operation receives no signal of cancellation. The photo is stored once, with its reference, and nobody gets the answer.

### Reading the photo

26. **The driver and the administrator read it** (new functional case)
    - Given D1 with a photo
    - When D1 asks, or A asks
    - Then 200, the bytes that were sent and the content type of the format
27. **Who may not read it**: no token, 401; D2, 404 with "Driver not found", the same as for an id nobody has; an account with no role, 403.
28. **A driver with no photo, or whose blob is not there**: 404, "No photo of this driver is stored". Nothing is changed.
29. **The photo is replaced between the reading of the driver and the reading of the blob**
    - Then 200 with the new photo, as if the request had arrived after: a blob not found makes the API read the driver once more
    - And if the second one is gone too, 404, "No photo of this driver is stored", and the driver asks again
30. **The storage is down, does not answer, or stops in the middle of the content**
    - Then 500, and never a 200 with half a photo: at once when the connection is refused, after about 11 seconds when nothing answers, and after 12 seconds when the content stops half way
    - And nothing is changed: when the storage is back, the same request reads the photo

### Start and data from before

31. **A link of the temporary folder**: after the migration, `cnhImageUrl` is null, the photo answers 404 as in scenario 28, and D1 can send one. The other columns are the same.
32. **The setting**: absent, the folder; `AzureBlob`, the storage; another value, or `AzureBlob` with no connection string, stops the start with the name of the setting in the message and never its value when it is the connection string.
33. **The API starts with the storage down**: it starts and serves; the container is created by the first photo after the storage is back.
34. **Two first photos create the container together**: both are stored.

| Criterion | Scenarios |
|---|---|
| 1. A blob in the private container of the emulator | 1, 34, and the check of the stack |
| 2. A name with path segments stays in the folder | 2 |
| 3. Only the reference in the database | 1 |
| Signature and size | 3, 4, 5 |
| Authorised reading | 26 to 30 |
| A replaced photo does not stay (comment of the audit) | 7, 13, 16 to 21 |

## Test plan (TDD)

Paths are under `MotorcycleRental/`. Each cycle is one commit, red then green, with the whole build passing.

### Cycle 1: the formats (scenario 5, part of 1)

- Unit, `tests/MotorcycleRental.UnitTests/Domain/LicencePhotoFormatsTests.cs`: each format accepted by name and content, in any letter case; each mismatch refused; a content shorter than the signature; a BMP with each size of header; the sentence names the three.
- Code, `src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs`: a table of format, extensions, media type and test of the first bytes. `Accept(fileName, start)` and `MediaTypeOf(name)`. `Names` feeds the sentence and the document.
- Code, `src/MotorcycleRental.Application/Services/DriverService.cs`: read the first bytes, put the stream back at the start, check. `UpdateDriverCNHImageRequest.ContentType` is deleted, with its uses: the media type comes from the format.
- Tests that send made-up bytes get real ones from one helper in each project, `Support/Photos.cs` (`Png`, `Bmp`, `Jpeg`): `LicencePhotoNameTests`, `EachOperationRefusalTests`, `ErrorKindTests`, `ExpectedRefusalLogTests`; `LicencePhotoUploadTests`, `RequestLimitTests`, `RefusalSentenceTests`, `CrossDriverTests`, `ApiDocumentTests`, `ErrorStatusTests`, `RequestMistakeTests`, `TwoPeopleTests`, `ReadWithoutRentalsTests`, wherever a 200 is expected.

### Cycle 2: the sentence of the size (scenario 4)

- Unit: the formatter writes "5 MB", "48 KB" and "1000 bytes". Integration: `RequestLimitTests` asks for the sentence; `ApiDocumentTests` expects "3 MB" and "48 KB" where it has MiB and KiB.
- Code: `Size` leaves `src/MotorcycleRental.Api/OpenApi/DocumentFacts.cs` for `src/MotorcycleRental.Api/Limits/ByteSize.cs`; `DriversController` and `DocumentFacts` use it.

### Cycle 3: the setting and the folder (scenarios 32, 2)

- Unit, new `Infrastructure/StorageProviderSettingTests.cs`, in the form of the tests of the messaging provider: absent, both values, unknown, no connection string.
- Unit, `Infrastructure/TempStorageServiceTests.cs`: the upload returns the name; list, read, read of what is not there, removal, removal twice, a removal that fails does not throw; every operation refuses a name outside the folder.
- Code: `src/MotorcycleRental.Application/ExternalServices/IStorageService.cs`; `src/MotorcycleRental.Infrastructure/Storage/StorageProvider.cs` (new), `TempStorageService.cs` (its comment stops saying it will be replaced), `DependencyInjection.cs`; `Support/Fakes.cs` of the unit tests.

### Cycle 4: the blob adapter against the emulator (scenarios 9 to 14, 30, 34)

- Integration, new `tests/MotorcycleRental.IntegrationTests/BlobStorageTests.cs`: upload with its content type, list of one folder only, read, read of nothing, removal; the container has no public access and an anonymous request is refused; two first uploads together; port with nobody listening; an answer that never comes; a read that stops in the middle of the content, which ends at the total limit; an upload whose answer is lost; a removal that fails with each of the three exceptions, and does not throw; a name already removed.
- Integration, `Support/ApiFixture.cs`: a container of the emulator beside PostgreSQL, made with the generic builder of Testcontainers, the same pinned image as Compose, and an account and a key made up at each run; `Storage:Provider=AzureBlob` for every host. The address uses the IP (`container.Hostname` gives 127.0.0.1) and never the text "localhost": the SDK reads the account from the path only when the host is an IP or the port is one of a short list, and here the port is random. No test package is added.
- Integration, `Support/StorageDoor.cs` (new): a message handler under the client of the storage that fails, hangs or loses the answer for a method chosen by the test, or stops the content half way. The tests shorten the limits; one test reads the ones the product uses, the total of the read included.
- Code: `Azure.Storage.Blobs` 12.30.2 in `src/MotorcycleRental.Infrastructure/MotorcycleRental.Infrastructure.csproj` (it raises `Azure.Core` to 1.60.0 and brings `Apache.Arrow` 22.1.0, so run `dotnet restore MotorcycleRental/MotorcycleRental.sln --force -p:AuditAsError=true` right after adding it, as the [cloud guide](../../guide/cloud.md) says); `Storage/BlobStorageService.cs` (new); the client as a singleton in `DependencyInjection.cs`.
- Unit, `Architecture/ArchitectureTests.cs`: "Azure." enters the technologies the application must not reference.

### Cycle 5: the version, the reference and the migration (scenarios 16, 18, 23, 31)

- Integration, `RefusalSentenceTests`: new `A_photo_sent_while_another_photo_of_the_driver_is_saved_is_told_that_the_driver_changed` (red today: 200), with the interceptor that exists, and `A_return_saved_while_a_photo_of_the_driver_is_stored_is_accepted`. The two tests about a photo that exist stay as they are.
- Integration, new `LicencePhotoMigrationTests`: the row with an old link, written by SQL at the migration before, reads as in scenario 31.
- Code: `Driver` version in `Data/Configurations/DriverConfiguration.cs`, with the lines of `RentalConfiguration`; **one** migration, `LicencePhotoReference`, with the version and the `UPDATE` of the old links.
- Script, `docs/milestone-1/162-migration-identity/local-transition-test.sh`: line 159 counts one migration more. The number of tables does not change.

### Cycle 6: the order of the upload (scenarios 1, 7, 8, 11, 13, 16 to 22, 24, 25)

- Unit, `Application/LicencePhotoNameTests.cs`: the reference is the name and the answer is the address. New `Application/LicencePhotoReplacementTests.cs`, with the fakes: everything listed is removed after the save and never before; a refusal removes its own blob and only it; a failure that is not a refusal removes nothing; a photo uploaded by another request after the save is not removed.
- Integration, `LicencePhotoUploadTests.cs`: the folder leaves, the container enters; each scenario above through HTTP. The save whose answer is lost needs an interceptor of the command, as `FirstDeleteAnswerIsLost` in `RefusalSentenceTests`: this save is one command and opens no transaction, so `FirstCommitAnswerIsLost` would never act. The test asserts that the failure was injected.
- Integration, `ConcurrencyTests.cs`: scenario 17, with `Together`.
- Code: `DriverService.UpdateCNHImageAsync`. The removals come after `ExpectedRefusal.HandledAsync`, as `CreateAsync` does its last check: success removes what was listed; a refusal with a blob uploaded removes that blob; an exception passes. The save stays out of `IRetryService`: a second try after a lost answer would find another version, answer 409, and remove the blob the driver has. A comment in the code says it.
- Code: `Mappings/DriverMappingExtensions.cs`, the address or null.

### Cycle 7: reading back (scenarios 26 to 30)

- Unit, new `Application/LicencePhotoReadingTests.cs`: who may read; no photo; the blob gone; replaced meanwhile, read once more.
- Integration, new `LicencePhotoReadingTests.cs`: scenarios 26 to 30 through HTTP.
- Integration, the tables that fail without a row:
  - `AuthorizationMatrixTests.Matrix`: `GET /api/drivers/{id}/cnh-image`; the form is sent only for POST.
  - `CrossDriverTests.Rows`: the same endpoint. The form only for POST; `Answer.FromAsync` reads JSON only when the answer is JSON; the driver whose rows expect 200 gets a photo before, and the assertion that no driver has a photo becomes "the same reference as before".
  - `EveryEndpointTests`: "200,400,401,403,404,429".
  - `ApiDocumentTests`: the success of this operation is an image, with the three media types and no `data`.
- Code: `IDriverService.GetCNHImageAsync(id, caller)`, `DriversController` with its XML comments, and the text of `DriverResponse.CNHImageUrl`. The driver is read again after `DiscardChanges()`, because the first one is still tracked. The media types are declared for the 200 only, `[ProducesResponseType(typeof(FileContentResult), 200, "image/png", "image/bmp", "image/jpeg")]` (the type is required), because `[Produces]` would also reach the refusals.

### Cycle 8: Compose

- `docker-compose.yml`: service `storage`, with the image of Azurite at the tag `3.38.0` (it knows the protocol of the package, so `--skipApiVersionCheck` is not used), the command `azurite-blob -l /data --blobHost 0.0.0.0 --disableTelemetry`, `AZURITE_ACCOUNTS` as `account:key`, which turns the default account off, the port 10000 inside (the SDK needs it to read the account from the path when the host is a name) and on `127.0.0.1:10000`, a volume on `/data`, the health check `["CMD","nc","-z","127.0.0.1","10000"]`, the network `motorcycle_rental_network` and **not** `client_agent_sandbox`. The API gets `Storage__Provider`, `Storage__ConnectionString` with `${STORAGE_KEY:?run "bash init-env.sh" in this folder first}`, and waits for it to be healthy. The worker gets nothing.
- `init-env.sh` and `.env.example`: `STORAGE_KEY`, random, in base64; added to a file that exists, as the others.
- `smoke-test.sh`: sends a photo as the test driver, reads it back and compares the bytes. The pipeline already runs this script, so `.github/` does not change.
- `Dockerfile`: the comment of `temp-storage` stops saying "until #24"; the folder stays, for the provider `Folder`.

### Scripts that send photos

- **`docs/issues/004-dotnet10/scenario.mjs` needs no change.** It sends a real PNG, which passes the check of the content, and a text named `licence.txt`, which is refused as before; its `run.sh` starts the API with no emulator, so the folder is used. Its output will differ from the saved one in the sentence of the formats, in `cnhImageUrl` and in the list of operations. The owner runs it; it was not run in this work.
- `docs/milestone-1/281-pages-match-code/run-guide.sh` runs the examples of `Guia_API.md`: the example refused for being `.jpg` becomes a `.gif`.
- `perf/` does not send photos.

### Pages, after the code

- `docs/functional-test-cases.md`: FT-037, FT-041, FT-042, FT-045 (5 MB), FT-047 (three formats), FT-048; one new case, FT-119, for the reading; sections 8 and 9, the counts and the version. `docs/system-use-cases.md`: SUC-09 with the flow of the reading, SUC-10 (main, A1, E3, E5; **E6 stays, because the code now does what it says**), section 9, the table and the count of endpoints. `docs/ui-test-cases.md`: UT-041, UT-043, UT-044.
- `docs/prototype/states.js` and `docs/prototype/README.md`: `photo-too-large` ("5 MB"), `photo-format` (a file of another format, with no "planned"), the hint "PNG, BMP or JPEG, up to 5 MB".
- `docs/requirements-specification.md` (FR-13, FR-14, NFR-09, DR-02), `docs/business-use-cases.md` (UC-07), `docs/process.md` and its model, `docs/architecture.md` (service, endpoint, column `xmin`, counts), `docs/test-plan.md`.
- `docs/threat-model.md`: TM-28 to TM-31 with their tests, and TB-4. `docs/risk-analysis.md`: RK-03 rated again; RK-63, the photo and its reference are in two places, and one can be lost without the other (a volume erased): the reading answers 404 and the driver sends it again.
- `docs/adr/0006-concurrency.md`: a dated note, the driver has a version too. `docs/milestones.md`: D221 to D223. `docs/milestone-2/roadmap-andamento.md`: the task, PA-99, the correction of its line 208, PA-108 and PA-109.
- `README.md` (settings, service, port, what the photo does), `Guia_API.md`, `docs/guide/testing.md` (the hurdle about the folder), `CLAUDE.md` (state, the pattern of the storage, counts), `docs/roadmap.md` and `docs/roadmap.html`. Records of past issues are not rewritten.

### Verification

The two suites are separate projects. Build once, then run them at the same time:

```bash
set -o pipefail
e=docs/milestone-1/024-licence-photo-storage/evidence
dotnet build MotorcycleRental/MotorcycleRental.sln
dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests --no-build > $e/unit.txt 2>&1 & u=$!
dotnet test MotorcycleRental/tests/MotorcycleRental.IntegrationTests --no-build > $e/integration.txt 2>&1 & i=$!
wait $u; echo "unit: $?"; wait $i; echo "integration: $?"
```

Pages and forms, also independent of each other:

```bash
node docs/tools/check-artifacts.mjs
node docs/tools/check-roadmap.mjs
node docs/issues/001-diagnosis/check-references.mjs
node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs
node docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs
bash docs/milestone-1/162-migration-identity/local-transition-test.sh
```

The local stack is a **disposable one, and never the development one**: the development database has one driver with an old link, which the migration would empty. The file `evidence/compose.disposable.yml` gives each service its own container name, image name and ports (the usual ones plus 20000; the lists of ports are replaced, not added to), and the address of Keycloak that goes with them (`KC_HOSTNAME` and `Authentication__Issuer` with the port 28180). The project name `i24` gives it its own volumes and networks.

```bash
cd MotorcycleRental
bash init-env.sh      # adds only what is missing
docker volume ls -q | sort > "${TMPDIR:-/tmp}/i24-before"
i24() { docker compose -p i24 -f docker-compose.yml -f ../docs/milestone-1/024-licence-photo-storage/evidence/compose.disposable.yml "$@"; }
i24 config | grep -E 'container_name|published|image:'   # read before starting: nothing of the development stack
i24 up -d --build --wait
bash check-ports.sh
# ... the checks of the table, with KEYCLOAK_URL=http://127.0.0.1:28180 for get-token.sh ...
i24 down --volumes    # only the volumes of i24
docker volume ls -q | sort | diff "${TMPDIR:-/tmp}/i24-before" -   # no difference
```

| Check | Expected |
|---|---|
| Sign up and send a PNG with the token of `get-token.sh driver` | 200, `cnhImageUrl` is the address of the API |
| `evidence/storage-check.mjs` lists the container with the key of `.env` (a request signed with the `crypto` of Node, no package; it never prints the key) | One blob, `cnh/{driver}/{name}.png`, and a container with no public access |
| `select "CNHImageUrl" from "Drivers"` | The same name, and nothing else |
| `curl -i http://127.0.0.1:30000/<account>/licence-photos/<name>` with no signature | Refused (Azurite answers 403), no byte of the photo |
| `storage-check.mjs` signs a request with the default account of Azurite, its public key given in an environment variable and written in no file | Refused: a malformed `AZURITE_ACCOUNTS` makes Azurite go back to that account without a word |
| Send a BMP, list again | One blob, the BMP; the PNG is gone |
| `GET .../cnh-image` with the driver and with the administrator, compared with `cmp` | 200, the same bytes |
| The same with no token | 401 |
| `i24 up -d --force-recreate --wait storage api`, then read again | The photo is still there |
| `i24 stop storage`, then send a photo, read `/health/ready`, start it and read the photo | 500; 200; the previous photo |
| `smoke-test.sh`, in the pipeline of the pull request | Exit code 0. It has the ports and the container names of the development stack, so it is not run beside it on this machine |

Before the commit, `grep -rnE "Users|AccountKey=[A-Za-z0-9+/]" docs/milestone-1/024-licence-photo-storage/evidence` finds no path of the machine and no key. Before the first push, the scanner of secrets of `gate.yml` runs locally over the commits of the branch: whether it accepts `AccountKey=${STORAGE_KEY...}` in the Compose file was not checked.

### Left out on purpose

- Image processing and the screen (out of scope in the issue). Headers of security for all answers: #327.
- The identity that signs in to the storage in the cloud, the resource and the setting there: Milestone 5.
- A limit on the number of drivers or on the whole container: what bounds it is one photo of at most 5 MB for each driver, and one driver for each person (#29).
- The rule that asks for a photo before renting: #57.

## Decisions for the owner

Planned with the recommended option of each; nothing waits for the answer.

1. **PA-109: two photos of one driver at the same moment.** Recommended and planned: one is stored and the other gets the 409 that exists. The other option is a lock, with which both answer 200, and costs a transaction and a wait. Today both answer 200 and the last one wins, so this is a change that a client can see.
2. **PA-108: the provider when the setting is absent.** Recommended and planned: the folder, so no script changes. The migration to Azure then has to set `Storage:Provider` in `infra/api.json`, or the photos go to the disk of the container, as they did until now. The other option is to refuse to start without the setting.

Nothing in `.github/` is needed.

## Not confirmed

A researcher read the rest in the documentation and the public source; nothing was executed. What is still to be proved, and by what:

| To prove | By |
|---|---|
| Azurite 3.38.0 answers the package 12.30.2 with an account and a key of our own | The first test of cycle 4 |
| The limits of time end a call when planned, and the exceptions become 500 | Scenarios 10, 13 and 30 |
| A photo of 5 MB fits in the 5 seconds of a try | Scenario 3 |
| A retry writes over the blob; two first uploads create the container together | Scenarios 12 and 34 |
| A return does not change the `xmin` of the driver | Scenario 23 |
| The document has the three media types, and the refusals as problem details | `ApiDocumentTests`, cycle 7 |
| `nc` is in the image, for the health check; the account is read from the path at `http://storage:10000/<account>` | The start of the disposable stack and its first photo |
| The scanner of secrets accepts the Compose file | Its local run, before the first push |
