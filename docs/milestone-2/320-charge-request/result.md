# Result of #320: the platform asks for the charge when a return is registered

## What was done

- **The return** stores, in its own commit, one row of the new table `Payments`: the rental, its final amount in cents, `Waiting`. The answer of the return did not change.
- **The worker** claims the charges that are due, asks the provider for each with no transaction open, and records the answer. A failure is asked again with a wait that grows from 5 seconds to 5 minutes, with no end; a 422 ends it; an accepted charge is asked for again each hour, until #68 receives the confirmation.
- **The administrator** sees how the charges are at `GET /health/charges`, in numbers only.
- **The Compose file** gives the worker the simulator and its secret. With no `Payments:Provider` the worker warns and the charges wait.

No real money moves: the provider is the simulator of #67.

## Acceptance criteria

The tests are in `MotorcycleRental/tests`; the run on the local stack is [stack.txt](evidence/stack.txt), made by [stack.sh](evidence/stack.sh).

| Criterion | State | Proof |
|---|---|---|
| 1. After a return the provider receives the charge of the same amount, with nobody calling anything | Met | `ChargeRequestTests.A_return_is_charged_with_nobody_calling_anything`, `ReturnPaymentStoredTests.A_return_is_stored_with_a_payment_of_the_amount_it_answered`; C1 |
| 2. With the provider stopped the return answers the same, and the charge is asked for when it is back | Met | `ChargeRequestTests.A_charge_waits_while_the_provider_is_stopped_and_is_accepted_when_it_is_back`; C2 |
| 3. A repeated return, and two at the same moment, lead to one charge | Met | `IdempotencyTests.A_repeated_return_gets_the_first_settlement`, `ConcurrencyTests.One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once`, `ConcurrencyTests.A_return_that_waits_for_another_answers_as_if_it_had_come_after`; C3 |
| 4. The answer of the provider was lost: asked again, and one charge | Met by the test; on the local stack in part | `ChargeRequestTests.A_charge_whose_answer_was_lost_is_asked_again_and_is_one_charge` loses the answer. C4 shows only that the same charge, asked for again, is answered 200: Compose has no way to lose one answer on purpose |
| 5. A refused return and a simulation ask for no charge | Met | `ReturnPaymentStoredTests.A_simulated_or_refused_return_leaves_no_payment`; C5 |
| 6. The worker stops after the return and before asking: asked for when it starts | Met | `ChargeRequestTests.A_return_registered_while_no_worker_runs_is_charged_when_one_starts`; C6 |
| 7. With the provider down, slow or answering errors, the notification of a motorcycle arrives | Met | `ChargeRequestTests.The_notification_of_a_motorcycle_arrives_while_the_provider_is_stopped_silent_or_failing`; C7 |
| 8. No request of a client chooses the amount | Met | `ReturnPaymentStoredTests.An_amount_sent_by_the_client_changes_nothing`; C8 |
| 9. Who operates sees a charge that waits, with its attempts, and no secret is in the log | Met | `ChargeStateEndpointTests`, `ChargeRequestTests.No_entry_of_the_log_and_no_stored_error_has_the_secret`; C2 and C9 |
| 10. Verified on the local stack, with the simulator of #67 | Met, but for the part of criterion 4 above | C1 to C11, and the smoke test in the same copy |

The whole suite: 754 unit and 782 integration tests before, 794 and 820 after, none failing ([suite.txt](evidence/suite.txt)). The runs that were red before the code are in [red-runs.txt](evidence/red-runs.txt), and seven rules broken on purpose, each with the tests it turned red, in [breaks.txt](evidence/breaks.txt).

## What it costs

**The return makes one trip more to the database.** Before, it read the rental and updated it. Now it reads, sends the two commands together, and commits. In the published environment a trip was about 14 ms. `ReturnPaymentStoredTests.The_payment_costs_the_return_one_trip_to_the_database_and_no_more` lists the trips.

Until #68, the hourly request makes the simulator send its event again, and the API refuses it each time, because nothing answers at that address yet.

## What changed from the plan

- Tests 3 to 13a are one commit, and tests 14 to 18 another. With the entity and no table, a return fails, so no smaller commit would pass.
- `ClaimedCharge` and `PaymentLine` are in the file of `IPaymentRepository`, their only user, and not in files of the entities.
- The provider is registered only when one is configured, and `PaymentSettings.Url` with no value says that there is none. The plan had no class for "nobody".
- Four small tests were added: the claim asked by the requester lasts longer than a request, the settings are read, a request told to stop answers nothing, and full batches do not wait between them.
- Tests 4, 7, 8, 13, 15, 16 and 35 to 41 were green when written, because an earlier step already did what they ask. The breaks show the ones that keep a rule of this issue.
- Test 36 gives a request 10 seconds: Windows takes about 2 seconds to refuse a closed port.
- The copy of the stack uses the ports 4xxxx, because another copy was using the ones of the plan of #28.
- Of what the plan did not confirm: a command that passes its time limit reaches the client as 500 and stores nothing; the wait of `HttpClient` ends at the headers; and `docker compose pause` keeps the provider silent, with no connection refused.

The characterization (`docs/issues/004-dotnet10/run.sh`) was not run. By reading, the worker it starts has no provider and gains one warning, and the answers of the API do not change. `docs/milestone-1/162-migration-identity/local-transition-test.sh` had its counts of tables and migrations updated and was not run.

## What was learned about the practice

- The contract test with both real sides costs one class to start the simulator in the process, and shows a different name of a field or header, which a false server written by us would not.
- A test that two guards can satisfy proves neither. The return that waits for another was made to meet each guard alone: the unique index in one case, the version of the row in the other. Each break then turned only its own case red.

## Open points

- PA-128: what the worker does when nobody chose a provider. Confirmed by the owner on 2026-12-30, after this issue: it starts and warns.
- RK-73: a charge that waits for ever, or was refused, tells nobody.
