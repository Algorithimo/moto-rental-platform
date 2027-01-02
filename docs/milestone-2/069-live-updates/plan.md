# Plan of #69: live updates over WebSocket

Approach: bdd+tdd

Issue: [#69](https://github.com/Algorithimo/moto-rental-platform/issues/69). Written on 2027-01-01 against `a1830a8`. The channel, its messages, how the table of changes is read and the failures F21 to F29 are decided in [ADR 0012](../../adr/0012-payment-events-and-live-updates.md) and are not repeated or reopened here. This page says how it is built and how it is proved.

## Practice

BDD and TDD, specification by example: the triage agrees with the label, because what a signed-in person receives changes, with several cases. First use here of a connection that stays open and of triggers in the database, so `result.md` says how each worked.

### How it is today

Nobody is told of anything. The facts are stored by two processes, in five places:

| Fact | Who stores it | How |
|---|---|---|
| A motorcycle is rented | API, `RentalService.CreateAsync` | one INSERT, and no more trips than `RentalCreationTripsTests` lists |
| A motorcycle is returned | API, `RentalService.ProcessReturnAsync` | `SaveChanges` with the payment |
| A payment is paid | API, `PaymentRepository.ConfirmAsync` | one UPDATE, outside `SaveChanges` |
| A payment is refused | worker, `PaymentRepository.RecordRefusedAsync` | one UPDATE, outside `SaveChanges` |
| A notification is stored | worker, `MotorcycleCreatedHandler` | `SaveChanges` |

### How it will be

1. **The table `LiveChanges`**, an entity of the model (so `ResetAsync` empties it): an identity number, the kind, the id of the record, the payment state or the availability, the person to tell (payments only), and the time. No foreign key, and no index but the key and the time.
2. **Three triggers write it** (D304), created by the migration, with the time of `clock_timestamp()`:
   - `Rentals`, after INSERT of an active one: not available; after an UPDATE that leaves `Active`: available.
   - `Payments`, after an UPDATE that changes `Status`: the new state, with the `Subject` of the driver of the rental. A driver with no `Subject` (stored before #29) gives no row: nobody can sign in as them.
   - `MotorcycleEvents`, after INSERT: the id of the notification.
3. **Who reads is of the application** (`Application/LiveUpdates`), with no type of SignalR: one class does a round (from when to read, which ids were already told, when to remove) and tells through the interface `ILiveChannel`. The table is behind a repository of the domain, in the unit of work.
4. **The API** has the two hubs, with no method for a client to call, `ILiveChannel` over `IHubContext`, the count of open connections, and the background service that runs a round each second while the count is above zero.
5. **The addresses**: `/api/live/driver` (`Policies.Driver`) and `/api/live/administrator` (`Policies.Administrator`), WebSocket only.

| Message | Body |
|---|---|
| `paymentChanged` | `{ "rentalId": "…", "status": "Paid" }`, the words of `paymentStatus` |
| `availabilityChanged` | `{ "motorcycleId": "…", "available": false }` |
| `notificationAdded` | `{ "notificationId": "…" }` |

### Decisions

Taken under the standing instruction; they go to [milestones](../../milestones.md).

| Id | Decision | Why, and what was not chosen |
|---|---|---|
| D304 | The rows of the table of changes are written by triggers, for the three facts | The row goes in the same statement as the fact: no trip more in any operation, in the API and in the worker, also where the write is an UPDATE outside `SaveChanges`, and no future write can forget it. Its cost: a rule that the C# does not show, so a comment in each place that stores a fact points to it. Not chosen: the row added by each use case, which asks for a transaction around the single INSERT of a rental and around the two UPDATEs; the trigger for the rental alone, which leaves two ways of doing one thing |
| D305 | At the two addresses only a WebSocket opens something: another GET is 400 and another method 405, in the shape of ADR 0007, so the negotiation of SignalR is closed too. An `Origin` that is not in `Cors:AllowedOrigins` is 403, by the same policy of CORS; the one of the API itself is not in the list and is refused. With no `Origin` it is not a browser, and the token alone decides | One list of origins. No page served by the API needs the channel. A negotiation answered by one instance is useless in another. Not chosen: the option of ASP.NET Core for WebSockets, which takes an empty list as "everybody" |
| D306 | The token is read from `access_token` in the address only at the endpoints of a hub, when there is no `Authorization` header; the wait for the keys is the same as for the header | F22. Everywhere else a token in the address is no token |
| D307 | `LiveUpdates:Enabled` turns the channel off; it is on by default. Off, the addresses do not exist and nothing reads the table; the triggers go on writing | #70 measures without it. The rows of a channel that is off are removed when it is on again, the limit that ADR 0012 accepts |
| D308 | The registration and the removal of a motorcycle are not told as a change of availability | The criterion says rented or returned. The question of each 60 s (#70) shows them. Not chosen: two more triggers, which nobody asked for |

Settings of the section `LiveUpdates`, read as `PaymentSetting` reads its own (absent means the default, a wrong one stops the start): `Enabled` (true), `PollingIntervalSeconds` (1), `RoundTimeoutSeconds` (5), `LookBackSeconds` (60), `RemoveAfterMinutes` (60). The last has to be longer than the look back.

### What to watch

- `RequestSizeMiddleware` reads a body with no declared length to its end. On a request that becomes a WebSocket that may wait for ever: see it on the real web server before anything else.
- The send of SignalR to all waits for every connection. A round starts the sends and does not wait for them; a send that fails later is observed and logged, or it becomes an unobserved exception.
- The round has one time limit for the reading. The removal is a command apart, after the telling, with its own limit: one that fails changes nothing of what was told.
- Removal follows `OutboxRepository.RemoveSentAsync` (in parts, `SKIP LOCKED`). At the first round and then once a minute; when a part came full, again at the next round.
- `Microsoft.AspNetCore.Hosting.Diagnostics` goes to Warning in `appsettings.json`, which the Development file inherits. The test runs with the settings of Development.
- The identifier of a person goes in the row, and never in a message or in the log.
- A span of the database with nothing behind it begins no trace (`TraceStart`); the request of the channel is one span, when it closes.
- Known limit, for `result.md`: a screen whose connection is open and not yet registered by SignalR, for some milliseconds, can miss a notice. The reserve of #70 covers it.

## Alternatives considered

| Subject | Left | Why |
|---|---|---|
| Practice | `tdd` alone | Who receives what is the rule of the issue, and it would stay implicit in the tests |
| | A contract test with the client of SignalR for JavaScript | There is no front end for it yet: it is of #70 |
| Client of the tests | The package `Microsoft.AspNetCore.SignalR.Client` | It sends the token in a header, and a browser cannot. A `ClientWebSocket` with the JSON protocol sends what a browser sends, and no package is added |
| Where a round runs | A query for each connection | The queries would grow with the screens |
| | The worker reads and calls the API | One more address between processes, and the worker does not know the instances |
| What is kept of a round | The last number read | Numbers are committed out of order, so a late one would be lost (F29) |

## Behaviour (BDD)

D1 and D3 are drivers, A1 is an administrator. R1 is a rental of D1, returned, with the payment waiting. M1 is a motorcycle of 2024. "Connected" is a WebSocket open at the address of the role, with the token in the address. "Is told" means within a few seconds, with no request.

### What each person receives

**S1. The confirmation of a payment reaches its driver and nobody else** (criterion 1, FT-108, FT-115, TM-51)
- Given D1, D3 and A1 connected
- When the provider sends the signed event that says R1 was paid
- Then D1 is told that the payment of R1 is `Paid`
- And D3 and A1 are not: each receives a later notice of theirs, and nothing about R1 before it

**S2. A refused charge reaches its driver**
- Given D1 connected and R1 waiting
- When the worker records that the provider refused the charge for good
- Then D1 is told that it is `Refused`

**S3. An event that changes nothing tells nothing**
- Given R1 paid
- When the same event arrives again, or another, or one with another amount
- Then no row is stored

**S4. A motorcycle that is rented, and then returned** (criterion 2, FT-052, FT-115)
- Given D1 and D3 connected, M1 free
- When D1 rents M1
- Then both are told that M1 is not available, with nothing that says who rented it
- When D1 returns it
- Then both are told, after that, that M1 is available

**S5. A new notification reaches the administrators** (criterion 3, FT-028, FT-115)
- Given A1 connected to the API, and the worker running
- When a motorcycle of 2024 is registered
- Then A1 is told the id of the notification, which is in `GET /api/admin/notifications`
- And D1, connected, is not told

**S6. A person with two open pages** is told in both.

### Who may connect

**S7. No good token** (criterion 4, FT-117, F21)
- When the connection has no token, one that ended, one signed by another, or one that does not say who the person is
- Then 401, and it does not open

**S8. The address of another role** (criterion 4, FT-118, F21)
- When D1 connects to the address of the administrator, or A1 to the one of the driver
- Then 403, and it does not open

**S9. The page of another site** (F21)
- When a page whose `Origin` is not in the list connects with a good token, also with the list empty
- Then 403. The page of the front end opens it, and so does a program with no `Origin`

**S10. The token in the address is good only there**
- When `GET /api/drivers/me` is asked with `access_token` in the address and no header
- Then 401

**S11. The connection ends with its token** (F23)
- Given D1 connected with a token that ends in some seconds
- Then the connection is closed when it ends, and a new token opens another

**S12. The identity provider is down and the API has no keys** (F22)
- When somebody connects with a token in the address
- Then 500, no later than today with a header, and not 401

**S13. It is not a WebSocket**: a GET is 400, and a POST, the one of the negotiation too, 405, in the shape of every refusal.

**S14. The token is in no log and in no trace**
- Given the settings of Development, and the ones of Production
- When a connection opens, is refused and closes
- Then no line of the log and no byte sent to the telemetry has the token; the request is logged once, with the path alone

### When something fails

| # | Mechanism and failure | What the client receives | What is stored |
|---|---|---|---|
| S15 | Trigger: the rental is refused or undone (F26) | The refusal of today, and nobody is told | Neither the fact nor the row |
| S16 | Table of changes: a row is committed after another with a larger number that was already told (F29) | It is told in a later round | The row |
| S17 | The same: the minute is read again | Nothing twice while somebody stays connected | – |
| S18 | Round: the database is out, or silent (F27) | No notice; one Warning for each round that failed; a round ends by its limit. With the database back, what happened meanwhile is told. Requests answer as today | The rows |
| S19 | Two instances: the change is made in one and the person is connected to the other (F28) | Told by the one that has the connection | One row |
| S20 | A client that stops reading (F25) | The others are told in time and the next round does not wait; that client loses its connection | Nothing |
| S21 | Nobody is connected | – | No query is made. The first round after it starts one minute before now, and removes the rows older than an hour |
| S22 | Removal: two instances at once, it fails, or it does not end | Nobody notices: a Warning, and it is tried again. A rental stored meanwhile does not wait for it | Rows younger than an hour are never removed |
| S23 | The channel is turned off | 404 to who signed in, 401 to who did not, as any address that does not exist | The rows, unread |
| S24 | The API stops with connections open | They are closed, and the process ends in time | Nothing |
| S25 | Settings: zero, negative or no number; a removal not longer than the look back | The API does not start, and the message names the setting | – |

## Test plan (TDD)

One test at a time, red first; one that is green at birth is seen failing by breaking the rule on purpose. The clock, the repository and the channel sit behind interfaces in the unit tests. The integration tests use the PostgreSQL of the suite, the real web server (`OnTheWebServer`) and a client of their own, `Support/LiveScreen.cs`: a `ClientWebSocket` with the JSON protocol of SignalR, the token in the address and, when asked, an `Origin`. No package is added.

### Step 1. The rows (integration, `LiveChangeRowTests`)
1. A rental stores one row, not available; its return stores another, available (S4).
2. A payment that is paid, and one that is refused, store the state and the person (S1, S2); one that changes nothing stores none (S3); a driver with no subject stores none.
3. A notification stores its id (S5).
4. A rental that the database refuses stores none (S15).
5. `RentalCreationTripsTests` stays green and is not edited. **If it goes red, stop and say so** (ADR 0012).
6. The migration goes down and up again, and the triggers and functions are gone in between.

### Step 2. A round (unit, `LiveChangeRoundTests`, with fakes)
7. The first round starts at the look back; the next ones at the look back before the last that worked, by the clock of the database (S16, S21).
8. What was told is not told again, also after many rounds, and what is forgotten is only what cannot be read any more (S17).
9. A round that fails leaves the start of the next where it was, and nothing is taken as told that was not (S18).
10. After nobody was connected it starts again (S21).
11. A send that never ends does not hold the round; one that fails is logged (S20).
12. Removal: at the first round, then once a minute, again at the next round after a full part; its failure changes nothing (S22).

### Step 3. Reading and removing (integration, `LiveChangeRepositoryTests`)
13. What a reading brings, with its own time also when there is nothing; a row committed late by a held transaction comes in a later one (S16).
14. Only rows older than the limit are removed; two removals at once do not fail, and a rental does not wait for one that is held (S22).

### Step 4. Who may connect (integration, `LiveAccessTests`)
15. S7, S8, S9 (the empty list included), S10, S12, S13.
16. The two addresses, and the ones of the negotiation, have rows in `AuthorizationMatrixTests`.
17. S11, with a token of a few seconds.

### Step 5. What arrives (integration, `LiveUpdatesTests`)
18. S1, S4, S6. That something was not received is proved by a later notice, never by a wait.
19. S5, with the worker of `ApiWithBrokerFixture`.
20. S19, two hosts on one database.
21. S18, with `DatabaseDoor`, closed and silent.
22. S20, with a client that never reads and enough rows to fill what the network keeps.
23. S21 (`DatabaseTrips` on the host), S23, S24.

### Step 6. The log, the telemetry and the settings
24. S14: every line of a host with the settings of Development, and the bytes of `Receiver`.
25. S25 (unit).

### On the local Compose stack

In a disposable copy, by a script in `evidence/`, with a client that is not the one of the tests (the `WebSocket` of Node, which opens it as a browser does): S1 with the real simulator, S4 and S5 with the real worker and Keycloak, S7, S8 and S9; then the logs of `api`, searched for the token. The smoke test passes.

### What is not here

The screens, the client of SignalR, its reconnection, the `connect-src` of nginx and the measures are of #70. Two instances are proved in the suite and not on Compose, whose names and ports are fixed.

## Not confirmed

Each is seen by the test named, before code leans on it; if one is false, `result.md` says what was done instead.

- That the web server gives the reading of the body of a WebSocket request an end (test 18, the first connection).
- That `CloseOnAuthenticationExpiration` works with the `JwtBearer` of this API, which keeps its own options, and with which clock (test 17).
- That a client that stops reading is closed after about 10 s and does not hold the others (test 22).
- That the single INSERT of a rental stays one trip with a trigger on the table (test 5).

## Pages to update

`docs/architecture.md`, `docs/collaborations.md`, `docs/system-use-cases.md` and `docs/functional-test-cases.md` with the check of each (what is of #70 stays planned); FR-29 in the requirements; TM-51 and the token in the address in the threat model; the risks; the first paragraph of ADR 0012; the addresses and the settings where the webhook has its own; `CLAUDE.md` and the guide of tests; milestones, roadmap (both) and the progress page.
