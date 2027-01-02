# Requirements specification

Version 1.30, 2027-01-02 (1.30 says in FR-29 that the live channel of the API exists, #69; 1.29 says that FR-29 is partly met, with the screens that ask again, #70; 1.28 says that FR-33 is met with the screen of the return and counts again the requirements by state, #37; 1.27 names the screens of the rental in FR-15, FR-16 and FR-33, which stays partly met, #36; 1.26 says in FR-34 that the charge is found by the id of the rental, #350; 1.25 says that FR-34 is met and counts again the requirements by state, #43; 1.24 says what of FR-34 exists since #42; 1.23 says that FR-33 is partly met and counts again the requirements by state, #35; 1.22 says what of FR-34 exists since #41; 1.21 says that FR-32 is met and counts again the requirements by state, #34; 1.20 says that FR-28 is met and what of a confirmation is stored, in DR-05, #68; 1.19 says that FR-32 is partly met and counts again the requirements by state, #33; 1.18 says what of the payment is stored since #320, in DR-05; 1.17 says that FR-30 is met on the local stack, #32; 1.16 says that FR-20 is met and counts again the requirements by state, #57; 1.15 says that FR-13 and FR-14 are met, with JPEG accepted too, and what is left of NFR-09, #24; 1.14 says that FR-31 is met and, in DR-02, who a driver is and who makes the identifier, #29; 1.13 says in FR-30 and FR-31 what #28 did; 1.12 adds #320 to FR-28; 1.11 says that NFR-11 is deferred and that NFR-14 is no longer optional; 1.10 adds #308 to NFR-01; 1.9 dates the column State, adds #204 and #279 to NFR-06 and the list of a driver to FR-27 and dates the counts of the backlog, #281; 1.8 adds to FR-24 and FR-25 the last day a return accepts, #266; 1.7 says in FR-23 and FR-24 that at least one day is charged, #257; 1.0 accepted at the LCO gate; 1.1 adds NFR-16, the response-time target given by the owner at that gate; 1.2 updates the state of FR-18, FR-24 and FR-25 after #5; 1.3 updates FR-02, FR-21 and FR-26 after #64; 1.4 states the time zone of the day in FR-10, FR-18, FR-23 and FR-24 after #180; 1.5 names the issue that measures NFR-16 and its first result; 1.6 adds to FR-25 the return dated before the day it is registered, #206). Steps 9 and 10 of the method ([scope.md](scope.md)). Derived from the [business use cases](business-use-cases.md) v1.0 and the business rules of the [process model](process.md) v1.0. Accepted under the owner's standing instruction; confirmed by the owner with the go of the LCO gate on 2026-12-22.

## 1. Purpose and reading

This page is the one numbered list of what the product must do. A test, a risk and an issue point to a requirement by its identifier. It does not replace the issues: an issue says how and when a requirement is delivered, with its own acceptance criteria.

- **FR-** functional requirement: something the product does for an actor. Each comes from a business use case.
- **NFR-** non-functional requirement: a quality or a constraint. Each says where it comes from.
- **DR-** data requirement: what must be kept.
- **State** compares the requirement with the code on 2026-12-29, and FR-13, FR-14 and FR-30 on 2026-12-30 (first read on 2026-12-22 from [diagnosis.md](diagnosis.md) and updated by the issues since): *Met* (with the place in the code), *Partial* (what exists and the issue that completes it) or *Planned* (the issues that deliver it).

The product scenario is fiction; no requirement here carries a volume or a number of users, because none was measured or asked for. The one response-time target (NFR-16) was given by the owner; it is a target; the times measured so far are in the [result of #138](milestone-1/138-response-time/result.md).

## 2. Functional requirements

| # | The platform must | Use cases | Rules | State | Where, or delivered by |
|---|---|---|---|---|---|
| FR-01 | Register a motorcycle with identifier, year, model and plate, refusing an invalid year or plate | UC-01 | BR-02, BR-03 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:67` |
| FR-02 | Refuse a plate that another motorcycle has, also when two registrations arrive at the same moment | UC-01, UC-03 | BR-01 | Met | Single request: `MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:63`. Same moment: the unique index, answered as a refusal since #64 |
| FR-03 | List the motorcycles, all or filtered by part of the plate, in pages (#207) | UC-02 | – | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:29` |
| FR-04 | Change the plate of a motorcycle that has no active rental | UC-03 | BR-05 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:85`. Also when a rental is created at the same moment: a lock of the row (#188) |
| FR-05 | Remove a motorcycle that was never rented | UC-04 | BR-06 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs:103` |
| FR-06 | Announce every registered motorcycle by an event that is not lost when the broker is unavailable | UC-01, UC-15 | BR-04 | Met | Stored with the motorcycle: `MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs:91`; sent by the worker (#56). Not yet in the published environment, which has no worker until #23 |
| FR-07 | Store a notification when the year of the registered motorcycle is the cutoff year, read from configuration | UC-15 | BR-04 | Met | `MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs:25`; the year is the setting `Notifications:CutoffYear` (#21) |
| FR-08 | Store a notification once when the same event is delivered more than once | UC-15 | BR-04 | Met | The id of the event is checked and guarded by a unique index (#21), and is the same in every delivery (#56) |
| FR-09 | Show the stored notifications, newest first | UC-05 | BR-04 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/NotificationsController.cs:31` (#20); the screen, `web/src/app/notifications` (#34) |
| FR-10 | Sign up a driver with name, company number, birth date, licence number and category, refusing invalid data and anyone under 18 on the day of the business | UC-06 | BR-07, BR-10 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:85` |
| FR-11 | Refuse a company number or a licence number that another driver has | UC-06 | BR-08, BR-09 | Met | `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs:64` |
| FR-12 | Show a driver by its key or by its identifier | UC-06 | – | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs:46` |
| FR-13 | Receive the licence photo as PNG, BMP or JPEG, checking the content and not only the name, and keep it in file storage under a name the platform chooses | UC-07 | BR-11 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs:31`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs:30`. JPEG accepted by the owner (PA-99) |
| FR-14 | Replace the licence photo when the driver sends a new one | UC-07 | BR-11 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:54`; the one before is removed after the new one is saved, `MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs:203` |
| FR-15 | List the motorcycles that have no active rental, in pages (#207) | UC-08 | BR-14 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/AvailableMotorcyclesController.cs:28` (#19); the screen, `web/src/app/rental/available.ts` (#36) |
| FR-16 | List the plans with their daily rates | UC-08 | BR-15 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:31`, from `MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs:15` (#19); the screen, `web/src/app/rental/available.ts` (#36) |
| FR-17 | Create a rental only for a driver of category A or AB who has no active rental, and only for a motorcycle that has none | UC-09 | BR-12, BR-13, BR-14 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:62` |
| FR-18 | Start every rental on the day after it is created, counted in the time zone of the business and not of the machine | UC-09 | BR-16 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:48` (#5); the day comes from `MotorcycleRental/src/MotorcycleRental.Application/Common/ClockExtensions.cs:10` in the zone of the setting `Business:TimeZone` (#180) |
| FR-19 | Record in the rental the daily rate of the plan, the expected end and the total | UC-09 | BR-15, BR-17 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:53` |
| FR-20 | Refuse a rental to a driver who has not sent the licence photo | UC-09 | BR-18 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs:86` |
| FR-21 | When requests arrive at the same moment, create at most one active rental per motorcycle and per driver | UC-09 | BR-13, BR-14 | Met | Two partial unique indexes, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/RentalConfiguration.cs:104` (#64) |
| FR-22 | Answer a repeated request that carries the same idempotency key with the response of the first one, with no second effect | UC-09, UC-11 | BR-13, BR-21 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs:30` (#73, 2026-12-24, [ADR 0009](adr/0009-idempotency-key.md)): the start of a rental and the return, when the client sends `Idempotency-Key` |
| FR-23 | Simulate a return on a given date, showing days used, penalty or extra charge and final amount, without changing the rental; at least one day is charged, so a return on the start date shows 1 day used | UC-10 | BR-19, BR-20 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:142`; a date sent with an offset is the day it is in the time zone of the business (#180) |
| FR-24 | Return a motorcycle: calculate the final amount, close the rental and record the end date; the date is from the day the return is registered up to the expected end or, when that has passed, that day only (FR-25); at least one day is charged, also on a return on the start date | UC-11 | BR-19, BR-20, BR-21 | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:176`; the end date is recorded since #5; a date sent with an offset is read as in FR-23 (#180) |
| FR-25 | Refuse a simulation or a return with no date, or dated before the start of the rental; refuse a return dated before the day it is registered, or after the expected end when that day is not today | UC-10, UC-11 | BR-19 | Met | `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:112` (#5); the return dated before today, `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:91` (#206); the return dated after the last day accepted, `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:96` (#266); the missing date by the validators of the two requests (#130) |
| FR-26 | When two returns of one rental arrive at the same moment, accept one | UC-11 | BR-21 | Met | The version of the rental row refuses the second writer (#64) |
| FR-27 | Show a rental, and the rentals of a driver in pages (#207) | UC-11 | – | Met | `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:51`, `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs:70` |
| FR-28 | Receive the confirmation of a payment from the payment provider, accept it only with a valid signature and record it once | UC-12 | – | Met | On the local stack, from the simulator (#67) of a charge that the platform asked for (#320): `MotorcycleRental/src/MotorcycleRental.Application/Payments/PaymentEventReceiver.cs` (#68, 2026-12-30, [ADR 0012](adr/0012-payment-events-and-live-updates.md)) |
| FR-29 | Show on screen, without refreshing, a confirmed payment, a motorcycle that stopped being available and a new notification | UC-12, UC-08, UC-05 | – | Partial | The three screens read the state again every 5 s and change with no reload (#70, step 1): `web/src/app/api/ask-again.ts:8`. The API also tells who is connected, `MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates` (#69); the screens do not listen to it yet: step 2 of #70. Decided in #66 |
| FR-30 | Sign people in through an identity provider and recognise the role, administrator or driver | UC-13 | BR-22 | Partial | On the local stack: the provider (#27), the role read by the API (#28) and the sign-in of the front end, `web/src/app/auth/oidc-provider.ts` (#32). The published provider is #30 |
| FR-31 | Let only the administrator manage motorcycles, and let a driver act only on their own data | UC-13 | BR-22 | Met | `MotorcycleRental/src/MotorcycleRental.Application/Common/Caller.cs:17` |
| FR-32 | Offer the administrator screens: fleet list, registration and notifications | UC-01, UC-02, UC-05 | – | Met | The fleet and the registration, `web/src/app/motorcycles` (#31, #33), and the notifications, `web/src/app/notifications` (#34), on the local stack |
| FR-33 | Offer the driver screens: sign-up with photo, available motorcycles and plans, start of rental, return with simulated and final amount | UC-06, UC-07, UC-08, UC-09, UC-10, UC-11 | – | Met | On the local stack: the sign-up, the photo and the registration, `web/src/app/registration` (#31, #35), the rental (#36) and the return with the simulated and the final amount (#37), `web/src/app/rental` |
| FR-34 | Let the operator follow one request across the API, the database and the messages, in a monitoring panel | UC-14 | – | Met | On the local stack: the trace of a request with its commands of the database (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/TelemetryRegistration.cs`, #41), through the messages up to the notification (`MotorcycleRental/src/MotorcycleRental.Application/Outbox/EventTrace.cs`, #42), found by the id of a rental or of a motorcycle (`MotorcycleRental/follow.sh`, [how to](follow-a-rental.md), #43). A rental is several traces, and the one of each request for its charge is found by the id too (#350); an attempt to send that failed is not in a trace (#350) |

## 3. Non-functional requirements

| # | Requirement | Comes from | Delivered by |
|---|---|---|---|
| NFR-01 | The whole happy path runs for anyone through a public link | The goal | #16, #17, #38, #308 |
| NFR-02 | Cost is bounded: a budget alert, scale to zero where the service offers it, and one command that removes everything | Constraint of the owner | #12, #13, #40 |
| NFR-03 | No secret is in the repository, and the pipeline reaches the cloud by federated identity, with no stored key | Constraint of the owner | #14, #15 |
| NFR-04 | The runtime is a supported long-term version | Diagnosis: the one found was out of support. Met since #4: .NET 10, supported until 2028-11-14 | #4 |
| NFR-05 | Rules are covered by automated tests at each level of the pyramid, run on every pull request; the happy path is tested end to end and explored by a client agent | Constraint of the owner | #5, #6, #7, #8, #9, #38, #59 |
| NFR-06 | Dependencies and code are scanned for known vulnerabilities and for secrets | Public repository | #10, #204, #279 |
| NFR-07 | The same image runs locally and in the cloud; configuration comes from the environment; the schema changes only by migrations applied by the pipeline | Diagnosis: startup depends on the Development environment | #11, #15, #18 |
| NFR-08 | Messaging does not depend on one broker: RabbitMQ locally, a managed broker in the cloud, and the consumer in its own process | Scale to zero: the API wakes on HTTP, the consumer on messages | #21 and #22 done (the rule has no type of a broker; the consumer is the worker process); #23 |
| NFR-09 | File storage does not depend on one provider: an emulator locally, managed storage in the cloud | Scale to zero: local files disappear | #24 done for the emulator (`Storage:Provider`); the managed storage, #308 |
| NFR-10 | The direction of dependencies between layers is enforced by tests | Decision record of #58 | #58 |
| NFR-11 | The most read queries are served from a cache whose invalidation is tested. Deferred by the owner on 2026-12-29 until the target of NFR-16 is missed even after #312 (D184) | Differentiator of the goal | #39, #40 |
| NFR-12 | Public text states only what is real: no invented usage number, no claim without code, no name of the company that issued the challenge | Constraint of the owner | #3, #25, #50 |
| NFR-13 | Decisions of architecture are recorded with the options that were discarded | Working rules | #2, #12, #26, #44, #66 |
| NFR-14 | The environment can be recreated from code | Phase 3, needed by the migration to Azure (D185) | #45, #46, #47, #48 |
| NFR-15 | A visitor can walk the demo alone, with demo users and a way to reset the data | The goal | #49 |
| NFR-16 | The API answers within 100 ms. Read as: time spent by the server on a request, 95th percentile, for every endpoint of the happy path, with the instance already running (the first request after a scale to zero is outside the target and is reported apart) | Target given by the owner at the LCO gate; the reading is decision D20, confirmed by the owner on 2026-12-29 | #138: a check run on demand measures it. Not met on 2026-12-26: the creation of a rental was above 100 ms in the two runs that compared with the target ([result](milestone-1/138-response-time/result.md)). #192, 2026-12-27: met by every endpoint with the process up for some minutes, and not always in the first minutes after a start ([result](milestone-1/192-rental-creation-time/result.md)) |

## 4. Data requirements

| # | What is kept | Comes from | State |
|---|---|---|---|
| DR-01 | Motorcycle: identifier, year, model, plate (unique) | BR-01, BR-02, BR-03 | Exists |
| DR-02 | Driver: the person of the identity provider (unique; none in a driver stored before the sign-in), identifier (unique, made by the platform), name, company number (unique), birth date, licence number (unique), licence category, reference to the licence photo (the name of the file in the storage) | BR-07, BR-08, BR-09, BR-10, BR-11 | Exists |
| DR-03 | Rental: motorcycle, driver, plan, daily rate, start, expected end, end, total, penalty, extra charge, final amount, status | BR-15, BR-17, BR-19, BR-20, BR-21 | Exists; the end is recorded since #5 |
| DR-04 | Notification: motorcycle, year, when it was received, and the identifier of the event that caused it | BR-04 | Exists, with the event identifier since #21 |
| DR-05 | Payment: rental, amount, status, and the identifier of the confirmation received | UC-12 | Stored: rental, amount and status since #320, the identifier and the time of the confirmation since #68 |

## 5. Findings

Shown to the owner at the LCO gate; nothing was created or changed because of them.

The counts of issues below are of 2026-12-22, when the backlog had 76; they were not counted again.

**Requirements with no issue.** None that needs one: the 11 requirements with no issue are the ones the code already meets.

**Issues with no requirement.** 16 issues trace to no requirement, because they are about the project and not about the product: #1 (the diagnosis, closed), #51 (résumé lines) and #76 to #89 (the artifacts of the method). Proposal: keep them as they are.

**Proposals that would change an issue** (a change of scope is decided by the owner):

1. FR-02 asks that two registrations of the same plate at the same moment be refused cleanly. Version 1.0 of this page said #64 did not name this case. That was wrong: the acceptance criteria of #64 already ask for "already registered" on a duplicate plate, company number or licence sent concurrently. The finding was written from the title of the issue without opening it; nothing has to change in #64.
2. The identifier of a motorcycle is not unique, while the identifier of a driver is (found in #77). No rule, use case or step of the goal asks for it. Proposal: no requirement; recorded as decision D12.
3. Plans of 30, 45 and 50 days have no penalty for early return in the code, and the original statement defines penalties only for 7 and 15 days. FR-24 follows the code. Proposal: #5 writes the test that fixes this as the rule.

## 6. Traceability

Counts by identifier: FR 34, NFR 16, DR 5

| From | To | Result |
|---|---|---|
| Business use cases | Functional requirements | 15 of 15 use cases have at least one requirement |
| Functional requirements | Use cases | 34 of 34 trace to a use case |
| Functional requirements | State | 32 met, 2 partial, 0 planned |
| Business rules | Requirements | 22 of 22 rules are cited by a functional or a data requirement |
| Issues of the backlog | Requirements | 60 of 76 issues trace to a requirement; 16 are listed above with the reason |
