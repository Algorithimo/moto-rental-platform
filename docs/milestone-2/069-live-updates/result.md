# Result of #69: the API tells the open screens what changed

Written on 2027-01-02, by [the plan](plan.md). The screens do not listen to the channel yet: they ask again every 5 s, and listening is step 2 of #70.

## What was done

- **The API** opens two addresses, `/api/live/driver` and `/api/live/administrator`, only as a WebSocket and only to the role of each (D305). The token comes in the address, and is believed there and nowhere else (D306).
- **Three messages**, each a hint with ids: `paymentChanged` to the person of the rental, `availabilityChanged` to every driver, `notificationAdded` to every administrator.
- **The rows** that the channel reads, in `LiveChanges`, are written by triggers of the database in the statement of the fact (D304). The creation of a rental makes no trip more: `RentalCreationTripsTests` is green and was not edited.
- **Each instance** reads the rows once a second, only while somebody is connected to it, tells each one once and removes the ones older than an hour.
- **`LiveUpdates:Enabled`** turns the channel off (D307).

## Acceptance criteria

The tests are in `MotorcycleRental/tests/MotorcycleRental.IntegrationTests`. The run on the local stack is [stack.txt](evidence/stack.txt), made by [stack.sh](evidence/stack.sh) with the `WebSocket` of Node ([page.mjs](evidence/page.mjs)), and not with the client of the tests.

| Criterion | State | Proof |
|---|---|---|
| 1. A connected driver receives the confirmation of their own payment, and not the one of another | Met | `LiveUpdatesTests.The_confirmation_of_a_payment_reaches_its_driver_in_every_open_page_and_nobody_else`; L6 |
| 2. A motorcycle rented or returned is told to the connected drivers | Met | `LiveUpdatesTests.A_motorcycle_rented_and_returned_is_told_to_every_driver_without_who_rented_it`, `LiveUpdatesTests.The_changes_of_one_motorcycle_in_the_same_round_are_told_in_the_order_they_happened`; L5 |
| 3. A notification stored is told to the connected administrators | Met | `LiveNotificationTests.A_notification_that_the_worker_stores_reaches_the_administrator_and_no_driver`; L4 |
| 4. A connection with no valid token, or to the events of another role, is refused | Met | `LiveAccessTests.With_no_good_token_nothing_opens`, `LiveAccessTests.The_address_of_another_role_does_not_open`; L1, L2 |
| 5. Verified on the local Compose stack | Met | L1 to L8 |

Functional cases: FT-108, FT-117 and FT-118 are automated. FT-028, FT-052, FT-105 and FT-115 are met in part: what is told is proved, and the screen that listens is step 2 of #70.

The whole suite: 901 unit and 901 integration tests before, 924 and 960 after, none failing ([suite.txt](evidence/suite.txt)). The rules broken on purpose are in [breaks.txt](evidence/breaks.txt), and the checkers in [checkers.txt](evidence/checkers.txt).

## What was not confirmed in the plan

| Doubt | Answer | Seen by |
|---|---|---|
| The reading of the body of a WebSocket request ends, in `RequestSizeMiddleware` and on the real server | Yes | `LiveAccessTests.A_person_opens_the_address_of_their_role_with_the_token_in_it` |
| `CloseOnAuthenticationExpiration` works with the `JwtBearer` of this API | Yes, by the clock of the machine and with no tolerance | `LiveAccessTests.The_connection_ends_with_its_token_and_a_new_token_opens_another` |
| A client that stops reading is closed after about 10 s and holds nobody | Yes | `LiveUpdatesTests.A_client_that_stops_reading_holds_nobody_and_loses_its_connection` |
| The INSERT of a rental stays one trip with a trigger on the table | Yes | `RentalCreationTripsTests` |

## What changed from the plan

- **The key of a row is a `Guid`, and not a number.** A test of the architecture asks every repository of the domain to have the same base. The rows are ordered by the time the database wrote in them.
- There are four triggers over three functions: a rental has one for the INSERT and one for the return.
- The addresses of the negotiation of SignalR are refused by this code. To ask for WebSocket alone does not close them.
- SignalR adds spans of its own to the traces, and the framework writes the whole address in one line of the log of Development, token included. Both are off.
- **A defect found before the merge.** Against a database that accepts and never answers, the first round took 34 s and not its limit: cancelling the command does not stop Npgsql before the 30 s of its own limit. The test had passed, because it waited up to 40 s. It now waits 20 s, was seen red, and the limit of the round is the one of the command too.
- **The unpublished commits were rewritten before the first push.** The scanner of the gate took the example key of the WebSocket standard (RFC 6455), written in `page.mjs`, for a secret. It opened nothing, but every commit counts, so a correction on top would still be refused. The key is now random at each run, `.gitleaks.toml` was not touched, and the proof on Compose was run again.
- RK-85 was added: nothing limits how many connections one person keeps open.
- `check-architecture.mjs`, of #84, reads the two addresses from `LiveEndpoints.cs`.
- While this waited, `main` received #38 and step 1 of #70. Decisions and risks kept their numbers; the task is T92 and not T90.

## What the merge changes, and how to undo it

The migration adds the table `LiveChanges`, three functions and four triggers on `Rentals`, `Payments` and `MotorcycleEvents`. It rewrites no row. From then on a write to those tables also writes one row, and **a trigger that failed would refuse the write of the fact**: each function does one INSERT, and only an error of the database makes it fail.

- To stop telling, with no deploy of another version: `LiveUpdates__Enabled=false`. The triggers go on writing, and nobody removes the rows until the channel is on again.
- To go back a version: the one before runs on this schema, because it does not know the table. The rows then grow by one for each change.
- To take all of it out: the `Down` of the migration drops the triggers, the functions and the table, and loses only hints. `LiveChangeRowTests.The_migration_goes_down_with_its_triggers_and_functions_and_up_again` keeps it.

## What was not checked

- The smoke test was not run here: it uses the names and ports of the development stack, which was up. The pipeline runs it.
- The characterization of the API was not run. No endpoint that it asks changed.
- Two instances were proved by the suite, and not on Compose, whose names and ports are fixed.
- No browser opened the channel, and no proxy was between the client and the API. nginx does not pass these addresses, and its `connect-src` is of #70.
- A token that ends, an API with no keys and a database that is out were proved by the suite alone.
- On a silent database, a round that has to open a connection is given up by the limit of Npgsql for opening one (15 s by default), and not by the one of the round.
- A page whose connection is open and not registered yet by the server, for some milliseconds, can miss a notice. Reading the state again covers it.
- The outputs of the runs that were red before the code were not kept; the deliberate breaks are the proof that is left.
- Nothing was checked in the cloud, which is off.

## What was learned about the practices

**A connection that stays open**, for the first time in this project.

- **What is true of a request is not true of a connection.** The token is checked once, when it opens, so its end had to be asked for. The entry of the log comes when it closes. The limit of requests counts only the opening.
- **CORS does not protect it.** The browser sends the `Origin` and opens it anyway; the server has to look.
- **The address is a place where secrets leak.** Two parts of the framework wrote the token with no line of this code doing it. Only a test that read every line of the log and every byte of the telemetry found them.
- **That something did not arrive is proved by a later message that did**, and never by waiting.

**A rule in a trigger.**

- It cannot be forgotten by a new write, and costs no trip. It is also invisible from the C#, so each place that stores one of the facts has a sentence about it.
- `now()` in a transaction is when it began. The order of the changes needs `clock_timestamp()`.
- **A test with a generous wait hides the time it is there to keep.** The durations of the tests of the suite are worth reading once: the defect above was the slowest line.

## Open points

None is new. RK-85 is to be looked at with the measures of step 2 of #70.
