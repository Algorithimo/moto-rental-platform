# Collaborations

Version 1.17, 2027-01-02 (1.17 has the live channel of the API and who writes the rows it reads, #69; 1.16 says in COL-07 that the screens ask again, #70; 1.15 says in section 5 what the screen of the return does with each answer, #37; 1.14 says in section 5 what the screens of the rental do with each answer, #36; 1.13 says in COL-02 that a failed publication leaves no span and that the charge is a trace found by the id of the rental, #350; 1.12 says how SUC-19 is done, #43, and that only the API and the worker send traces; 1.11 says what carries the trace in COL-02, and that SUC-19 waits for #43 only, #42; 1.10 says in section 5 what the screens of the driver do with each answer, #35; 1.9 has the dashboard of traces and metrics, #41; 1.8 has the confirmation of a payment as #68 built it: COL-06, the reading of its state in COL-07 and the state `Paid`; 1.7 says in section 5 what the screens of the fleet do with each answer, and in COL-01 who is put out when the renewal gets no answer, #33; 1.6 has the charge as #320 built it: COL-05, its two ports and the states of a payment; 1.5 says that the front end signs people in and calls the API with their token, #32: COL-01 and section 5; 1.4 takes out of section 6 who confirms a return, answered by D245 (#303); 1.3 says in COL-04 that the licence photo is asked before renting, #57; 1.2 says that the application of the front end exists, #31, and puts the two cases of a photo that is not there in their steps in COL-03; 1.1 has the licence photo as #24 built it: COL-03 and the port of the storage). Checked against the code at commit `0dfed68`, with the changes of #24, #31, #32, #57, #320 and #68. **Version 1.0 was approved by the owner on 2026-12-30** ([milestones](milestones.md)). Steps 27 and 28 of the method ([scope](scope.md)). Derived from the [architecture overview](architecture.md), the [system use cases](system-use-cases.md), the decision records [0003](adr/0003-identity-provider.md), [0006](adr/0006-concurrency.md), [0007](adr/0007-error-shape-and-status-codes.md), [0008](adr/0008-transactional-outbox.md), [0009](adr/0009-idempotency-key.md), [0011](adr/0011-motorcycle-row-lock.md) and [0012](adr/0012-payment-events-and-live-updates.md), and the code.

## 1. How to read this page

This page says in what order the parts call each other, as **Milestone 2 leaves them**. Under each drawing, a table marks each range of its steps:

- `exists`: the code at the commit above does it, in the file named.
- `planned (#n)`: not built; the issue builds it.
- "decided in #n": a choice nobody made yet. This page takes no side. The open ones are in section 6.

A collaboration is here when a part other than the API and PostgreSQL takes part in it, now or in Milestone 2 (D227). The other system use cases are listed with their reason at the end of section 3.

This page is the home of the ports, of the order of the calls and of the states of a rental. The other facts live elsewhere: parts, tables and endpoints in [architecture.md](architecture.md), layers in [architecture-review.md](architecture-review.md), flows and sentences of the refusals in [system-use-cases.md](system-use-cases.md), reasons in the [records](adr/README.md). Where a failure is told in one of them, this page points to it: "F5" is a failure of [ADR 0012](adr/0012-payment-events-and-live-updates.md), and "SUC-12 E10" a flow of a system use case.

Every time, limit and interval on this page is written in the code, is a setting or is a choice of a record. None was measured.

In the table "If it stops here", "At step" is the step of the drawing that does not complete: its message does not arrive, or is refused or lost, or the part that sends or receives it fails while doing it.

## 2. Modules and ports

The four modules are `Domain`, `Application`, `Infrastructure` and `Api`; who depends on whom is drawn in [architecture-review.md](architecture-review.md), section 1, and the worker is a second process over the first three. A port is a public interface of `Domain` or `Application`: either something outside calls it, or the application calls outside through it.

| Port | Module | Side | Implemented by | Process | Collaborations |
|---|---|---|---|---|---|
| `IDriverService` | Application | called from outside | `DriverService` | API | COL-03 |
| `IMotorcycleService` | Application | called from outside | `MotorcycleService` | API | COL-02 |
| `INotificationService` | Application | called from outside | `NotificationService` | API | none |
| `IRentalService` | Application | called from outside | `RentalService` | API | COL-04, COL-05 |
| `IMotorcycleCreatedHandler` | Application | called from outside | `MotorcycleCreatedHandler` | Worker | COL-02 |
| `IIdempotencyStore` | Application | calls outside | `IdempotencyStore` | API | COL-04, COL-05 |
| `IMessagePublisher` | Application | calls outside | `RabbitMQPublisher` | Worker | COL-02 |
| `IRetryService` | Application | calls outside | `RetryService` | API | COL-02 |
| `IStorageService` | Application | calls outside | `BlobStorageService` or `TempStorageService`, by the setting `Storage:Provider` | API | COL-03 |
| `IUnitOfWork` | Domain | calls outside | `UnitOfWork` | API, Worker | COL-02 to COL-05 |
| `IBaseRepository` | Domain | calls outside | `BaseRepository` | API, Worker | COL-02 to COL-05 |
| `IDriverRepository` | Domain | calls outside | `DriverRepository` | API | COL-03 |
| `IMotorcycleRepository` | Domain | calls outside | `MotorcycleRepository` | API | COL-02 |
| `IRentalRepository` | Domain | calls outside | `RentalRepository` | API | COL-04, COL-05 |
| `IMotorcycleEventRepository` | Domain | calls outside | `MotorcycleEventRepository` | API, Worker | COL-02 |
| `IOutboxRepository` | Domain | calls outside | `OutboxRepository` | API, Worker | COL-02 |
| `IPaymentRepository` | Domain | calls outside | `PaymentRepository` | API, Worker | COL-05 |
| `ILiveChangeRepository` | Domain | calls outside | `LiveChangeRepository` | API | COL-07 |
| `ILiveChannel` | Application | calls outside | `LiveChannel` | API | COL-07 |
| `IPaymentProvider` | Application | calls outside | `HttpPaymentProvider`, by the setting `Payments:Provider` | Worker | COL-05 |

## 3. The collaborations

In a drawing, a name is a part of section 2 of [architecture.md](architecture.md) or an actor of the [system use cases](system-use-cases.md). The number of an arrow is the step that the tables use.

### COL-01 Sign in and call the API

**System use cases:** SUC-01.

**Starts when:** a person asks to sign in. **Ends when:** the API answered a request that carried the token.

The same holds for the administrator. The exchange between the front end and Keycloak is drawn in full in [ADR 0003](adr/0003-identity-provider.md).

```mermaid
sequenceDiagram
  autonumber
  actor P as Driver
  participant F as Angular front end
  participant K as Keycloak
  participant A as API
  P->>F: asks to sign in
  F->>K: asks for a sign-in
  P->>K: proves who they are
  K-->>F: gives a token that says the role
  F->>A: sends a request with the token
  A->>K: asks for the public keys, only when it has none
  K-->>A: the public keys
  A->>A: checks signature, issuer, audience, expiry and who the person is
  A->>A: checks that the role may call the endpoint
  A-->>F: the answer, or 401 or 403
```

| Steps | State | Where |
|---|---|---|
| 1 to 5 | exists | `web/src/app/auth/oidc-provider.ts`, `web/src/app/auth/session.ts` (#32). A script has `MotorcycleRental/get-token.sh`, for the two test people |
| 6 to 9 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Security/TokenAuthentication.cs`, `MotorcycleRental/src/MotorcycleRental.Api/Security/Policies.cs` |
| 10 | exists | `web/src/app/auth/auth.interceptor.ts` (#32) |

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 2 | Keycloak is down: no sign-in and no renewal. The page says it after 5 s with no answer (10 s in a renewal), and offers to try again | nothing | the person, later | SUC-01 E5 |
| 3 | what was typed is refused by Keycloak: no token | nothing | the person | SUC-01 E1 |
| 6 | the keys cannot be read: 500, after 10 s at most. Requests that arrive together wait for one reading, inside the same limit. A token still valid is served when the API already has the keys | nothing | the next request asks again | SUC-01 E5, SUC-01 A4 |
| 7 | the answer with the keys is lost: the same 500. Keys that were read are kept; after Keycloak changes them, 401 until the new ones are read | nothing | the next request | SUC-01 E6 |
| 8 | no valid token: 401. A token that ended: 401, and the application renews it once, for all the requests that wait, and repeats each. A renewal that Keycloak refuses ends the session in the page, and so does, since #33, one that gets no answer | nothing | the application | SUC-01 E2, SUC-01 A3 |
| 9 | the role may not do it: 403. A role taken away counts when the token ends | nothing | the person | SUC-01 E3, SUC-01 E4 |

### COL-02 Register a motorcycle and store its notification

**System use cases:** SUC-03, SUC-07.

**Starts when:** the administrator sends a new motorcycle. **Ends when:** the worker stored the notification, with the row that tells the screens (COL-07 starts from it), or found that there is none to store.

```mermaid
sequenceDiagram
  autonumber
  actor Admin as Administrator
  participant A as API
  participant D as PostgreSQL
  participant W as Worker
  participant R as RabbitMQ
  Admin->>A: POST /api/admin/motorcycles
  A->>D: asks whether a motorcycle has the plate
  A->>D: stores the motorcycle and the event in one commit
  A-->>Admin: 201 with the motorcycle
  Note over W: later, by itself
  W->>D: takes the sending lock and reads the waiting events in order
  W->>R: publishes one event
  R-->>W: confirms that the event is in a queue
  W->>D: at the end of the round, marks what was sent and commits
  R->>W: delivers the event
  Note over W,R: the delivery may come before the mark of step 8
  W->>D: for the cutoff year, looks for the id of the event
  W->>D: for the cutoff year and a new id, stores the notification
  W->>D: in the same commit, the row that tells the screens
  W->>R: acknowledges the delivery
```

| Steps | State | Where |
|---|---|---|
| 1 to 4 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs` |
| 5 to 8 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Outbox/OutboxDispatcher.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/OutboxRepository.cs` |
| 9 to 11 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs` |
| 12 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/20270102015210_LiveChanges.cs`, a trigger in the statement of the fact (D304) |
| 13 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs` |

The trace of the request goes with the event and decides nothing: step 3 stores it in the row, step 6 writes it in the message, and the worker opens a span for each publication and for each delivery (`MotorcycleRental/src/MotorcycleRental.Application/Outbox/EventTrace.cs`, #42). The span of a publication that failed is not exported (`MotorcycleRental/src/MotorcycleRental.Application/Outbox/OutboxDispatcher.cs`, #350). A trace that is missing or cannot be read stops no event. The charge is not a message: the worker begins a trace for each request it makes of it (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/ChargeRequesterService.cs`, #350).

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | a field is refused: 400 | nothing | the administrator corrects it | SUC-03 E1 |
| 2 | the plate is taken: 409, also when two registrations pass this step together, by the unique index | nothing of the refused one | the administrator | SUC-03 E2 |
| 3 | the commit fails: 500, after up to three attempts when the failure can pass | neither motorcycle nor event | the administrator repeats | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Services/RetryService.cs` |
| 3 | the commit enters and the answer of the database is lost, in a failure that can pass: the next attempt inserts again, meets a unique index and answers 409. Read in the code, not run | motorcycle and event, once | the worker; the administrator finds the motorcycle in the list | `MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Services/RetryService.cs` |
| 4 | the 201 is lost: the repeat is 409 | motorcycle and event | the worker | SUC-03 E2 |
| 5 | already answered. A second worker does not get the lock and sends nothing in that round | the event waits | the worker that holds the lock | [ADR 0008](adr/0008-transactional-outbox.md) |
| 6 | already answered. RabbitMQ has 10 s for each confirmation, and the round keeps its transaction meanwhile | the event, with the attempt and the error; the next ones wait behind it | the worker, with a growing wait | [ADR 0008](adr/0008-transactional-outbox.md) |
| 7 | already answered. Published and not marked | the event still waits | the worker sends it again: one notification | [ADR 0008](adr/0008-transactional-outbox.md) |
| 9 | already answered. The delivery is not acknowledged and the next ones wait: one at a time. A delivery repeated while the first is handled waits for it | the event is in the queue | a failure that can pass: it stays there, with a wait from 1 s to 60 s and no limit of times. Any other: three attempts, then the queue of failures, with no notification | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs` |
| 11 | already answered. A repeated delivery finds the id, and a unique index is the guard when two arrive together | one notification | – | [ADR 0008](adr/0008-transactional-outbox.md) |
| 13 | already answered. Stored and not acknowledged | one notification | RabbitMQ delivers again, and the id is found | [ADR 0008](adr/0008-transactional-outbox.md) |

### COL-03 Send the licence photo and read it back

**System use cases:** SUC-09, SUC-10.

**Starts when:** the driver sends the file. **Ends when:** the driver record holds the name of the photo and the ones before are removed; and, each time somebody asks for it, when the image was answered.

The administrator reads the photo of any driver in the same way. With `Storage:Provider` absent, a folder beside the API takes the place of the storage of the photos, in the same order. No screen shows the photo.

```mermaid
sequenceDiagram
  autonumber
  actor P as Driver
  participant A as API
  participant D as PostgreSQL
  participant S as Storage of the photos
  P->>A: POST /api/drivers/{id}/cnh-image
  A->>D: reads the driver, after it checked that there is a file of an accepted size
  A->>A: checks the extension of the name and the first bytes of the content
  A->>S: lists the photos that the driver has there
  A->>S: stores the file under a name of its own
  A->>D: stores the name, guarded by the version of the row
  A->>S: removes the photos of the list
  A-->>P: 200 with the driver and the address of the photo
  Note over P: later, each time it is asked
  P->>A: GET /api/drivers/{id}/cnh-image
  A->>D: reads the driver
  A->>S: reads the photo of that name
  A-->>P: 200 with the image itself
```

| Steps | State | Where |
|---|---|---|
| 1 to 8 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` |
| 9 to 12 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` |

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | no file or no form: 400. Too large: 413 | nothing | the driver | SUC-10 E1, SUC-10 E2, SUC-10 E3 |
| 2 | no such driver, or another one: 404 | nothing | the driver | SUC-10 E4 |
| 3 | another format, by the name or by the content: 400 | nothing | the driver | SUC-10 E5 |
| 4 | the storage does not answer: 500, after two tries of at most 5 s each | the photo of before | the driver sends again | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` |
| 5 | the storage does not answer: 500, after two tries of at most 5 s each | the photo of before. The new file may be there with no owner, when only the answer was lost | the driver sends again, and the next photo accepted removes that file | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs`, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs` |
| 6 | another request changed the driver at the same moment: 409 | the photo of the other request; the new file is removed | the driver reads again and repeats | SUC-10 E6 |
| 6 | the commit fails, or its answer is lost: 500. It is not tried again, and no file is removed | the photo of before, or the new one when only the answer was lost; the other file stays with no owner | the driver sends again, and the next photo accepted removes that file | `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs` |
| 7 | the removal fails: 200 all the same, with a warning in the log | the new photo; the ones of before stay with no owner | the next photo accepted removes them | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` |
| 8 | the 200 is lost: a repeat takes the place of the one before | one photo | the driver | SUC-10 A1 |
| 10 | no such driver, or another one for who is not an administrator: 404 | nothing changes | – | SUC-09 E1 |
| 10 | no photo was sent: the record has no name, and the storage is not asked: 404 | nothing changes | the driver sends a photo | SUC-09 A3 |
| 11 | the photo is not in the storage when the driver and the photo are read a second time: 404 | nothing changes | the driver sends a photo | SUC-09 A3 |
| 11 | the storage does not answer, or stops in the middle: 500, within 12 s | nothing changes | who asked repeats | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs` |

### COL-04 Rent a motorcycle

**System use cases:** SUC-12.

**Starts when:** the driver confirms a motorcycle and a plan. **Ends when:** the rental is answered; the row that tells the screens is stored with it (COL-07 starts from it).

```mermaid
sequenceDiagram
  autonumber
  actor P as Driver
  participant A as API
  participant D as PostgreSQL
  P->>A: POST /api/rentals with an Idempotency-Key
  A->>D: claims the key
  A->>D: reads the driver and the motorcycle, each with its active rental, and sets the limit of the waits
  A->>D: stores the rental, guarded by the unique indexes
  A->>D: in the same commit, the row that tells the screens
  A->>D: keeps the answer under the key
  A-->>P: 201 with the rental
```

| Steps | State | Where |
|---|---|---|
| 1 to 2 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs` |
| 3 to 4 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Services/RentalService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/RentalRepository.cs` |
| 5 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/20270102015210_LiveChanges.cs`, a trigger in the statement of the fact (D304): no trip to the database more (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RentalCreationTripsTests.cs`) |
| 6 to 7 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs` |

No event is stored.

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | the key is not valid: 400 | nothing | the client | SUC-12 E1 |
| 2 | the key is taken: a first request still running, 409; another body, 422; a kept answer, that answer again, refusals too | nothing new | the client | SUC-12 E10, SUC-12 E11, SUC-12 A1, SUC-12 A2 |
| 3 | a field or a rule refuses: 400, 404 or 409 | the refusal, under the key | the driver, with a new key | SUC-12 E2, SUC-12 E4, SUC-12 E6, SUC-12 E13 |
| 3 | the photo is missing: 409 | the refusal, under the key | the driver, with a new key | SUC-12 E9 |
| 4 | another request held the motorcycle too long: 409 | no rental; the refusal, under the key | the driver, with a new key | SUC-12 E8 |
| 4 | the driver or the motorcycle got a rental at the same moment: 409 | one rental; the refusal, under the key | the driver, with a new key | SUC-12 E5, SUC-12 E7 |
| 4 | the commit fails: 500, and the key is free again | no rental, or one at most after the repeat | the client repeats | SUC-12 A3 |
| 6 | the process stops before the answer is kept: a repeat is 409 while the claim lasts, then 409 for the active rental | one rental | the client reads its rentals | SUC-12 E12 |
| 7 | the answer is lost: with the key, the same answer again; with no key, 409 | one rental | the client | SUC-12 A1, SUC-12 A4 |

### COL-05 Return a motorcycle and ask for its charge

**System use cases:** SUC-15, SUC-16.

**Starts when:** the driver confirms the day of the return. **Ends when:** the provider answered the charge, or refused it for good. The confirmation of the payment is COL-06.

```mermaid
sequenceDiagram
  autonumber
  actor P as Driver
  participant A as API
  participant D as PostgreSQL
  participant W as Worker
  participant S as Payment simulator
  P->>A: POST /api/rentals/{id}/return with an Idempotency-Key
  A->>D: claims the key
  A->>D: reads the rental with its motorcycle and driver
  A->>D: stores the return, under the version of the row
  A->>D: in the same commit, the payment that waits
  A->>D: in the same commit, the row that tells the screens
  A->>D: keeps the answer under the key
  A-->>P: 200 with the completed rental
  Note over W: later, by itself
  W->>D: claims the charge and commits
  W->>S: PUT /charges/{rentalId}, with no transaction open
  S-->>W: 201, 200 or 422
  W->>D: records the answer, and for a 422 the refusal and its row
```

| Steps | State | Where |
|---|---|---|
| 1 to 2 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs` |
| 3 to 4 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Services/RentalService.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/RentalRepository.cs` |
| 5 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Services/RentalService.cs`, `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Payment.cs` |
| 6 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/20270102015210_LiveChanges.cs`, a trigger in the statement of the fact (D304) |
| 7 to 8 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs` |
| 9 to 11 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/PaymentRepository.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/HttpPaymentProvider.cs`, `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/Simulator.cs` |
| 12 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Payments/ChargeRequester.cs` records the answer; the row of a refusal is written by the trigger of `Payments` (D304) |

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | the key is not valid: 400 | nothing | the client | SUC-15 E1 |
| 2 | the key is taken: 409 while the first runs, 422 for another body, or the kept answer, refusals too | nothing new | the client | SUC-15 E8, SUC-15 E9, SUC-15 A2, SUC-15 A3 |
| 3 | the day or the rental is refused: 400, 404 or 409 | the refusal, under the key | the driver, with a new key | SUC-15 E2, SUC-15 E3, SUC-15 E5, SUC-15 E6, SUC-15 E7 |
| 4 | two returns at the same moment: one gets 409 | one return; the refusal, under the key of the refused one | – | SUC-15 E4 |
| 4 | the commit fails half way: 500 | neither the return nor the charge | the driver repeats | F1, SUC-15 A4 |
| 7 | the process stops before the answer is kept | one return and its charge | the client reads its rentals; the worker asks | SUC-15 E10 |
| 8 | the return is repeated, with its key or without | one return, one charge | the client | F2, SUC-15 A5 |
| 9 | answered. The worker stops before it asks | the charge waits | the worker, when it is back | F3 |
| 10 | answered. The worker dies before the call, or two workers run; one charge that keeps failing does not hold the others | each charge its own | the next attempt | F7, F8 |
| 10 | answered. The provider is down or refuses the secret; or it never answers, and the worker gives up at 10 s | attempts, last error, next attempt; no transaction was open | the worker, with no end | F4, F5 |
| 11 | answered. The provider accepted and its answer was lost | one charge at the provider | the worker asks again and gets 200 | F6 |
| 11 | answered. The provider refuses for good | `Refused`; the rental stays completed | nothing is asked again | F9 |
| 12 | answered. The provider answered and the worker cannot record the answer | the charge waits; one charge at the provider | the worker asks again: 200 for a charge that was accepted; the simulator answers a refused one 422 again, while it has not restarted | F6, `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/Charges.cs` |

### COL-06 Receive the confirmation of a payment

**System use cases:** SUC-16, SUC-17.

**Starts when:** the simulator confirms a charge it accepted. **Ends when:** the platform acknowledged the event, with the row that tells the screens stored (COL-07 starts from it).

```mermaid
sequenceDiagram
  autonumber
  participant S as Payment simulator
  participant A as API
  participant D as PostgreSQL
  S->>A: sends the signed event payment.confirmed
  A->>A: checks signature and time before it reads the body as trusted
  A->>D: stores the state of the payment and the id of the event
  A->>D: in the same commit, the row that tells the screens
  A-->>S: 204
  Note over S,A: anything but a 2xx makes the simulator send again
```

| Steps | State | Where |
|---|---|---|
| 1 | exists | the sender: `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/EventDelivery.cs`; the address: `MotorcycleRental/src/MotorcycleRental.Api/Webhooks/PaymentWebhookEndpoint.cs` |
| 2 to 3 | exists | `MotorcycleRental/src/MotorcycleRental.Application/Payments/PaymentEventReceiver.cs`; one conditional statement, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/PaymentRepository.cs` |
| 4 | exists | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/20270102015210_LiveChanges.cs`, a trigger in the statement of the fact (D304) |
| 5 | exists | `MotorcycleRental/src/MotorcycleRental.Api/Webhooks/PaymentWebhookEndpoint.cs`; the answers are in [ADR 0012](adr/0012-payment-events-and-live-updates.md) |

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | too many events from one address: 429 | nothing | the simulator waits and sends again | F20 |
| 1 | the provider never confirms: nothing is sent to the platform | `Waiting`; one charge | the worker asks again each hour; the driver reads "waiting for payment", with no end | F19 |
| 1 | all the attempts end with the platform out | `Waiting` | within an hour the platform asks for the charge again, and the event comes again | F18 |
| 2 | forged, changed, old or out of time: 400 | nothing | the simulator sends its own again, signed again | F11, F12, SUC-17 E1, SUC-17 E2 |
| 3 | no rental matches: 204 | nothing | nobody | SUC-17 E3 |
| 3 | a good event with another amount than the one due: 204 | nothing; the rental still waits; an Error in the log | the worker, which asks for the charge again each hour, as with no confirmation | SUC-17 E4, [ADR 0012](adr/0012-payment-events-and-live-updates.md) |
| 3 | the row is held by another transaction: the event waits; past 10 s the simulator leaves and sends again | nothing, or paid once | the simulator | F17 |
| 3 | the database is down or fails half way: 500 | nothing: the state and the id are one commit | the simulator | F15 |
| 3 | the confirmation arrives before the worker recorded that the charge was accepted: 204 | `Paid`; the worker writes only its own columns | the worker stops asking | F10 |
| 3 | a copy inside the tolerance, or two deliveries at the same moment: 204 to each | one change, one id | – | F13, F14 |
| 5 | the platform takes too long, or the 204 is lost after the commit | `Paid`, once | the simulator sends again and gets 204 | F16 |

### COL-07 Tell the screens what changed

**System use cases:** SUC-18.

**Starts when:** a screen opens, after the sign-in. **Ends when:** the screen shows the change. The rows it reads are the ones of COL-02, COL-04, COL-05 and COL-06.

```mermaid
sequenceDiagram
  autonumber
  participant F as Angular front end
  participant L as Live channel
  participant A as API
  participant D as PostgreSQL
  F->>L: opens the connection with the token
  F->>A: after the connection is open, reads the state
  A-->>F: the state now
  L->>D: each second, while somebody is connected, asks for the new rows
  D-->>L: the new rows
  L->>F: a notice that carries ids
  F->>A: reads the state again
  A-->>F: the state now
```

| Steps | State | Where |
|---|---|---|
| 1 | planned (#70) | the channel is a part of the API and exists, one address for each role (`MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates/LiveEndpoints.cs`); the screen that connects does not |
| 2 to 3 | exists | the screens of the payment, of the free motorcycles and of the notifications read the state, and read it again every 5 s (`web/src/app/api/ask-again.ts`, #70) |
| 4 to 6 | exists | each instance of the API reads the table of changes itself: `MotorcycleRental/src/MotorcycleRental.Application/LiveUpdates/LiveChangeRound.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/LiveChangeRepository.cs`, `MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates/LiveChannel.cs` |
| 7 to 8 | planned (#70) | the screen reads again what the notice names, with the same reads as in steps 2 to 3 |

Until it listens to the channel the screen asks every 5 s (#70, step 1). After that, the screen goes on asking, more spaced, as a reserve (planned (#70): [ADR 0012](adr/0012-payment-events-and-live-updates.md), "Changed on 2026-12-30").

**If it stops here**

| At step | The caller was answered | Stored | Who goes on | Source |
|---|---|---|---|---|
| 1 | no token, a token that ended, another role or another origin: refused | nothing | – | F21, SUC-18 E1, SUC-18 E2 |
| 1 | the identity provider is down and the API has no keys: 500 | nothing | the screen tries again | F22 |
| 1 | it does not open: the screen shows the state and says that live updates stopped | nothing | the screen keeps trying | F24 |
| 4 | the commit of a fact was undone, or done before the process died | neither the fact nor the row, or both | each instance finds the row | F26 |
| 4 | a round fails or takes too long: no notice | the rows are kept | the next round that works | F27 |
| 4 | the change was made in another instance or in the worker, or an instance stops | the row | every instance reads it; a connection opens again elsewhere | F28 |
| 4 | a row committed after another that began later | the row | the next round, or the screen at its next question | F29 |
| 6 | a slow screen loses its connection; the others are not held | nothing | that screen reads the state when it is back | F25 |
| 6 | the connection drops or its token ends. A notice told twice is harmless: the screen reads the state again | nothing | the screen reconnects with a new token and reads | F23, SUC-18 A1 |

### Left out

| System use case | Why it is not a collaboration |
|---|---|
| SUC-02 | Only the API and PostgreSQL. The token is COL-01 |
| SUC-04 | Only the API and PostgreSQL. A list that changes by itself is COL-07 |
| SUC-05 | Only the API and PostgreSQL |
| SUC-06 | Only the API and PostgreSQL |
| SUC-08 | Only the API and PostgreSQL |
| SUC-11 | Only the API and PostgreSQL. A list that changes by itself is COL-07 |
| SUC-13 | Only the API and PostgreSQL |
| SUC-14 | Only the API and PostgreSQL |
| SUC-19 | The API and the worker send to the dashboard (#41), the trace of a message (#42) and the one of a request for a charge (#350) included; the operator finds them by an id and opens them, outside the application ([how to](follow-a-rental.md), #43) |

## 4. States of a rental and of a payment

### Rental

```mermaid
stateDiagram-v2
  [*] --> Active: rented
  Active --> Completed: returned
```

| State | How it is reached | How it is left |
|---|---|---|
| `Active` | The creation of the rental (COL-04) | The return (COL-05) |
| `Completed` | The return | Never |
| `Cancelled` | No operation leads to it; it is only in the enumeration, `MotorcycleRental/src/MotorcycleRental.Domain/Enums/RentalStatus.cs` | – |

### Payment

The three exist (`MotorcycleRental/src/MotorcycleRental.Domain/Enums/PaymentStatus.cs`, #320 and #68). It is a state of the payment and not of the rental: the rental is completed and the motorcycle free whatever happens to the payment. A rental with no return has none. The reasons are in [ADR 0012](adr/0012-payment-events-and-live-updates.md), D209.

```mermaid
stateDiagram-v2
  [*] --> Waiting: the return
  Waiting --> Paid: a good event
  Waiting --> Refused: a 422
  Refused --> Paid: a good event
```

| State | How it is reached | How it is left |
|---|---|---|
| `Waiting` | The return, in the same commit | A good event; a 422 |
| `Paid` | A good event | Never |
| `Refused` | The provider answered the charge 422 | Only a good event |

## 5. The error contract, seen by who calls

Every refusal of the API is problem details, with `errors` by field or a `detail` ([ADR 0007](adr/0007-error-shape-and-status-codes.md)). The sentences are in section 3 and in the exceptions of the [system use cases](system-use-cases.md). What each caller does with each answer:

**The front end** (401 and 403 since #32), and any other client of the API. In the screens of the fleet (#33) it is the person who repeats, not the application: a 400 is shown under each field, a 409, a 429 and a 500 show the sentence of the API with what was typed kept, and with no answer in 30 s the screen says that the motorcycle may have been registered. In the screens of the driver (#35) it is the person who repeats too: a 400 of the sign-up is shown under each field, and a 400 or a 413 of the photo offers another file; a 404 of who is not registered leads to the sign-up; a 409 shows its sentence, and the one of who is registered already offers the registration; any other refusal of the photo keeps the file and offers to send it again; with no answer in 30 s (for the photo, 30 s with no progress) the screen says that the person may be registered, or to send the photo again. Before the photo the screen reads who is registered, so that an ended token is renewed by a request with no body (D273). In the screens of the rental (#36) it is the person who repeats too, with the same `Idempotency-Key` while the end of a request is not known, but for "still running", which the page asks again by itself every 3 s for up to 90 s (D289, D292): "not found" offers another motorcycle, and any other 409 shows its sentence with what to do next, which the page finds out by the sentence or by reading who is registered (D293). In the screen of the return (#37) it is the person who repeats too, with the same key while the end is not known, and the page asks again by itself while "still running"; a refusal of the date offers to choose it again, and "Rental is not active" says that it was already returned. What any client does:

| Answer | What it does |
|---|---|
| 400 | Corrects the fields that `errors` names, or the body, and sends again; a rental or a return goes with a new `Idempotency-Key`, because a corrected body with the same key is answered 422 |
| 401 | Renews the token and repeats, or asks the person to sign in |
| 403 | Says that the account has not the role. Nothing to repeat |
| 404 | Reads again: the record does not exist, or is not of who asks |
| 405, 415 | A mistake of the application: not repeated |
| 409 | Reads again and tells the person. While the first request with a key runs, waits and repeats with the same key |
| 413 | Sends a smaller body or photo |
| 422 | Uses a new key: this one went with another request |
| 429 | Waits the seconds told and repeats |
| 500, or no answer | The operation may have been done. A read is asked again. A rental or a return is repeated with the same `Idempotency-Key` |

**The payment simulator**, with what the platform answers an event (`MotorcycleRental/src/MotorcycleRental.Api/Webhooks/PaymentWebhookEndpoint.cs`, #68): a 2xx ends the delivery. Anything else, a 400, a 413, a 429, a 500 or no answer, is sent again, up to 8 attempts, later when `Retry-After` says so.

**The worker**, with what the simulator answers a charge (`MotorcycleRental/src/MotorcycleRental.Application/Payments/ChargeRequester.cs`, #320):

| Answer | What it does |
|---|---|
| 201, 200 | Accepted. Asked again each hour while there is no confirmation |
| 422 | Refused for good: not asked again |
| Anything else, such as 401 (the secret) or 409 (another amount), or no answer in 10 s | Asks again, with a wait that grows, with no end |

## 6. What is not decided

Nothing. How the row of a rental enters with no trip to the database more is D304, kept by `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RentalCreationTripsTests.cs`.

## 7. Traceability

Counts by identifier: COL 7

Counts: collaborations: 7; system use cases: 19; in a collaboration: 10; left out: 9; ports: 20; states of a rental: 3; states of a payment: 3; failures of ADR 0012 cited: 29.

| Collaboration | System use cases | Records |
|---|---|---|
| COL-01 | SUC-01 | [0003](adr/0003-identity-provider.md) |
| COL-02 | SUC-03, SUC-07 | [0006](adr/0006-concurrency.md), [0008](adr/0008-transactional-outbox.md), [0012](adr/0012-payment-events-and-live-updates.md) |
| COL-03 | SUC-09, SUC-10 | [0006](adr/0006-concurrency.md), [0007](adr/0007-error-shape-and-status-codes.md) |
| COL-04 | SUC-12 | [0006](adr/0006-concurrency.md), [0009](adr/0009-idempotency-key.md), [0011](adr/0011-motorcycle-row-lock.md), [0012](adr/0012-payment-events-and-live-updates.md) |
| COL-05 | SUC-15, SUC-16 | [0006](adr/0006-concurrency.md), [0009](adr/0009-idempotency-key.md), [0012](adr/0012-payment-events-and-live-updates.md) |
| COL-06 | SUC-16, SUC-17 | [0012](adr/0012-payment-events-and-live-updates.md) |
| COL-07 | SUC-18 | [0012](adr/0012-payment-events-and-live-updates.md) |

| System use case | Collaborations |
|---|---|
| SUC-01 | COL-01 |
| SUC-02 | left out: section 3 |
| SUC-03 | COL-02 |
| SUC-04 | left out: section 3 |
| SUC-05 | left out: section 3 |
| SUC-06 | left out: section 3 |
| SUC-07 | COL-02 |
| SUC-08 | left out: section 3 |
| SUC-09 | COL-03 |
| SUC-10 | COL-03 |
| SUC-11 | left out: section 3 |
| SUC-12 | COL-04 |
| SUC-13 | left out: section 3 |
| SUC-14 | left out: section 3 |
| SUC-15 | COL-05 |
| SUC-16 | COL-05, COL-06 |
| SUC-17 | COL-06 |
| SUC-18 | COL-07 |
| SUC-19 | left out: section 3 |

| Part | Collaborations |
|---|---|
| API | COL-01, COL-02, COL-03, COL-04, COL-05, COL-06, COL-07 |
| Worker | COL-02, COL-05 |
| PostgreSQL | COL-02, COL-03, COL-04, COL-05, COL-06, COL-07 |
| RabbitMQ | COL-02 |
| Storage of the photos | COL-03 |
| pgAdmin | none: a page to look at the database |
| Client agent and egress proxy | none: an exploratory tester, outside the product |
| Keycloak | COL-01 |
| Angular front end | COL-01, COL-07 |
| Payment simulator | COL-05, COL-06 |
| Live channel | COL-07 |
| Traces, metrics and their view | none: the API and the worker send to it and neither waits for it (#41) |
| Redis | none: deferred (#39) |

Compared with its sources by `node docs/milestone-2/089-collaborations/evidence/check-collaborations.mjs`.
