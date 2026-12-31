# Plan of #68: receive the payment events, checked and applied once

Approach: bdd+tdd

The contract (headers, body, signature, answers, failures F1 to F29) is decided in [ADR 0012](../../adr/0012-payment-events-and-live-updates.md) and is not repeated or reopened here. This page says how it is built, what each request receives, and how it is proved.

What exists: the payment row of each return and the worker that asks for the charge (#320), and the simulator that sends the signed events to `http://api:8080/api/webhooks/payments` (#67), where the API has nothing yet.

## Practice

**A signed webhook with an idempotent receiver**, planned with scenarios (BDD) and built test first (TDD). "Idempotent" means that the same event received twice has the effect of one. It is the first use of an incoming webhook here, so `result.md` says how it worked.

Decisions taken by the recommended option, under the owner's standing instruction:

| # | Decision | Why |
|---|---|---|
| D254 | The event is applied by **one conditional statement**: `UPDATE "Payments"` to `Paid`, with the id of the event and the time, where the rental and the amount are the ones of the event and the state is not `Paid` yet. The number of changed rows is the answer; zero is followed by one read that says why | The state and the id are one statement, so there is no half way. The second of two simultaneous events waits for the row and then changes nothing. It is the family of [ADR 0006](../../adr/0006-concurrency.md): the database keeps the rule, not a check in the service. The worker already writes this row in the same way (`PaymentRepository`) |
| D255 | The state of the payment is one field, `paymentStatus`, of the rental the API already answers: `Waiting`, `Paid`, `Refused`, or null when there is no payment (active, or returned before #320) | The screen of the return and the list have what they need with no new address and no new rule of access: who may read the rental reads its payment |
| D256 | With **no secret of the events configured**, the API starts, writes one Warning, and does not open the address | Scripts and the published template have no provider. No setting accepts an event unchecked. The owner may prefer the other option: see PA-130 below |

Other choices:

- **The endpoint is a minimal one** (`app.MapPost`), not a controller. The controllers read and validate the body before the action runs, and here the signature comes before the body is believed. It is `AllowAnonymous`: the signature is what says who calls. It stays inside the limits of requests and of size.
- **It is not in the document of the API.** Its client is the provider and its contract is ADR 0012. The README tells of the address and of its settings.
- **The time of the payment stored is when the platform recorded it**, not the one of the body.
- **The write is not cancelled when the provider leaves.** It ends, and the next attempt finds it paid.
- **An event of a payment already `Paid` whose amount is another** is an Error in the log too: the amount is compared first. The answer is 204 and nothing changes.
- **A currency that is not `BRL`** is treated as another amount.

## Alternatives considered

| Subject | Left | Why |
|---|---|---|
| Applying once | Row version, read, change and `CommitAsync` | The worker writes the same row, so a good event could conflict with it and need a loop of ours to try again |
| | A table of processed events | One more table and a transaction of two writes, for one event for each rental. Useful when there are several kinds of event |
| | A unique index on the event id | "Paid" is final for each rental, which already guards. If an id were reused for another rental, the index would leave as waiting a rental that the provider signed as paid |
| | Lock the row (`FOR UPDATE`), then decide | Two trips and an open transaction for what one statement does |
| Where the state is read | `GET /api/rentals/{id}/payment` | One more address, and the list would need a request for each rental |
| | A second query inside the same request | One more trip to the database; the navigation brings it in the read that exists |
| No secret configured | The API does not start | Every script that starts the API, and `infra/api.json`, would need a secret that nobody uses there |
| | The address answers 500 or 503 | A new refusal that ADR 0012 does not have |
| Endpoint | A controller that reads the raw body | The filters and formatters would have to be turned off for one action |

## Behaviour (BDD)

"Refused as not valid" means 400, "The event was refused: its signature or its time is not valid". "Waiting" is a rental returned and not paid. R1 is a rental of driver D1, returned, with 210.00 due. In every scenario the event is signed with the secret of the platform and the time of now, unless it says otherwise.

### The event is good

**S1. A valid event marks the rental as paid** (criterion 1, FT-108)
- Given R1 waiting
- When the provider sends the event that says R1 was paid
- Then it is answered 204 with no body; the payment is `Paid`, with the id of the event and the time
- And D1 reads R1, and the list of their rentals, with `paymentStatus` `Paid`; the rental is still `Completed`

**S2. A payment that was refused is paid by a good event**
- Given R1 whose charge was `Refused`
- When a good event arrives
- Then 204, and it is `Paid`

**S3. The same event twice, in sequence** (criterion 2, FT-109)
- Given R1 paid by the event
- When the same event arrives again, inside the tolerance (F13), also signed again with another time
- Then 204, and the row is the same in every column

**S4. The same event many times at the same moment** (criterion 2, FT-109, F14)
- Given R1 waiting, in the real database
- When 12 deliveries of one event arrive together
- Then all 12 are answered 204, never 409 or 500, and exactly one changed the row

**S5. Another event of a rental already paid** (FT-110)
- Given R1 paid by event A
- When event B says that R1 was paid
- Then 204, and the row still has the id and the time of A

**S6. A kind of event that is not known**
- When a signed event of another kind arrives, whatever its `data` is
- Then 204, nothing is stored, and the log has no Error

### The event is not believed

**S7. The signature is not valid** (criterion 3, FT-112, F11)
- Given R1 waiting
- When an event arrives signed with another secret; with one byte of the body, the id or the time changed after signing; with no signature; with a signature that is not base64 or not `v1`; with no id, or an id that has a full stop
- Then each is refused as not valid, R1 is still waiting, and the log says that it was the signature, with no secret and no body

**S8. The event is out of the tolerance** (criterion 3, FT-113, F12)
- Given R1 waiting
- When a well signed event has a time 301 seconds before the clock of the API; 301 after; no time; or a time that is no number, or too large for a date
- Then each is refused as not valid (never 500), R1 is still waiting, and the log says that it was the time
- But exactly 300 seconds, before or after, is accepted

**S9. An honest sender recovers**
- Given an event refused by its time or by its signature
- When the provider sends it again, well signed and with the time of now
- Then 204, and R1 is paid

**S10. More than one signature**
- When the header has several signatures and one of them is good
- Then the event is accepted

### The event is believed and nothing can be done with it

**S11. No rental matches** (criterion 4, FT-114)
- Given no payment for the rental of the event: an unknown id, an active rental, or one returned before #320
- When the signed event arrives
- Then 204, nothing is stored, a Warning tells the id of the rental, and the provider sends nothing more

**S12. The amount is another** (new case FT-121, new flow SUC-17 E4)
- Given R1 waiting for 21000 cents
- When a signed event says 20999, or another currency
- Then 204, R1 is still waiting, and the log has an Error with the two amounts
- And the worker goes on asking for the charge each hour, as when no confirmation comes

**S13. The body cannot be read**
- When the signature is good and the body is not JSON, or a field of a confirmation is missing or of another type
- Then 204, nothing is stored, and the log has an Error with the id of the event and without the body

### Reading the state

**S14. The rental tells its payment** (FT-107)
- Given a return just made, whose confirmation never arrives
- Then the answer of the return, the rental and the list have `paymentStatus` `Waiting`, and it stays so
- And the worker asks for the same charge again at its interval, with one charge at the provider
- But an active rental, a rental just created and one returned before #320 have null
- And D3 asking for R1 is answered 404, as today

### When something fails

| # | Mechanism and failure | What the provider receives | What is stored |
|---|---|---|---|
| S15 | The statement: the database is out (F15) | 500, "An error occurred while processing your request"; it sends again, and with the database back receives 204 | Nothing; then `Paid`, once |
| S16 | The statement: it was done and its answer was lost, or the provider left before reading ours (F16) | 500, or no answer; the next attempt receives 204 | `Paid` once, with the first id and time |
| S17 | The lock of the row: another transaction holds it and ends (F17) | It waits, and then 204 | `Paid` once, whether the other was committed or undone. If the other had paid it, nothing more |
| S18 | The lock of the row: it is never released | When the command reaches its time limit, 500. The provider has probably left (10 s) and sends again; after the release, 204 | Nothing until then; then `Paid` once |
| S19 | The lock of the row: something else needs it while the event has it | The worker waits for one short statement and then changes nothing, because it writes only what is `Waiting`. The return, the reading and events of other rentals do not wait | `Paid` |
| S20 | The event arrives before the worker recorded that the charge was accepted (F10) | 204. The late record of the worker, accepted, refused or failed, changes nothing | `Paid`, and it is not asked for again |
| S21 | The limit of requests (F20) | 429 with `Retry-After`; sent again after it, 204 | Nothing in the refused one |
| S22 | The limit of size: the body is over it | 413, "The request body is too large" | Nothing |
| S23 | The body is cut: the sender leaves in the middle | Nobody is there to answer; the next attempt is served | Nothing |
| S24 | The secret or the tolerance is wrong at the start: a secret with no `whsec_`, not base64 or not 24 to 64 bytes; a tolerance of zero, negative, over one hour or no number | The API does not start, and says the name of the setting and never the value of the secret | Nothing |
| S25 | No secret is configured (D256) | What the API answers at an address that does not exist: 401 with no token. The provider sends again | Nothing; one Warning at the start says that no event will be received |

There is no retry, queue or cache of ours here: the sender repeats, and F18 (all its attempts end) is covered by the hourly request of #320.

## Test plan (TDD)

One test at a time, red first. Unit tests in `MotorcycleRental.UnitTests`, integration tests against the real PostgreSQL in `MotorcycleRental.IntegrationTests`. A test that would be green at birth is shown failing by changing the rule on purpose. No package is added.

### Step 1. The signature and the time

Files: `Application/Payments/WebhookVerifier.cs` (new, no type of ASP.NET, receives `TimeProvider`), `Application/Payments/WebhookSettings.cs` (new; a class and not a record, as `PaymentSettings`, so that the secret is in no text).

Unit, `WebhookVerifierTests`:
1. `An_event_signed_with_the_secret_and_the_time_of_now_is_accepted`, with one fixed vector computed outside the code, so that both sides cannot be wrong together. The secret of the vector is assembled at run time: a written one is refused by the scanner of the gate.
2. `A_change_in_the_body_the_id_or_the_time_is_refused_by_its_signature` (S7)
3. `A_missing_or_malformed_header_is_refused_and_does_not_throw` (S7, S8), with a time of 30 digits
4. `The_tolerance_is_inclusive_on_both_sides` (299, 300, 301; S8)
5. `One_good_signature_among_several_is_enough` (S10)

The signature is checked before the time. The time is signed as the text received, and compared in whole seconds as numbers, never turned into a date, which could throw. The comparison is `CryptographicOperations.FixedTimeEquals`.

### Step 2. The settings

Files: `Infrastructure/Payments/WebhookSetting.cs` (new, beside `PaymentSetting.cs`), `Infrastructure/DependencyInjection.cs`.

| Setting (API) | Default | Refused at the start |
|---|---|---|
| `Payments:Webhook:Secret` | none: the address is closed | not `whsec_` and 24 to 64 bytes in base64 |
| `Payments:Webhook:ToleranceSeconds` | 300 | not a whole number from 1 to 3600 |

Unit, `WebhookSettingTests`: `A_wrong_secret_stops_the_start_and_is_not_told`, `A_tolerance_that_would_turn_the_check_off_stops_the_start`, `With_no_secret_there_is_no_receiver` (S24, S25).

### Step 3. The row, and the statement that pays

Files: `Domain/Enums/PaymentStatus.cs` (`Paid`), `Domain/Entities/Payment.cs` (`EventId`, `ConfirmedAt`), `Domain/Interfaces/IPaymentRepository.cs` and `Infrastructure/Repositories/PaymentRepository.cs` (`ConfirmAsync(rentalId, amountInCents, eventId, confirmedAt)`, which answers paid now, already paid, another amount or no payment), `PaymentConfiguration.cs`, the migration `PaymentConfirmation`, `UnitTests/Support/Fakes.cs`.

**Migration:** two columns of `Payments`, both null: `EventId` (text, with no limit, so that a long id is never a 500) and `ConfirmedAt` (time). The state is already text of 20, where `Paid` fits.

**Old rows after it:** nothing is rewritten. `Waiting` and `Refused` read as before, with both columns null. A waiting one is paid by the event that its next hourly request brings. A rental returned before #320 has no row and reads null. The previous version of the code runs against the new table while no row is `Paid`; it cannot read one that is, so going back after an event needs those rows changed by hand. `result.md` says so.

Integration:
1. `PaymentConfirmationTests.A_payment_that_waits_or_was_refused_becomes_paid_with_its_event_and_time`
2. `PaymentConfirmationTests.A_paid_payment_keeps_its_first_event`
3. `PaymentConfirmationTests.Another_amount_or_an_unknown_rental_changes_nothing_and_says_which`
4. `PaymentConfirmationTests.What_the_worker_records_after_the_confirmation_changes_nothing`: accepted, refused, failed, and no new claim (S20)
5. `PaymentConfirmationTests.The_confirmation_is_one_trip_to_the_database`, with `DatabaseTrips`
6. `PaymentConfirmationMigrationTests.Payments_stored_before_it_are_read_as_before_and_can_be_paid`, in a database of its own, as `LicencePhotoMigrationTests`

### Step 4. The event reaches the row

Files: `Application/Payments/PaymentEventReceiver.cs` (new: verify, read, confirm, log), `Application/Payments/PaymentEvent.cs` (new: reads the JSON and answers null when it cannot; the kind is read before `data`), `Api/Webhooks/PaymentWebhookEndpoint.cs` (new: `Path`, raw bytes and three headers in; 204 or `ErrorAnswer.Of(400, ...)` out), `Api/Program.cs` (mapped only with a secret; the Warning without one).

Values of the request go to the log through `LogValue`. The support gets `Support/SignedEvents.cs` (signs with the secret of the fixture and a given time, written from ADR 0012 and not with the code of the product), and `ApiFixture` a secret made at each run, in its host and in `NewHost`.

Unit, `PaymentEventReceiverTests`, one test for each outcome and its log level: S6, S11, S12, S13, and "refused: says signature or time, and neither secret nor body".

Integration, `PaymentWebhookTests`:
1. `A_signed_event_marks_the_rental_as_paid` (S1; first the state in the table, the reading comes in step 5)
2. `A_refused_payment_is_paid_by_a_good_event` (S2)
3. `The_same_event_again_changes_nothing` (S3)
4. `One_event_delivered_many_times_at_the_same_moment_is_applied_once_and_all_are_acknowledged` (S4, with `Together`)
5. `Another_event_of_a_paid_rental_changes_nothing` (S5)
6. `An_event_that_is_not_well_signed_is_refused_and_changes_nothing` (S7)
7. `An_event_out_of_the_tolerance_is_refused_and_changes_nothing` (S8), and the same event signed again is accepted (S9)
8. `An_event_of_no_payment_is_acknowledged_and_changes_nothing` (S11: unknown, active, returned with no payment)
9. `An_event_of_another_amount_is_acknowledged_and_the_rental_still_waits` (S12)
10. `A_body_that_cannot_be_read_is_acknowledged` (S13), also with a content type that is not JSON

Lists that a new endpoint enters: `AuthorizationMatrixTests` (`POST /api/webhooks/payments`, 400 for nobody, driver and administrator: a token gives nothing here), and `EveryEndpointTests`, which finds it by itself.

### Step 5. The rental tells its payment

Files: `Domain/Entities/Rental.cs` (`Payment`, a navigation), `PaymentConfiguration.cs` (`WithOne`), `RentalRepository.cs` (included in `GetByIdAsync` and in the page of the driver), `RentalResponse.cs` with its description, `RentalMappingExtensions.cs`.

Integration, `RentalPaymentStatusTests`:
1. `A_returned_rental_is_waiting_in_the_answer_of_the_return_in_the_rental_and_in_the_list` (S14)
2. `A_rental_paid_or_refused_says_so_to_its_driver_and_to_the_administrator` (S1, S2)
3. `A_rental_with_no_payment_says_nothing_of_it` (S14)

Tests that change on purpose: the list of trips of the return in `ReturnPaymentStoredTests` (the first read also names `Payments`; still three trips), and the fields of the rental in `ApiDocumentTests`. `CrossDriverTests` stays as it is and has to stay green.

An answer of a return kept under an `Idempotency-Key` is replayed as it was for 24 hours, so it may say `Waiting` for a rental already paid, or lack the field if kept before this version. The screen reads the rental, as ADR 0012 asks.

### Step 6. The failures

Integration, `PaymentWebhookFailureTests`:
1. `With_the_database_out_the_event_is_answered_500_and_paid_when_it_is_sent_again` (S15, `DatabaseDoor`)
2. `A_confirmation_whose_answer_was_lost_is_acknowledged_when_repeated` (S16, an interceptor that fails after the command)
3. `An_event_waits_for_the_transaction_that_holds_the_payment`, committed and undone (S17, `HeldTransaction`)
4. `A_payment_never_released_ends_in_500_and_is_paid_after_the_release` (S18, a host with `Command Timeout=1`)
5. `While_one_payment_is_held_another_rental_is_paid_and_both_are_read` (S19)
6. `Over_the_limit_of_requests_the_event_is_told_when_to_come_back` and `An_event_over_the_limit_of_size_is_answered_413` (S21, S22)
7. `A_body_cut_in_the_middle_changes_nothing_and_the_next_attempt_is_served` (S23, on the real web server)
8. `With_no_secret_the_address_does_not_exist` (S25)

Integration, `PaymentWebhookWithSimulatorTests`: the real simulator against the API on the real web server, both with the clock of the system. `RunningSimulator` receives the address to send to and shares its secret of the events.
1. `A_charge_is_confirmed_by_the_simulator_and_the_rental_is_paid`
2. `The_simulator_delivering_twice_or_out_of_order_pays_once`
3. `The_simulator_with_a_bad_signature_or_an_old_event_pays_nothing_until_it_is_honest_again`
4. `A_confirmation_that_never_arrives_leaves_the_rental_waiting_and_the_charge_is_asked_for_again` (FT-107)

### Step 7. Compose and the smoke test

- `MotorcycleRental/docker-compose.yml`: the service `api` receives `Payments__Webhook__Secret` from `PAYMENT_WEBHOOK_SECRET`, with the same message when it is missing; the comment that says the API has nothing at that address goes away. `init-env.sh` already writes the secret and does not change.
- `MotorcycleRental/smoke-test.sh`: the charge of an unknown rental that it already asks for must be acknowledged at the first attempt, which proves that both services have the same secret; and an event with no signature is answered 400. It is seen failing with two different secrets.

### How each criterion is proved on the local stack

Script `docs/milestone-2/068-payment-webhooks/evidence/stack.sh`, from the one of #320, output in `stack.txt`.

- A disposable Compose project of its own, `i68`: its own container names, ports and volumes, from an archive of the commit, with its own `.env` made by `init-env.sh` in its temporary folder. The `.env` of the owner is not read.
- It removes, at its end and also when it fails, only what the project `i68` created. It never prunes, and never stops another container; it lists the other containers and volumes before and after, and the lists must be equal.
- Short waits, all by settings: confirmation after 0 s, first retry after 1 s, the worker asking again after 5 s. The checks take about a minute once the stack is up; the build of the images is apart.
- No secret on a command line or in the output; before it is committed, the evidence is searched for paths of the machine.

| Criterion | Check |
|---|---|
| 1. A valid event marks the rental as paid once | A driver returns a rental; within seconds `GET /api/rentals/{id}`, as that driver, says `Paid`; the table has one id and one time |
| 2. The same event twice changes it once, both acknowledged | Mode `twice`: the log of the simulator has two answers 204, and the row does not change after the first. Then two signed deliveries sent at the same moment by a small Node script: 204 and 204, one change |
| 3. Invalid signature or old: rejected, nothing changes | Modes `invalidSignature` and `oldEvent`: 400 in the log of the simulator and the rental still `Waiting`; back to `normal`, the same rental becomes `Paid` |
| 4. An unknown rental does not make the sender retry for ever | A charge asked by hand for a rental that does not exist: `attempt 1: 204`, and no second attempt after more than the first retry |
| 5. Verified on the stack, with the duplicate switch | The four above; and `smoke-test.sh` in a run of its own |

Also there: an event of another amount leaves the rental waiting, and the logs of the services have neither the secret nor a body.

The unit and the integration suites do not share a build output when the solution is built first and both run with `--no-build`, so they run at the same time in one call.

### Record pages of the same pull request

| Page | What changes |
|---|---|
| `docs/adr/0012-payment-events-and-live-updates.md` | Only the paragraph of what is built: the event is received (#68), D254 to D256 |
| `docs/milestones.md` | D254, D255, D256 |
| `docs/requirements-specification.md` | FR-28 met, with its tests; the data requirement DR-05, if it names the state |
| `docs/system-use-cases.md` | SUC-16: endpoint `GET /api/rentals/{id}`, E1. SUC-17: its endpoint, "planned (#68)" removed, **E4 another amount**. The open choice of section 9 goes; the traceability tables and counts |
| `docs/functional-test-cases.md` | FT-107, FT-109, FT-110, FT-112 to FT-114 automated; FT-108 partly, the notice to the driver waits for #69; FT-105 waits for #69 and #70; **FT-121** for SUC-17 E4, automated; tests of section 8, row #68 of section 9, counts (121 cases) |
| `docs/collaborations.md` | COL-06 steps 2, 3 and 5 and COL-07 reads exist; row of the other amount cites SUC-17 E4; state `Paid`; the open choice of section 6 goes |
| `docs/test-plan.md` | The tests of payments, and the high risk RK-14 |
| `docs/risk-analysis.md` | RK-14 re-rated with its proof; **RK-74**: the two sides disagree on the secret or on the clock, every confirmation is refused, and the driver sees "waiting for payment" with nobody told. Mitigated by the smoke test and the Warning in the log |
| `docs/threat-model.md` | The boundary of the webhook exists; TM-48 and TM-49 treated, with their tests; RK-74; counts |
| `docs/process.md`, `docs/business-use-cases.md` | The confirmation of the payment exists; the model and the divergence table, where they draw it |
| `docs/architecture.md` | The endpoint, the two columns, the arrow from the simulator to the API |
| `docs/roadmap.md`, `docs/roadmap.html`, `docs/milestone-2/roadmap-andamento.md` | #68 closed; PA-130 and PA-131 |
| `README.md`, `MotorcycleRental/docs/Guia_API.md` | The address, the two settings, `paymentStatus` |
| `docs/guide/testing.md` | How to sign an event in a test, and to use the simulator against the API |
| `CLAUDE.md` | The state, the numbers of tests, one pattern: an event of somebody else is checked over its bytes and applied by one conditional statement |
| `docs/prototype/README.md`, `docs/prototype/states.js`, `docs/ui-test-cases.md` | Where they give #68 as open |

Checkers that have to learn something, each seen red before: `check-architecture.mjs` (#84) knows only `MapGet` of a state endpoint and the form `HasForeignKey("RentalId")`, and `WithOne` writes another; `check-use-cases.mjs` (#85) reads endpoints from controllers only. `deliberate-breaks.mjs` of #86 and #89 use #68 as an open issue and need another. `docs/milestone-1/162-migration-identity/local-transition-test.sh` counts the migrations: one more.

Not touched: `web/`, `.github/` and `infra/`.

### Order of the commits

One commit for each green step, 1 to 7, then the pages. The API opens the address only in step 4, when what is behind it is complete.

## Decisions for the owner

- **PA-130. What the API does with no secret of the events.** (a) It starts, warns once and keeps the address closed: recommended, and what this plan builds (D256). (b) It does not start: a forgotten secret is seen at once, and every script and the published template need one. It is the same question as PA-128, about the worker, which the owner confirmed on 2026-12-30 (it starts and warns). His answer did not name this one, so it stays open, on the same line.
- **PA-131. Charges accepted and never confirmed are in no number.** `/health/charges` counts what the provider has not accepted, or refused. With RK-74, every rental could wait and that address would look healthy. Recommended: leave it, because no issue asks for it, and look at it with the monitoring (#41 to #43).
- **The mechanism of "once"** (D254). The issue says to choose it with the owner. It was taken by the recommended option; the others are in "Alternatives considered".

## Not confirmed

About the database and the libraries, stated from knowledge and not read in the code. Each has a test above that would show it wrong:

- PostgreSQL, at its default isolation, checks the condition of an `UPDATE` again after waiting for the row, so the second event changes zero rows (S4, S17).
- `ExecuteUpdateAsync` with no open transaction is committed by itself, and an interceptor that throws after it leaves the change stored (S16).
- A command over its time limit reaches the error middleware as an exception answered 500, and the default limit is 30 s (S18).
- What Kestrel does with a body that stops half way, and after how long (S23).
- EF Core accepts `WithOne` over the unique index that exists without a change of the schema beyond the two columns; the generated migration is read before it is committed.
- A header with a NUL character is refused by the web server before it reaches the code; PostgreSQL would refuse it in a text column.
