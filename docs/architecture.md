# Architecture overview

Version 1.22, 2027-01-02 (1.22 has the live channel, its two addresses and the table of changes, #69; 1.21 has the end-to-end test in the pipeline, #38; 1.20 has the screen of the return, #37; 1.19 has the screens of the rental and what the plans and a rental answer since #36; 1.18 says that a failed attempt to send is not in the trace and that each request for a charge is a trace of its own, #350; 1.17 says how a rental is followed and what `/health/charges` counts, #43; 1.16 has the trace that goes through the messages and the column where it waits, #42; 1.15 has the screens of the driver for the sign-up, the photo and the registration, #35; 1.14 has the traces and the metrics of the API and of the worker, and the dashboard that receives them, #41; 1.13 has the screen of the notifications, #34; 1.12 has the address that receives the events of the payment and the two columns they fill, #68; 1.11 has the screens of the fleet, #33; 1.10 has the charge that the worker asks for: its table, the call to the simulator and the address of its state, #320; 1.9 has the front end signing people in and calling the API with their token, #32; 1.8 takes out of `POST /api/rentals` that the licence photo asked before renting is planned, #57; 1.7 adds the front end, #31; 1.6 has the storage of the photos and the endpoint that reads one, #24; 1.5 names the page that is the home of the ports, of the order of the calls and of the states of a rental, #89; 1.4 adds the payment simulator, #67; 1.3 says that each driver reaches only what is theirs and adds the column and the endpoint of it, #29; 1.2 adds the decision record of the payment and of the live channel, #66; 1.1 adds the local identity provider, #27). Checked against the code at commit d9d301f, with the changes of #27, #29, #67, #24, #31, #32, #320, #68, #34, #41 and #42. Written under the owner's standing instruction; approved by the owner on 2026-12-30 ([milestones](milestones.md), LCA). Steps 16 and 17 of the method ([scope](scope.md)).

Derived from the code, the [requirements specification](requirements-specification.md), the [decision records](adr/README.md), the [threat model](threat-model.md) and the issues of [Milestone 2](milestone-2/README.md).

## 1. How to read this page

"Today" is the commit above. What does not exist yet is marked "planned", always with its issue. Each fact has one home, and the other pages link to it:

| Fact | Home |
|---|---|
| Running parts, local deployment, tables, endpoints, how each quality is addressed | this page |
| Ports, the order of the calls between the parts, and the states of a rental | [collaborations.md](collaborations.md) |
| Layers of the code and their dependencies; the Azure environment as its templates have it, turned off; its identities | [architecture-review.md](architecture-review.md) (in Portuguese) |
| The published environment as it should be in Milestone 5 | [architecture-target.md](architecture-target.md) (in Portuguese) |
| Threats and boundaries of trust | [threat-model.md](threat-model.md) |
| Options and reasons of a decision | its [record](adr/README.md) |
| The story of each evolution, with before, after and cost | [study guide](Estudos/guia-de-estudo.md), section 3 (in Portuguese) |

## 2. The parts and how they talk

Solid: exists today. Green and dashed: planned. Redis (#39) is deferred and is not drawn.

```mermaid
flowchart TB
  client(["Any HTTP client"])
  api["API"]
  worker["Worker"]
  db[("PostgreSQL")]
  broker[["RabbitMQ"]]
  photos[("Storage of the photos<br/>emulator of Blob Storage")]
  pgadmin["pgAdmin"]
  agent["Client agent"]
  proxy["Egress proxy"]
  idp["Keycloak"]
  payment["Payment simulator"]

  front["Angular front end<br/>sign-in and an area for each role"]
  telemetry["Dashboard of traces and metrics"]

  client -->|"requests"| api
  front -->|"requests with a token, from the browser"| api
  front -->|"sign-in, renewal and sign-out"| idp
  api -->|"rows, events, idempotency keys"| db
  api -->|"licence photos"| photos
  api -->|"connection check of /health/ready only"| broker
  worker -->|"reads the outbox and the charges, stores notifications"| db
  worker -->|"sends and consumes events"| broker
  worker -->|"asks for the charge of each return"| payment
  pgadmin -->|"queries"| db
  agent -->|"requests"| api
  agent -->|"calls its model provider"| proxy
  idp -->|"accounts, roles, keys"| db

  api -.->|"keys that check a token"| idp
  payment -->|"signed confirmation of a payment"| api
  api -.->|"what changed, over WebSocket"| front
  api -->|"spans and metrics"| telemetry
  worker -->|"spans and metrics"| telemetry
```

| Part | What it does | Talks to, and for what | Where in the code | State |
|---|---|---|---|---|
| API | Answers the HTTP requests; stores each event with the fact it tells and sends none | PostgreSQL: rows, events, idempotency keys. Storage of the photos: writes, lists, reads and removes. RabbitMQ: only opens a connection when `/health/ready` is asked | `MotorcycleRental/src/MotorcycleRental.Api` | exists |
| Worker | Sends the events of the outbox and consumes them; removes the sent ones after a time; asks the payment provider for the charge of each return, when `Payments:Provider` names one. No HTTP endpoint | PostgreSQL: outbox, notifications and charges. RabbitMQ: publishes and consumes. Payment simulator: the charges | `MotorcycleRental/src/MotorcycleRental.Worker` | exists |
| PostgreSQL | Keeps the data and, in a database apart, the accounts of Keycloak; keeps the rules that must hold under concurrent requests | – | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data` | exists |
| RabbitMQ | Carries the events of the motorcycles | – | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging` | exists |
| Storage of the photos | Keeps the licence photos in a container of blobs with no public access; only the API has the key. With `Storage:Provider` absent, a folder beside the API takes its place | – | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` | exists, an emulator on the local stack; the managed one is planned (#308) |
| pgAdmin | Page to look at the local database | PostgreSQL | `MotorcycleRental/docker-compose.yml` | exists |
| Client agent and egress proxy | Exploratory tester that plays a customer, with one way out | API; the model provider through the proxy | `MotorcycleRental/client-agent` | exists, on demand |
| Keycloak | Signs people in and says their role. It starts with a test administrator and a test driver | PostgreSQL: its accounts, roles and keys. Its tokens are asked for by a script, `MotorcycleRental/get-token.sh`, and by the front end (`web/src/app/auth/oidc-provider.ts`, #32) | `MotorcycleRental/keycloak` | exists, on the local stack only; its tokens checked by the API (#28) |
| Angular front end | Signs people in and shows the areas of their role. The administrator lists and registers motorcycles (#33) and sees the notifications (#34); the driver signs up, sends the photo of the licence and sees their registration (#35), chooses a plan and a free motorcycle, rents and sees their rentals (#36), and returns the motorcycle, seeing the amount before confirming (#37); `/status` says whether the API answers | The API and Keycloak, from the browser. The tokens stay in the memory of the page (D236), but for the ID token, which goes in the address of the sign-out. Its files and `/config.json` are served by nginx | `web` | exists, on the local stack only (#31, #32) |
| Payment simulator | Accepts a charge request for a rental and later sends a signed payment event. The worker sends that request after each return (#320) | Whatever address it is given: the signed events. In the Compose file that is the API, which checks each and marks the rental as paid (#68) | `MotorcycleRental/src/MotorcycleRental.PaymentSimulator` | exists, on the local stack only (#67) |
| Live channel | Tells the open screens what changed, a part of the API: a payment to its driver, a motorcycle rented or returned to every driver, a new notification to every administrator. Each message is a hint that carries ids. Each instance of the API reads the table of changes once a second while somebody is connected to it. `LiveUpdates:Enabled` turns it off | PostgreSQL: reads and removes the changes. The front end will connect to it, planned (#70) | `MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates`, `MotorcycleRental/src/MotorcycleRental.Application/LiveUpdates` | exists, with no screen that uses it yet (#69) |
| Traces, metrics and their view | The API and the worker send a trace of each request, with its commands of the database, one of each request for a charge, with the call to the payment simulator, and metrics; the trace of a registration goes on in the worker, through the outbox and the message, up to the notification, with no step for an attempt to send that failed (#350); the dashboard keeps them in a temporary file and shows them. Only a list of names leaves (D261), and with no `Telemetry:OtlpEndpoint` nothing is sent | – | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry`; the dashboard is an image of others, in `MotorcycleRental/docker-compose.yml` | exists, on the local stack only (#41, #42); a rental or a motorcycle is followed by its id with `MotorcycleRental/follow.sh` (#43, [how to](follow-a-rental.md)), its charges included (#350) |
| Redis | Cache | – | – | deferred (#39), see section 8 |

The payment simulator is a program from outside, and no real money moves. It answers at two addresses, each with a secret of its own: the charges (`PUT /charges/{rentalId}`, port 8090 of the machine) and the controls that a test uses to choose a delivery (`GET` and `PUT /mode`, port 8091). Its contract is [ADR 0012](adr/0012-payment-events-and-live-updates.md), and how to use it is in the [README](../README.md).

The code is six projects (`Api`, `Worker`, `Application`, `Domain`, `Infrastructure`, and `PaymentSimulator`, which shares nothing with the others); who depends on whom is drawn in [architecture-review.md](architecture-review.md), section 1.

## 3. Where it runs

Today it runs on one computer, from `MotorcycleRental/docker-compose.yml`. Every port is published on `127.0.0.1` only.

| Service | Image or target | Ports on the machine | Waits for | Starts |
|---|---|---|---|---|
| `postgres` | `postgres:16-alpine` | 5432 | – | always |
| `pgadmin` | `dpage/pgadmin4:latest` | 5050 | `postgres` started | always |
| `rabbitmq` | `rabbitmq:3-management-alpine` | 5672, 15672 | – | always |
| `storage` | `mcr.microsoft.com/azure-storage/azurite:3.38.0` | 10000 | – | always |
| `api` | `MotorcycleRental/Dockerfile`, default stage | 8080 | `postgres`, `rabbitmq` and `storage` healthy | always |
| `worker` | `MotorcycleRental/Dockerfile`, target `worker` | none | `postgres` and `rabbitmq` healthy, `api` started | always |
| `keycloak-db` | `postgres:16-alpine` | none | `postgres` healthy | always; it creates the database of Keycloak when it is missing, and ends |
| `keycloak` | `quay.io/keycloak/keycloak:26.8.4` | 8180 | `keycloak-db` ended with success | always |
| `payment-simulator` | `MotorcycleRental/Dockerfile`, target `payment-simulator` | 8090, 8091 | – | always |
| `telemetry` | `mcr.microsoft.com/aspire/dashboard:17.0.1` | 18888 | – | always; nobody waits for it |
| `web` | `web/Dockerfile` | 4200 | – | always; it is in a network of its own |
| `client-agent` | `MotorcycleRental/client-agent` | none | `api` and `egress-proxy` started | on demand |
| `egress-proxy` | `MotorcycleRental/client-agent/proxy` | none | – | on demand |

The cloud: the environment as the templates have it is in [architecture-review.md](architecture-review.md), section 2, and the one wanted is in [architecture-target.md](architecture-target.md). It is turned off since 2026-12-29 until Milestone 5.

## 4. Data model

One database of the platform. The history of the migrations is one more table, which belongs to EF Core and is not listed. Keycloak keeps its own tables in another database of the same server, which the platform does not read.

```mermaid
erDiagram
  Motorcycles ||--o{ Rentals : "MotorcycleId"
  Drivers ||--o{ Rentals : "DriverId"
  Rentals ||--o{ Payments : "RentalId"

  Motorcycles {
    uuid Id PK
    string Identifier
    int Year
    string Model
    string Plate UK
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  Drivers {
    uuid Id PK
    string Identifier UK
    string Name
    string CNPJ UK
    date BirthDate
    string CNHNumber UK
    string CNHType
    string CNHImageUrl
    string Subject UK
    xid xmin
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  Rentals {
    uuid Id PK
    uuid MotorcycleId FK
    uuid DriverId FK
    string Plan
    numeric DailyRate
    date StartDate
    date ExpectedEndDate
    date EndDate
    date ReturnDate
    numeric TotalAmount
    numeric PenaltyAmount
    numeric AdditionalAmount
    numeric FinalAmount
    string Status
    xid xmin
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  Payments {
    uuid Id PK
    uuid RentalId FK
    bigint AmountInCents
    string Status
    int Attempts
    string LastError
    timestamptz NextAttemptAt
    timestamptz AcceptedAt
    string EventId
    timestamptz ConfirmedAt
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  MotorcycleEvents {
    uuid Id PK
    uuid MotorcycleId
    string EventType
    jsonb EventData
    int Year
    uuid SourceEventId UK
    timestamptz ProcessedAt
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  OutboxMessages {
    uuid Id PK
    bigint Position
    string Type
    jsonb Payload
    timestamptz OccurredAt
    timestamptz SentAt
    int Attempts
    string LastError
    string TraceParent
    timestamptz CreatedAt
    timestamptz UpdatedAt
  }
  IdempotencyKeys {
    uuid Id PK
    string Scope UK
    string Key UK
    string RequestHash
    int Status
    bytea Body
    string ContentType
    string Location
    timestamptz ClaimedAt
    timestamptz ExpiresAt
  }
  LiveChanges {
    uuid Id PK
    string Kind
    uuid RecordId
    string PaymentStatus
    boolean Available
    string Subject
    timestamptz CreatedAt
  }
```

`MotorcycleEvents` holds the id of a motorcycle with no foreign key. `xmin` is a column of PostgreSQL itself, used as the version of a rental and of a driver. `CNHImageUrl` has the name of the photo in the storage; the address the API answers is made from the id of the driver. The two indexes of `Rentals` are unique among the active rentals only; `IdempotencyKeys` has one unique index over `Scope` and `Key` together. The unique index of `Payments` allows one payment for each rental, although the drawing shows many.

| Table | What it keeps | Columns | Unique indexes | Requirement |
|---|---|---|---|---|
| `Motorcycles` | The fleet | `Id`, `Identifier`, `Year`, `Model`, `Plate`, `CreatedAt`, `UpdatedAt` | `IX_Motorcycles_Plate` | DR-01 |
| `Drivers` | The drivers and the reference to the licence photo | `Id`, `Identifier`, `Name`, `CNPJ`, `BirthDate`, `CNHNumber`, `CNHType`, `CNHImageUrl`, `Subject`, `xmin`, `CreatedAt`, `UpdatedAt` | `IX_Drivers_Identifier`, `IX_Drivers_CNPJ`, `IX_Drivers_CNH`, `IX_Drivers_Subject` | DR-02 |
| `Rentals` | Each rental and its amounts | `Id`, `MotorcycleId`, `DriverId`, `Plan`, `DailyRate`, `StartDate`, `ExpectedEndDate`, `EndDate`, `ReturnDate`, `TotalAmount`, `PenaltyAmount`, `AdditionalAmount`, `FinalAmount`, `Status`, `xmin`, `CreatedAt`, `UpdatedAt` | `UX_Rentals_ActiveMotorcycle`, `UX_Rentals_ActiveDriver` | DR-03 |
| `Payments` | The charge of each returned rental, written in the commit of the return, and the event that confirmed it | `Id`, `RentalId`, `AmountInCents`, `Status`, `Attempts`, `LastError`, `NextAttemptAt`, `AcceptedAt`, `EventId`, `ConfirmedAt`, `CreatedAt`, `UpdatedAt` | `UX_Payments_RentalId` | DR-05 |
| `MotorcycleEvents` | The notifications | `Id`, `MotorcycleId`, `EventType`, `EventData`, `Year`, `SourceEventId`, `ProcessedAt`, `CreatedAt`, `UpdatedAt` | `UX_MotorcycleEvents_SourceEventId` | DR-04 |
| `OutboxMessages` | Events waiting to be sent, and the sent ones for a time | `Id`, `Position`, `Type`, `Payload`, `OccurredAt`, `SentAt`, `Attempts`, `LastError`, `TraceParent`, `CreatedAt`, `UpdatedAt` | – | FR-06 |
| `IdempotencyKeys` | The first answer to a request, to repeat it | `Id`, `Scope`, `Key`, `RequestHash`, `Status`, `Body`, `ContentType`, `Location`, `ClaimedAt`, `ExpiresAt` | `UX_IdempotencyKeys_Scope_Key` | FR-22 |
| `LiveChanges` | What the open screens are told, for about an hour | `Id`, `Kind`, `RecordId`, `PaymentStatus`, `Available`, `Subject`, `CreatedAt` | – | FR-29 |

The rows of `LiveChanges` are written by triggers of `Rentals`, `Payments` and `MotorcycleEvents`, in the statement that stores the fact (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/20270102015210_LiveChanges.cs`, D304), and never by the C#. They have no foreign key. `Subject` is the person to tell, of a payment only. With nobody connected nobody removes the old ones; the next round does.

A rental returned before #320 has no payment. `EventId` and `ConfirmedAt` are empty until the confirmation arrives (#68), and the worker never writes them.

## 5. Endpoints

The API believes a token signed by the identity provider and reads the role in it (#28, D198, D202 and D203). "Today" is who may call: "administrator" and "driver" are roles, and "the driver" is the one of the record, found by the person in the token (`Subject` of `Drivers`, #29, D207 and D214); the record of another driver answers 404, as an id that does not exist. "Intended" is the actor of the [business use cases](business-use-cases.md). Without a good token the answer is 401, and with another role 403. An endpoint with no mark asks for a signed-in caller, and `AuthorizationMatrixTests` fails while it has no row in its table.

| Method | Path | What it does | Today | Intended | Requirement |
|---|---|---|---|---|---|
| GET | `/api/admin/motorcycles` | Lists the motorcycles, filtered by plate, in pages | administrator | administrator | FR-03 |
| GET | `/api/admin/motorcycles/{id}` | Shows one motorcycle | administrator | administrator | FR-03 |
| POST | `/api/admin/motorcycles` | Registers a motorcycle | administrator | administrator | FR-01, FR-02, FR-06 |
| PUT | `/api/admin/motorcycles/{id}/plate` | Changes the plate | administrator | administrator | FR-04 |
| DELETE | `/api/admin/motorcycles/{id}` | Removes a motorcycle never rented | administrator | administrator | FR-05 |
| GET | `/api/admin/notifications` | Lists the notifications, newest first | administrator | administrator | FR-09 |
| GET | `/api/motorcycles/available` | Lists the motorcycles with no active rental | driver or administrator | driver or administrator | FR-15 |
| GET | `/api/drivers/{id}` | Shows a driver by key | the driver themself, and the administrator | the driver themself, and the administrator | FR-12 |
| GET | `/api/drivers/by-identifier/{identifier}` | Shows a driver by identifier | the driver themself, and the administrator | the driver themself, and the administrator | FR-12 |
| GET | `/api/drivers/me` | Shows the driver who signed in | the driver themself | the driver themself | FR-12 |
| POST | `/api/drivers` | Signs up a driver | a person with the role driver, once and for themself | a signed-in person, once and for themself (D181) | FR-10, FR-11 |
| POST | `/api/drivers/{id}/cnh-image` | Receives the licence photo | the driver | the driver | FR-13, FR-14 |
| GET | `/api/drivers/{id}/cnh-image` | Answers the licence photo, the image itself | the driver themself, and the administrator | the driver themself, and the administrator | FR-12 |
| GET | `/api/rentals/plans` | Lists the plans, their prices and the dates of a rental made today (D287) | anyone | anyone | FR-16 |
| GET | `/api/rentals/{id}` | Shows a rental, with the model and the plate of its motorcycle | the driver themself, and the administrator | the driver themself, and the administrator | FR-27 |
| GET | `/api/rentals/driver/{driverId}` | Lists the rentals of a driver, in pages | the driver themself, and the administrator | the driver themself, and the administrator | FR-27 |
| POST | `/api/rentals` | Starts a rental; takes `Idempotency-Key` | the driver | the driver | FR-17 to FR-22 |
| POST | `/api/rentals/{id}/simulate-return` | Shows what a return would cost | the driver | the driver | FR-23, FR-25 |
| POST | `/api/rentals/{id}/return` | Returns the motorcycle; takes `Idempotency-Key` | the driver | the driver | FR-24, FR-25, FR-22, FR-26 |
| POST | `/api/webhooks/payments` | Receives the signed event that says a rental was paid. Exists only with `Payments:Webhook:Secret` set | who has the secret of the events; a token gives nothing here | the payment provider | FR-28 |
| GET | `/api/live/driver` | Opens the live channel of the drivers, as a WebSocket: their payments and the motorcycles rented and returned. The token goes in the address, and the page has to be of `Cors:AllowedOrigins`. Exists only with `LiveUpdates:Enabled` on; the screens are planned (#70) | driver | driver | FR-29 |
| GET | `/api/live/administrator` | The same for the administrators: the new notifications; the screens are planned (#70) | administrator | administrator | FR-29 |
| GET | `/health` | Says that the process answers | anyone | anyone | – |
| GET | `/health/ready` | Asks the database and the configured broker | anyone | anyone | – |
| GET | `/health/outbox` | Tells how late the outbox is, in numbers only | administrator | administrator | – |
| GET | `/health/charges` | Tells how many charges wait, were refused, or were accepted and not confirmed, in numbers only | administrator | administrator | – |

With `Swagger:Enabled` on, the API also serves its document and the page of it, to anyone.

## 6. Decisions

- [0001](adr/0001-plan-scope.md): evolve the challenge API into a published full-stack product, along one happy path.
- [0002](adr/0002-azure-services-and-cost.md): the Azure services and their regions.
- [0003](adr/0003-identity-provider.md): Keycloak locally, and the role in the claim `roles`.
- [0005](adr/0005-architecture-principles.md): four modules with dependencies pointing inward, enforced by tests.
- [0006](adr/0006-concurrency.md): rules under concurrent requests are kept by the database.
- [0007](adr/0007-error-shape-and-status-codes.md): every refusal is problem details, with a status for each kind.
- [0008](adr/0008-transactional-outbox.md): an event is stored with its fact, and the worker sends it.
- [0009](adr/0009-idempotency-key.md): a repeated request with the same key gets the first answer.
- [0010](adr/0010-response-time-measurement.md): the response time is measured by k6.
- [0011](adr/0011-motorcycle-row-lock.md): a rule about a motorcycle and its rentals is kept by a lock of its row.
- [0012](adr/0012-payment-events-and-live-updates.md): a payment is confirmed by a signed event of a simulator, and the screens are told over SignalR; of it, the simulator (#67), the request of the charge (#320), the confirmation (#68) and the live channel of the API (#69) are built.

## 7. Qualities

Each non-functional requirement ([specification](requirements-specification.md), section 3): `addressed` (a part, a file or a record does it), `planned` (an open issue brings it, or what is missing of it) or `open`.

| Requirement | What addresses it | State |
|---|---|---|
| NFR-01 | The whole happy path through a public link: nothing is public today, the environment is off | planned (#308) |
| NFR-02 | Budget alert, scale to zero and teardown are chosen in [ADR 0002](adr/0002-azure-services-and-cost.md); the cloud part of the cache waits | planned (#40) |
| NFR-03 | `.github/workflows/gate.yml` refuses a secret; `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/VersionedSettingsTests.cs` guards the settings; federated identity by `infra/github-identity.sh` | addressed |
| NFR-04 | .NET 10, a long-term version, pinned by [global.json](../global.json) | addressed |
| NFR-05 | Unit and integration tests, and since #38 the end-to-end test of steps 1 to 5 of the happy path (`web/e2e/happy-path.spec.ts`), on every pull request (`.github/workflows/ci.yml`) | addressed |
| NFR-06 | Scans of `.github/workflows/gate.yml` and `.github/workflows/codeql.yml`; tools and base images are not audited | planned (#302) |
| NFR-07 | One image from `MotorcycleRental/Dockerfile`, settings from the environment, schema by migrations; the cloud half is off | planned (#308) |
| NFR-08 | The worker is its own process and events leave by the outbox ([ADR 0008](adr/0008-transactional-outbox.md)); the managed broker is missing | planned (#23) |
| NFR-09 | The storage sits behind `IStorageService`, chosen by `Storage:Provider`: an emulator of Blob Storage on the local stack, or a folder; the managed storage is missing | planned (#308) |
| NFR-10 | [ADR 0005](adr/0005-architecture-principles.md), enforced by `MotorcycleRental/tests/MotorcycleRental.UnitTests/Architecture/ArchitectureTests.cs` | addressed |
| NFR-11 | A cache for the most read queries: deferred by the owner until the target of NFR-16 is missed even after #312 (D184) | open: deferred |
| NFR-12 | No part and no record keeps it: public text is kept true by review | open: kept by review |
| NFR-13 | [The decision records](adr/README.md) | addressed |
| NFR-14 | The environment from code | planned (#45 to #48) |
| NFR-15 | A visitor walks the demo alone, with a way to reset the data | planned (#49) |
| NFR-16 | [ADR 0010](adr/0010-response-time-measurement.md) measures it and [ADR 0011](adr/0011-motorcycle-row-lock.md) holds the cost of the lock; [the result of #192](milestone-1/192-rental-creation-time/result.md) says when it was met and when not. The list of the available motorcycles grows with the table and misses the target as it grows | planned (#312) |

## 8. Why each part is here

From the simple to the complex. A part costs something, so it needs a limitation that justifies it. The last column says how strong the proof is: **measured** (a number from a run), **reproduced** (a test or a run failed because of it), **reasoned** (written, not measured) or **none**.

| Part | The limitation | Proof | Kind |
|---|---|---|---|
| PostgreSQL and RabbitMQ | None recorded: they came with the original API | none | none |
| Unique indexes and the version of the row | Requests that arrived together rented one motorcycle many times | [the failing tests](issues/064-concurrency/evidence/01-defect-reproduced.txt) | reproduced |
| Lock of the row of the motorcycle | The plate changed while the motorcycle was being rented. Today the lock serves the change of plate and the removal | [the failing test](milestone-1/188-plate-change-race/evidence/02-red.txt) | reproduced |
| Outbox | With the broker out, the API answered 500 and the motorcycle stayed saved | [the run before the outbox](milestone-1/056-outbox/evidence/before-no-broker.txt), [what it meant](milestone-1/022-worker/result.md) | reproduced |
| Worker as its own process | The API sleeps when nobody calls it, so it cannot be trusted with the consumer | [NFR-08](requirements-specification.md), [ADR 0008](adr/0008-transactional-outbox.md) | reasoned |
| Idempotency key | An answer that was lost could not be asked for again: the repeated request was refused | [the failing tests](milestone-1/073-idempotency-key/evidence/01-red.txt) | reproduced |
| Lists in pages | A list brought everything. The gain in time was not measured | [the failing tests](milestone-1/207-list-pages/evidence/01-red-more-than-a-page.txt) | reproduced |
| Limit of requests and of size | One client could send without bound. No load that hurts was measured | [how it was before](milestone-1/161-limits/plan.md) | reasoned |
| Keycloak | Without a sign-in anyone is the administrator, and passwords of our own are a burden | [ADR 0003](adr/0003-identity-provider.md), "From the simple to the complex" | reasoned |
| Storage of the photos | The photos were lost when the container was made again | [RK-03](risk-analysis.md); [the photo after it](milestone-1/024-licence-photo-storage/evidence/08-stack.txt) | reasoned |
| Index and simpler total, planned (#312) | The list of the available motorcycles leaves the target as the motorcycles grow | [the measurement](milestone-2/039-redis-cache/measurement.md) | measured |
| Redis, deferred (#39) | The measurement did not show the need for it | [the same measurement](milestone-2/039-redis-cache/measurement.md), D184 | measured, against it |
| Traces and metrics (#41), through the messages too (#42) | To see where the time of a rental went, a program had to be written | [the program](milestone-1/192-rental-creation-time/measure.mjs), [the result](milestone-1/192-rental-creation-time/result.md) | reasoned |
| Live channel (#69) | A screen would show a motorcycle already taken. How often is not known | none | none |
| Front end (#31) and payment simulator | No technical limitation: the requirements ask for them (FR-32, FR-33, FR-28) | none | none |

## 9. Limits and known threats

- Nothing shows that the document of a sign-up belongs to who sends it (RK-01, TM-02 of the [threat model](threat-model.md)).
- A driver with no person, stored before the sign-in or whose account was erased, cannot act, and nobody can return their rental through the API (RK-60).
- With the identity provider down, nobody signs in; an API that already read its keys goes on serving, and one that has just started answers 500 to a request with a token (RK-57).
- The photo and its reference are in two places, and one can be lost without the other: the reading answers 404, and the driver sends the photo again (RK-63).
- Without a worker, events wait in the outbox and no notification appears; charges wait too.
- A charge that is never accepted, or that is refused for good, tells nobody: it is seen at `/health/charges` and in the log (RK-73), as is one that was accepted and never confirmed (RK-75, since #43).
- When the API and the payment provider have different secrets of the events, or clocks more than five minutes apart, every confirmation is refused and the rental goes on waiting; only the log says it (RK-75).
- A notice of the live channel can be lost: with the channel off, the connection down, or in the instant before the server registers it. It is a hint, and the state is read from the API (planned (#70)).
- Telemetry is lost, and nothing else, when the dashboard is down, silent or restarted: nobody waits for it, and what was not received is not sent again.
- Load was measured for the two lists of motorcycles ([measurement](milestone-2/039-redis-cache/measurement.md)) and, small, for the events ([baseline](outbox-baseline.md)). How many requests a second the platform takes as a whole is not known.
- Nothing runs in the cloud today, so nothing here says how the published environment behaves now.

The other threats, each with its state, are in sections 5 and 6 of the [threat model](threat-model.md).

## 10. Traceability

| Section | Derived from | Counted |
|---|---|---|
| 2. Parts | `MotorcycleRental/src`, `web`, `MotorcycleRental/docker-compose.yml`, the issues of the planned parts | – |
| 3. Where it runs | `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/Dockerfile` | services: 13 |
| 4. Data model | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/AppDbContextModelSnapshot.cs`, data requirements | tables: 8, unique indexes: 10, foreign keys: 3 |
| 5. Endpoints | `MotorcycleRental/src/MotorcycleRental.Api/Controllers`, `MotorcycleRental/src/MotorcycleRental.Api/Program.cs`, functional requirements, business use cases | endpoints: 26, endpoints of controllers: 19 |
| 6. Decisions | `docs/adr` | decision records: 11 |
| 7. Qualities | non-functional requirements | qualities: 16, addressed: 5, planned: 9, open: 2 |
| 8. Why each part is here | the evidence and the records each row links | – |
| 9. Limits | threat model, risk analysis | – |

Compared with the code by `node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`.
