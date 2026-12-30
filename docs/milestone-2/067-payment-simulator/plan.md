# Plan of #67: payment provider simulator that sends signed webhooks

Approach: tdd

There are no business scenarios here: the simulator is an outside program, and what a driver sees belongs to #68, #69, #70 and #320. The contract is [ADR 0012](../../adr/0012-payment-events-and-live-updates.md) (D208, D209), and this plan does not repeat its tables.

## Practice

Red, green, refactor, one test at a time, from the pure parts (signature, charge, waits) to the two real web servers. The other side of the webhook is a receiver made for the test. On the Compose stack the receiver is a small Node program that computes the signature by itself, so the two sides do not share a mistake.

## Alternatives considered

| Practice | Why not |
|---|---|
| Contract test between the platform and the simulator | Only one side exists. #320 and #68 can write it from the tables of the record |
| Only a check in containers | Twelve minutes of retries, lost answers and requests at the same moment cannot be forced there |

### Choices left to this plan

All take the recommended option. The numbers go to [milestones.md](../../milestones.md).

| # | Choice | Taken | Left, and the cost of each |
|---|---|---|---|
| D216 | Where it lives and where its tests run | A sixth project, `MotorcycleRental.PaymentSimulator`, that references no other project and that no project of `src/` references; a new target of the same Dockerfile. Tests in the two test projects that exist | A Node program: another language for the retries, and outside the suite and its coverage. Endpoints inside the API: a sender controlled from inside, against the "Why" of the issue. A test project of its own: one more step in `ci.yml`, a guarded path |
| D217 | Controls at an address apart | Two web servers in one process, each with its port and its secret: 8080 for the charges, 8081 for the controls (8090 and 8091 on `127.0.0.1` of the machine) | One server with two paths: whoever reaches the charges reaches the controls. One server on two ports, told apart by `RequireHost`: the header `Host` is written by the caller. A second program: the two have to share the state |
| D218 | Charges after a restart | **Kept in memory only. The id of the event is made from the id of the rental** (`evt_` and its 32 hexadecimal digits), so it is the same after a restart | A file for each charge in a volume: a volume, permissions, a file half written, reading at the start. A database: a schema and a migration. Both only save a wait of up to one hour in a simulator |
| D219 | How a test chooses a delivery | One mode at a time, for all charges, until it is changed: `PUT /mode` | A switch for each behaviour: combinations nobody asked for. A mode for one rental or amount: refused by the record. A mode that ends after one use: two charges together compete for it |

**What D218 does to F6 and F18.** They still hold. The rental identifies the charge, so there is never a second one. What changes after a restart:

- The repeated request is answered 201 and not 200. The platform does the same with both.
- An event that was on its way is lost, and comes back with the next request of the platform (each hour). The rental waits until then.
- The event has the same id and a new time of confirmation.
- Another amount for the same rental is accepted once, because the first was forgotten. The platform sends one amount for each rental and compares the amount of the event (record, "What the platform answers").
- A charge refused by the mode `refuse` is forgotten. The platform does not ask again after a 422, except when that answer was lost.

The table of charges grows until a restart. This is accepted: one short record for each return, on a local stack.

## Design

### Files of the program

All in `MotorcycleRental/src/MotorcycleRental.PaymentSimulator/`. No package and no `appsettings.json`: the settings files of two hosts already overwrote each other in a test folder (#165), so the defaults are in the code.

| File | Holds |
|---|---|
| `MotorcycleRental.PaymentSimulator.csproj` | `Microsoft.NET.Sdk.Web`, `net10.0`, no reference |
| `Program.cs` | A class inside the namespace, with `Main`, and not top-level statements: a second public `Program` would make `WebApplicationFactory<Program>` ambiguous |
| `SimulatorSettings.cs` | Reads the settings and refuses to start with a wrong one |
| `WebhookSignature.cs` | Reads the secret and signs `id.timestamp.body` over bytes |
| `Charges.cs` | The charges in memory, behind one lock: created, repeated, another amount, refused; whether the event is on its way |
| `DeliveryMode.cs` | The modes and the one in use |
| `EventDelivery.cs` | Confirms, sends, waits, repeats, holds |
| `Simulator.cs` | Builds the two web servers, their addresses and answers; starts and stops both |

### Settings

| Setting | Default | Refused at the start |
|---|---|---|
| `Webhook:Url` | none | missing, or not an absolute `http` or `https` address |
| `Webhook:Secret` | none | not `whsec_` and 24 to 64 bytes in base64 |
| `Charges:Secret`, `Controls:Secret` | none | missing, or two of the three secrets equal |
| `Charges:Url`, `Controls:Url` | `http://+:8080`, `http://+:8081` | – |
| `Webhook:ConfirmAfterSeconds` | 2 | negative |
| `Webhook:TimeoutSeconds` | 10 | zero or less |
| `Webhook:FirstRetrySeconds` | 5 | zero or less |
| `Webhook:Attempts` | 8 | less than 1 |

The message names the setting and never its value.

### What it answers

Every answer is JSON with `"simulated": true`; a refusal adds `"error"` with one sentence. The secret is asked for before the address and the body are looked at, and is compared in constant time.

| Request | Answer |
|---|---|
| `PUT /charges/{rentalId}`, first | 201; the event leaves after `ConfirmAfterSeconds` |
| The same amount again | 200; when the event is not on its way, it is sent again with the same id and body |
| Another amount | 409, nothing changed |
| Mode `refuse`, and no charge for the rental | 422, and 422 for that rental from then on, also after the mode changed. A charge already accepted is not touched |
| Body that is not JSON, amount missing, not whole or below 1, currency other than `BRL` | 400, nothing stored |
| Body over 4 KB | 413 |
| No secret, or the one of another use | 401 |
| Another address or method | 404, 405 |
| `GET /mode`, `PUT /mode` with `{ "mode": "twice" }`, on the controls | 200 with the mode in use; an unknown mode is 400 and changes nothing |

A final amount is never zero: a return charges at least one day (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs:112`).

### Modes

The mode is read at each attempt, so a delivery that is being refused becomes good when the mode goes back to `normal`.

| Mode | Delivery |
|---|---|
| `normal` | As the record |
| `refuse` | No event: the charge is refused with 422 |
| `twice` | After the event is acknowledged it is sent once more, with the same id. That second copy is not repeated when it fails |
| `outOfOrder` | The event of a charge is held until the first attempt for the next charge has ended. With no other charge it goes alone after 60 s, with a Warning |
| `invalidSignature` | Signed with a random secret |
| `oldEvent` | Signed with the right secret and a time one hour before |

With one kind of event and one event for each rental, "out of order" can only be between two rentals.

### Sending

- Each event is a task of its own, so one that fails does not hold another.
- Anything but a 2xx is repeated: a redirect (not followed), a refused connection, no answer in time.
- `Retry-After`, in seconds or as a date, makes the wait longer and never shorter, up to one hour. The limit is a choice of this plan: with no limit, a wrong value would keep the event "on its way" for ever, and the hourly request of the platform would send nothing.
- The body is made once, as bytes, and those bytes are signed and sent.
- Whatever way a delivery ends, the charge stops being "on its way" (`finally`).
- The log has the id of the rental, the id of the event, the attempt and the status. Never a secret, a signature or the body.

### Compose

Service `payment-simulator`, container `motorcycle_rental_payment_simulator`, target `payment-simulator`, in `motorcycle_rental_network` only. It waits for nothing.

`Webhook__Url` is `http://api:8080/api/webhooks/payments`. **That address does not exist until #68**, which confirms or changes it in the same line. Until #320 nobody asks for a charge, so nothing is sent.

The image is published in a stage of its own (`FROM build AS payment-simulator-build`), so a build of the API or of the worker does not compile it. `final` stays the last stage.

`init-env.sh` gains `PAYMENT_CHARGE_SECRET` and `PAYMENT_CONTROL_SECRET`, made as the other passwords, and `PAYMENT_WEBHOOK_SECRET`, which is `whsec_` and 24 random bytes in base64 (24 bytes need no `=` at the end). **A stack that exists has to run `init-env.sh` once more**: until then every Compose command of the folder stops with the message that says so, as in #27.

## Failures

"Client" is who made the request. F6, F16, F18 and F20 are the ones of the record.

| # | Mechanism | What happens | What the client receives | What is stored | Test |
|---|---|---|---|---|---|
| S1 | Lock of the charges | Many equal requests for one rental at the same moment | One 201, 200 to the others. The lock covers memory only and no wait, so nobody queues behind a delivery | One charge, one event | 4 |
| S2 | The same | Two amounts for one rental at the same moment | 201 to one, 409 to the other | The first amount | 4 |
| S3 | Request of a charge (F6) | The answer is lost and the platform asks again | 200 | One charge; no second event while the first is on its way | 3, 10 |
| S4 | The same | The 422 is lost, the mode goes back to `normal`, the platform asks again | 422 | Refused | 5 |
| S5 | Memory | The simulator stops with an event waiting, and starts again | The platform asks again: 201 | A new charge with the same id of the event | 12 |
| S6 | Attempt | The receiver answers an error or a redirect, or is down | The receiver gets the event again after 5, 10, 20, 40, 80, 160 and 320 s | On its way | 7, 18 |
| S7 | Limit of 10 s | The receiver does not answer in time | It gets the event again, with the same id | On its way | 19 |
| S8 | The same (F16) | The receiver did the work and its answer was lost | The same id again; it answers 204 and the sender stops | Delivered | 19 |
| S9 | Retry (F18) | The 8 attempts end | Nothing more; a Warning in the log. The next request of the platform gets 200 and the event comes again | Not on its way | 7, 10 |
| S10 | `Retry-After` (F20) | 429 with 30 s; with 1 s; with a date; with ten years | The next attempt after 30 s; 5 s; that date; one hour | On its way | 9 |
| S11 | Delivery | Something nobody expected fails inside it | Nothing; an Error in the log. The next request sends the event | Not on its way | 11 |
| S12 | Hold of `outOfOrder` | No other charge comes | The event alone, 60 s later | Delivered | 14 |
| S13 | The same | The charge that would free it is itself refused by the receiver | The held event leaves after that first attempt, whatever its answer | Both on their own way | 20 |
| S14 | Mode | The answer of `PUT /mode` is lost, and it is repeated | 200, the same mode | One mode | 21 |
| S15 | Two servers | The second port is taken | The program ends with an error, and the first port stops answering | Nothing | 22 |
| S16 | Stop | It is told to stop while an event waits minutes for its next attempt | It ends in seconds and does not wait for the attempt | Lost; see S5 | 22 |

## Test plan (TDD)

In the integration tests the receiver of the test and the simulator listen on port 0 of `127.0.0.1`. Time is a `TimeProvider`: in the unit tests a clock that ends each wait at once, records it and moves its own time on. It is written inside the test file, because `Support/` is being changed by #29. The limit of 10 s is real time, and a test gives it a short value.

Secrets are made when the test runs: a constant that starts with `whsec_` could be refused by the scanner of the pull request.

### Unit, in `MotorcycleRental/tests/MotorcycleRental.UnitTests/PaymentSimulator/`

| Order | Class and test | Proves |
|---|---|---|
| 1 | `WebhookSignatureTests.The_signature_is_the_one_another_program_computes` | The value computed once by `openssl` or Node for a known id, time and body, with the key of bytes 0 to 23 built in the test |
| 2 | `SimulatorSettingsTests.A_wrong_setting_stops_the_start_and_its_value_is_not_told` (each row of the table) and `The_waits_and_the_limits_are_the_ones_of_the_record` | Settings |
| 3 | `ChargesTests.The_same_charge_again_is_the_same_charge` and `Another_amount_for_the_same_rental_is_refused_and_the_first_is_kept` | 200, 409 |
| 4 | `ChargesTests.One_charge_asked_many_times_at_the_same_moment_is_created_once` and `Two_amounts_at_the_same_moment_keep_one` | S1, S2 |
| 5 | `ChargesTests.A_refused_charge_stays_refused_after_the_mode_changed` and `A_charge_already_accepted_is_not_refused_by_the_mode` | 422, S4 |
| 6 | `EventDeliveryTests.An_accepted_charge_is_told_by_one_signed_event` | Address, three headers, the exact body, an id with no full stop, a signature that verifies over the bytes received; one request after a 2xx |
| 7 | `EventDeliveryTests.An_event_that_is_not_acknowledged_is_sent_again_waiting_longer_each_time_and_then_stops` (400, 500, 302, no connection) and `It_stops_when_the_event_is_acknowledged` | The seven waits exactly, 8 attempts, the Warning; FT-111 |
| 8 | `EventDeliveryTests.Each_attempt_is_signed_with_its_own_time_and_keeps_its_id_and_body` | Time of the attempt |
| 9 | `EventDeliveryTests.Retry_After_makes_the_wait_longer_and_never_shorter` | S10 |
| 10 | `EventDeliveryTests.Asked_again_the_event_is_sent_only_when_it_is_not_on_its_way` (waiting to confirm, between attempts, after the 8, after it was acknowledged) | S3, S9 |
| 11 | `EventDeliveryTests.A_failure_nobody_expected_does_not_keep_the_event_on_its_way` | S11 |
| 12 | `EventDeliveryTests.After_a_restart_the_same_charge_has_the_same_event_id` | S5 |
| 13 | `EventDeliveryTests.Each_mode_makes_the_delivery_it_names` (`twice`, `invalidSignature`, `oldEvent`), `The_second_copy_is_not_repeated` and `Back_to_normal_the_next_attempt_is_good` | Modes |
| 14 | `EventDeliveryTests.A_held_event_with_no_other_goes_alone_after_a_minute` | S12 |
| 15 | `SimulatorAnswerTests.An_error_nobody_expected_also_says_it_is_simulated` | 500, over a `DefaultHttpContext` |
| 16 | `ArchitectureTests.The_payment_simulator_and_the_platform_do_not_know_each_other`, and a row in the test of the cycles | Principle 9 of ADR 0005; seen failing with a reference added on purpose |

### Integration, in `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/PaymentSimulatorTests.cs`

Real web servers, no container and no collection, as `FixedPortTests`.

| Order | Test | Proves |
|---|---|---|
| 17 | `A_charge_request_results_in_a_signed_webhook_at_the_configured_address`; `Every_answer_says_it_is_simulated` (200, 201, 400, 401, 404, 405, 409, 413, 422); `The_secret_of_another_use_is_refused_and_nothing_is_stored`; `The_controls_are_not_at_the_address_of_the_charges`, also with the `Host` of the other, and the reverse | Criteria 1 and 4; TM-50 |
| 18 | `A_receiver_that_fails_gets_the_event_again_until_it_acknowledges`, first with an error and then with nobody listening; `A_charge_whose_event_keeps_failing_does_not_hold_the_event_of_another` | Criterion 2, S6, FT-111 |
| 19 | `A_receiver_that_takes_too_long_or_whose_answer_is_lost_gets_the_same_event_again` | S7, S8, FT-111 |
| 20 | `Out_of_order_the_event_of_the_second_charge_arrives_first`, also when that one is refused | S13 |
| 21 | `The_mode_is_read_and_changed_and_an_unknown_one_changes_nothing` | S14 |
| 22 | `Stopping_does_not_wait_for_the_next_attempt`; `With_a_port_taken_nothing_stays_running` | S15, S16 |

`FixedPortTests` accepts a listener only in `Support/RealWebServer.cs`, so the receiver of the test is started by a new method there. That file is in `Support/`: before editing it, look at whether #29 changed it. The simulator gets its address by its settings.

Each status and each mode is seen failing by a deliberate change (evidence `02-red.txt`).

## Files

### Code and stack

| File | Change |
|---|---|
| The eight files of the program | new |
| `MotorcycleRental/MotorcycleRental.sln` | the project |
| `MotorcycleRental/Dockerfile` | stages `payment-simulator-build` and `payment-simulator`, the comment at the top |
| `MotorcycleRental/docker-compose.yml` | the service |
| `MotorcycleRental/init-env.sh`, `MotorcycleRental/.env.example` | three secrets |
| `MotorcycleRental/smoke-test.sh` | starts it; not root; 401 with no secret; 201 and `simulated` with it; 404 for `/mode` at the charges; **fails when it shares a network with `client-agent`**, read from the resolved configuration; its log on failure |
| The two test projects | reference in both `.csproj`; the new tests; `ArchitectureTests.cs`; `Support/RealWebServer.cs` |

### Pages

| Page | Change |
|---|---|
| `README.md` (Portuguese) | A section "Simulador de pagamento" that says no real money moves: addresses, how to ask for a charge, modes, settings, what a restart loses. Rows of Docker and Compose, the tree, the paragraph of `init-env.sh`, the smoke test |
| `CLAUDE.md` | Six projects, the state, the rows of the tests and of the passwords, one pattern |
| `docs/adr/0005-architecture-principles.md` | Principle 9 |
| `docs/adr/0012-payment-events-and-live-updates.md` | "Nothing of this record is built yet" becomes "the simulator is built (#67)", with a link to D218. No decision changes |
| `docs/architecture.md` | Drawing, parts, services (10), six projects, "decided, not built", no `planned (#67)` left. The addresses of the simulator go in the text of section 2: in the table of section 5 the script would compare them with the API |
| `docs/architecture-review.md` | Section 1, the sixth project |
| `docs/system-use-cases.md` | SUC-16 and SUC-17: no `planned (#67)`; the precondition of SUC-17 waits for #320 |
| `docs/functional-test-cases.md` | FT-111 automated, with its tests in section 8; #67 leaves FT-105 and FT-108, which stay planned; the row of #67 leaves section 9; the counts |
| `docs/threat-model.md` | TM-50 treated, with its tests; TB-8, the asset, the actor and the drawing; sections 7 and 9; the counts |
| `docs/process.md` | Line of the actors |
| `docs/ui-test-cases.md`, `docs/prototype/README.md` | "All of it is planned (#67 to #70, #320)" becomes "#68 to #70, #320" |
| `docs/guide/testing.md` | The hurdle of the `.env`, and what else cost time |
| `docs/milestones.md` | D216 to D219 |
| `docs/milestone-2/roadmap-andamento.md` | T69; PA-107, the charges in memory (D218) |
| `docs/roadmap.html`, `docs/roadmap.md` | #67 closed |
| `docs/milestone-2/028-api-authorization/evidence/local-copy.sh` | The ports 8090 and 8091 and the image `i28-payment-simulator`, or its `remove` ends with an error |

FT-105 and FT-108 are met here only in the part of the provider: the charge is accepted, and the signed event is sent.

No risk is added to the register: RK-14 is about the receiver and stays with #68. RK-62 stays free.

### Not touched

- `.github/` and `infra/`: the pipeline runs the two test projects and the smoke test by name, and their jobs do not change, so `.github/rulesets/main.json` does not either.
- The API, the worker, the domain, the migrations and the model snapshot, and every file #29 is changing, except pages of record and, perhaps, `Support/RealWebServer.cs`.
- `docs/issues/004-dotnet10/run.sh`: the change does not call for the characterization, because no answer, row or schema of the platform changes.

## Check on the local Compose stack

Evidence in `docs/milestone-2/067-payment-simulator/evidence/`. `receiver.mjs` (Node, `node:22-slim`, an image the repository already uses) verifies the signature by itself, answers what it is told and prints one line for each delivery, with no secret. `receiver.yml` adds it to the Compose file and points `Webhook__Url` to it. The project is `i67` and starts only the simulator and the receiver, so the stack of the machine is not stopped.

| # | Check | Expected | File |
|---|---|---|---|
| C1 | The suite, with the output of each red | Green | `01-suite.txt`, `02-red.txt` |
| C2 | `init-env.sh` with no file, twice, and over a file with the seven names of today | Ten names; the same file; the seven lines unchanged; the form of the secret of the events. No value printed | `03-init-env.txt` |
| C3 | A charge | 201; one delivery, good signature | `04-stack.txt` |
| C4 | The receiver answers 500 twice and then 204 | Three deliveries with growing waits and one id, then none | `04-stack.txt` |
| C5 | Each mode | The delivery it names; 422 with no delivery | `04-stack.txt` |
| C6 | Restart, and the same charge again | 201; the same id | `04-stack.txt` |
| C7 | From the container of `client-agent`: the name and both ports, directly and through the proxy | Not reached. From another container of the main network it answers 401, so the check can fail | `05-sandbox.txt` |
| C8 | `smoke-test.sh` (locally only when the stack of the machine may be stopped; the pipeline runs it always), and once with the simulator put in `client_agent_sandbox` on purpose | Passes; fails | `06-smoke.txt` |
| C9 | `check-ports.sh` | Two ports more, all on the loopback address | `06-smoke.txt` |
| C10 | `check-artifacts`, `check-references`, `check-roadmap`, `check-plan`, and the scripts of #84, #85, #86, #87 and #88 | 0 differences | `07-checkers.txt` |
| C11 | The machine path and the three secrets searched in the evidence | Nothing found | the pull request |

There is no public URL to check until Milestone 5.

## Not confirmed

Library, framework or tool; the coder proves each at the step named, or asks a researcher:

1. A `Program` declared inside a namespace is not made public in the global namespace by ASP.NET Core 10 (first build of the integration tests).
2. `WebApplication.Urls` wins over `ASPNETCORE_HTTP_PORTS`, which the base image sets to 8080, in both servers (C3).
3. Two `WebApplication` in one process both hear the signal to stop, and the program ends once (C6).
4. `HttpClient.Timeout` with `ResponseHeadersRead` covers the wait for the headers (test 19).
5. Kestrel gives a body over the limit as an exception with status 413 when it is read (test 17).
6. BuildKit skips the stage of the simulator when another target is built, also in `docker build` of the deploy.
7. Compose reads `+` and `/` in an unquoted value of `.env` as they are (C3).
8. The scanner of the pull request finds nothing in `init-env.sh` and in the tests (the gate of the pull request).
