# Result of #68: a payment is confirmed by the signed event of the provider, once

## What was done

- **The API** opens `POST /api/webhooks/payments`. It checks the signature over the bytes as they came, and the time, before it reads the body ([ADR 0012](../../adr/0012-payment-events-and-live-updates.md)).
- **The payment** becomes `Paid` by one statement of the database, with the id of the event and the time it was recorded (D254). A repeated event, two at the same moment, or another event of a paid rental change nothing and are acknowledged.
- **The rental** tells its payment in `paymentStatus`: `Waiting`, `Paid`, `Refused`, or null (D255).
- **With no secret configured** the API starts, warns, and the address does not exist (D256, PA-130).
- **The Compose file** gives the API the secret of the simulator, and the smoke test proves that the two are the same.

No real money moves: the provider is the simulator of #67.

## Acceptance criteria

The tests are in `MotorcycleRental/tests`; the run on the local stack is [stack.txt](evidence/stack.txt), made by [stack.sh](evidence/stack.sh).

| Criterion | State | Proof |
|---|---|---|
| 1. A valid event marks the rental as paid once | Met | `PaymentWebhookTests.A_signed_event_marks_the_rental_as_paid`, `PaymentWebhookWithSimulatorTests.A_charge_is_confirmed_by_the_simulator_and_the_rental_is_paid`; C1 |
| 2. The same event twice, in sequence or at the same moment, changes the rental once and both are acknowledged | Met | `PaymentWebhookTests.The_same_event_again_changes_nothing`, `PaymentWebhookTests.One_event_delivered_many_times_at_the_same_moment_is_applied_once_and_all_are_acknowledged`; C2 |
| 3. An event with an invalid signature, or older than the tolerance, is rejected and changes nothing | Met | `PaymentWebhookTests.An_event_that_is_not_well_signed_is_refused_and_changes_nothing`, `PaymentWebhookTests.An_event_out_of_the_tolerance_is_refused_and_changes_nothing`; C3 |
| 4. An event for an unknown rental does not make the sender retry forever | Met | `PaymentWebhookTests.An_event_of_no_payment_is_acknowledged_and_changes_nothing`; C4 |
| 5. Verified on the local stack with the simulator, with the switch of the duplicate | Met | C1 to C7, and the smoke test in the same copy |

The issue also names functional cases. FT-107, FT-109, FT-110 and FT-112 to FT-114 are automated, and so is the new FT-121. **FT-108 is met in part**: the rental is paid and says so, and the notice to the screen is of #69. **FT-105 is not met here**: it is about the screen that changes with no reload, of #69 and #70.

The whole suite: 794 unit and 820 integration tests before, 863 and 860 after, none failing ([suite.txt](evidence/suite.txt)). The runs that were red before the code are in [red-runs.txt](evidence/red-runs.txt), the rules broken on purpose in [breaks.txt](evidence/breaks.txt), and the checkers in [checkers-red.txt](evidence/checkers-red.txt) and [checkers.txt](evidence/checkers.txt).

## What cannot be undone by going back a version

The migration only adds two empty columns to `Payments`, and rewrites no row. The version before this one runs on that table **until the first payment is `Paid`**: it does not know the word and cannot read that row. To go back after that, the rows have to be changed by hand first, `Paid` to `Refused` (with `Waiting` the worker would ask for them again), keeping `EventId` and `ConfirmedAt`, from which `Paid` is put back later.

## What it costs

- A confirmation is one trip to the database, and a second only when it changed nothing. `PaymentConfirmationTests.The_confirmation_is_one_trip_to_the_database` keeps it.
- Reading a rental, or the list of a driver, joins one table more, in the same trip. The return still makes three.

## What changed from the plan

- **The risk of the plan is RK-75, and not RK-74.** #33 was merged first and took RK-74. The text of the plan was not rewritten.
- PA-128, of #320, was confirmed by the owner while this was written, and the pages say so. PA-130 is the same question about the API; his answer did not name it, and it stays open.
- `PaymentWebhookFailureTests` gained `A_wrong_setting_stops_the_start_of_the_API`: the unit tests read the setting, and only the start proves that it is read there.
- The test of the body that is cut first proved nothing: its client left before the API had read anything, and the break of that rule stayed green. It now waits until the API has read what was sent. The break then turned the case with a declared length red.
- `RunningSimulator` gained a way to start with an address to send to, a secret and a short wait before it repeats.
- `check-use-cases.mjs` asks for an exception in the page for every 404 that an endpoint declares. SUC-16 reads the rental of SUC-13, whose refusals are there, so its endpoint is said in words.
- The first run of `stack.sh` stopped at C7: its search for `v1,` also matched a line of Keycloak that lists features (`identity-brokering-api:v1, twitter-broker:v1`). It now looks for the form of a whole signature, or for a field of the body.
- The list of the other containers, at the end of `stack.txt`, differs in one line: `i28_worker`, of another session that was starting its own copy at that time. `stack.sh` touches only what is named `i68`; the first run found the lists equal.

## What was not checked

- The characterization (`docs/issues/004-dotnet10/run.sh`) was not run. By reading, the API it starts has no secret and gains one warning, and its rentals gain the field `paymentStatus`: its reference has to be recorded again.
- `docs/milestone-1/162-migration-identity/local-transition-test.sh` had its count of migrations updated and was not run.
- Three breaks of `docs/milestone-2/089-collaborations/evidence/deliberate-breaks.mjs` and one of the script of #88 were already not as expected on `main`. They are not of this issue and stay as they were.
- Nothing was checked in the cloud, which is off.

## What was learned about the practice

It is the first webhook that comes in.

- **The bytes come first.** The framework wants to read the body as a request before the action runs, and a body read and written again has another signature. An endpoint outside the controllers was less code than turning their filters off.
- **The number of changed rows is the answer.** With the rule inside the statement there is no moment between looking and writing, so the case of two deliveries together needed no code of its own.
- **What to acknowledge is a decision about the sender, and not about the event.** An event of another amount is wrong and is still answered 204, because sending it again changes nothing; the log is where it is told.
- **A test signed by the code of the product proves only that the code agrees with itself.** The signature is written again in the tests from the contract, one vector was computed outside, and the real simulator is the third. When the order of the signed parts was changed on purpose, four of the five tests with the simulator failed.

## Open points

- PA-130: what the API does with no secret of the events. Decided by the owner on 2026-12-30, after this issue: it starts and warns.
- PA-131: a charge accepted and never confirmed is in no number of `/health/charges`. Decided by the owner on 2026-12-30, after this issue: the number is for the monitoring (#43).
- RK-75: secrets or clocks that do not agree refuse every confirmation, and only the log tells.
