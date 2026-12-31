# Plan of #320: the platform asks for the charge when a return is registered

Approach: bdd+tdd

The contract, the states and the failures F1 to F29 are in [ADR 0012](../../adr/0012-payment-events-and-live-updates.md) and are not repeated here. This plan meets its part "Failures of #320". Receiving the confirmation, the state `Paid` and showing the payment in an answer are of #68.

Decided by the owner and not reopened: the platform starts the payment (PA-93); who never pays stays waiting and may rent again (PA-104); the simulator forgets its charges at a restart (PA-107); the rule of the return stays (D245).

## Practice

BDD and TDD, as the label says. The issue asks whether another practice fits better.

- **Chosen: keep BDD and TDD, and make one group of the integration tests a contract test with both real sides.** The adapter of the platform (`HttpPaymentProvider`) talks to the real simulator, started in the process of the test (`new Simulator(configuration)`, as `PaymentSimulatorTests` does). The platform and the simulator share no code, so this is where a different name of a field or of a header shows. The integration project already references both, so it costs no package and no project.
- The failures that the simulator cannot make on request (a silent server, a lost answer, a redirect, a 503) use a small receiver, `RealWebServer.StartAsync`.
- A mechanism that is only SQL (the claim, the record) is tested on the real PostgreSQL. What only decides (waits, levels of the log, settings) is a unit test.

## Alternatives considered

| Question | Chosen | Left, and why |
|---|---|---|
| Contract test | Both real sides in one test | A consumer-driven contract tool, or an OpenAPI file of the simulator: one more package or file to keep, for two programs of one repository. Only a false HTTP server: green while the two sides disagree |
| Where the request waits | One row in a table of its own, `Payments`, written in the commit of the return (D251) | A new type in the outbox: it is sent in order, one transaction open during the sending, so a provider that is down would hold the motorcycles (criterion 7). Calling the provider inside the return: the driver would wait, and a stop between the two loses the charge (criteria 2 and 6) |
| How two workers do not take the same row | The claim moves `NextAttemptAt` forward and commits before the call | A row lock during the call: a transaction open for 10 s. A flag "in progress": somebody has to clear it after a worker dies |
| No provider configured | `Payments:Provider` is `None` by default: the charges wait and the worker says so with a Warning (D252) | Refusing to start: four scripts and test hosts start the worker with no such setting (`docs/issues/004-dotnet10/run.sh`, `docs/milestone-1/281-pages-match-code/run-guide.sh`, `perf/outbox-baseline.sh`, the fixtures). See "Decisions for the owner" |
| How the operator sees a waiting charge | `GET /health/charges`, administrator only, numbers only (D253) | Fields added to `/health/outbox`: its body is asserted whole by tests and read by `perf/outbox-baseline.js`, and it is about another line. Only the table and the log: needs the access of the machine |
| What `Attempts` counts | Requests since the last accepted answer; an acceptance makes it 0 | A total for ever: after some hourly requests, the first failure would already wait 5 minutes. A second column: one more number to explain |

## Design

### Data

Entity `Payment` (`Domain/Entities/Payment.cs`), enumeration `PaymentStatus` (`Domain/Enums`: `Waiting`, `Refused`), table `Payments`, migration `AddPayments`.

| Column | Type | Meaning |
|---|---|---|
| `Id`, `CreatedAt`, `UpdatedAt` | as every entity | |
| `RentalId` | uuid, required | The rental. Foreign key to `Rentals`, delete restricted |
| `AmountInCents` | bigint | `FinalAmount` times 100 |
| `Status` | text, 20 | `Waiting` or `Refused` |
| `Attempts` | integer | Requests since the last acceptance, the one in progress included |
| `LastError` | text, 500, null | Why the last request failed; null after an acceptance |
| `NextAttemptAt` | timestamptz | When it may be asked for (again) |
| `AcceptedAt` | timestamptz, null | The last acceptance |

- Unique index `UX_Payments_RentalId`: one payment for each rental.
- Partial index `IX_Payments_NextAttemptAt` where `"Status" = 'Waiting'`.
- The key is configured as `HasOne<Rental>().WithMany().HasForeignKey(p => p.RentalId)`, with no navigation. `check-architecture.mjs` reads only that form in the snapshot; `WithOne` would be missed. EF Core makes no index of its own for the key, because the unique index already covers the same column.
- The migration only adds, and fills nothing: rentals returned before are not charged (out of scope).

`Payment.For(Rental rental)` is the only way to make one. It throws `InvalidDomainOperationException` when the rental has no `FinalAmount`. It takes no amount, so no caller can choose one (criterion 8). `NextAttemptAt` starts at `DateTime.UtcNow`: it is a time of the system, not a day of the business, and the tests fix the clock of the business in 2030.

### The return

`RentalService.ProcessReturnAsync`, between `UpdateAsync` and `CommitAsync`: `await _unitOfWork.Payments.AddAsync(Payment.For(rental));`. Nothing else changes in it but the list of refusals.

Two returns together now meet two guards: the version of the rental (0 rows, `ConcurrencyConflictException`) and the new unique index. With no dependency between the two statements, EF Core 10 sorts them by the name of the table: the `INSERT` of `Payments` goes first, so between two normal returns the unique index speaks first, and without the two changes below the loser would get 500. That order is an internal detail of the library, so both guards must give the 409 of today:

- `UniqueViolations`: `["UX_Payments_RentalId"] = ("RENTAL_NOT_ACTIVE", "Rental is not active")`, with a constant for the name, used by the configuration too.
- `ProcessReturnAsync`: add `ExpectedRefusal.LastGuard("Rental returned by another request at the same moment")`.
- `EachOperationRefusalTests`: the row `("return", Rule)` leaves the list of the ones not expected and enters the other: `("return", Rule, ErrorKind.Refusal, null, "Rental returned by another request at the same moment", true)`.

**What it costs:** the return gains one trip to the database, the `COMMIT` (about 14 ms in the published environment). A save of one statement has no transaction around it; a save of two has, and its `BEGIN` travels with the first. Accepted, and told in `result.md`: `AutoTransactionBehavior.Never` would save the trip and break S7, because an `UPDATE` of 0 rows is no error for the database, and the payment would stay stored.

### The worker

| File | What it is |
|---|---|
| `Domain/Interfaces/IPaymentRepository.cs`, and `Payments` in `IUnitOfWork` | `ClaimDueAsync(now, claimedUntil, max, ct)`, `RecordAcceptedAsync(claim, acceptedAt, nextAttemptAt)`, `RecordRefusedAsync(claim, error)`, `RecordFailedAsync(claim, error, nextAttemptAt)`, `ReadLineAsync(ct)` |
| `Domain/Entities/ClaimedCharge.cs` | `record ClaimedCharge(Guid RentalId, long AmountInCents, int Attempts, DateTime ClaimedUntil)` |
| `Domain/Entities/PaymentLine.cs` | `record PaymentLine(int Waiting, DateTime? OldestCreatedAt, int MostAttempts, int Refused)` |
| `Infrastructure/Repositories/PaymentRepository.cs` | The SQL below |
| `Application/ExternalServices/IPaymentProvider.cs` | `Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken ct)`; `record ChargeAnswer(ChargeOutcome Outcome, string Detail)`; `ChargeOutcome`: `Accepted`, `RefusedForGood`, `RequestRefused` (another 4xx), `Failed` |
| `Application/Payments/PaymentSettings.cs` | The settings, with their keys and defaults |
| `Application/Payments/ChargeRequester.cs` | `ClaimAsync(ct)` and `AskAsync(claim, ct)`: asks, records, logs |
| `Application/Payments/PaymentState.cs`, `PaymentStateReader.cs` | As `OutboxState` and `OutboxStateReader` |
| `Infrastructure/Payments/HttpPaymentProvider.cs` | The contract of ADR 0012, on `HttpClient` over `SocketsHttpHandler` |
| `Infrastructure/Payments/PaymentSetting.cs` | Reads and checks the settings, as `OutboxSetting` |
| `Infrastructure/Payments/ChargeRequesterService.cs` | The loop |
| `Infrastructure/DependencyInjection.cs` | `AddChargeRequester(configuration)`: settings, provider, requester and service |
| `Worker/WorkerHost.cs` | Calls it after `AddOutboxDispatcher` |
| `Api/Health/ChargeStateEndpoint.cs`, `Api/Program.cs` | `GET /health/charges` |

`PaymentStateReader` is registered in `Application/DependencyInjection.cs` beside `OutboxStateReader`, because the API uses it.

**The claim**, one statement, committed by itself:

```sql
UPDATE "Payments" SET "Attempts" = "Attempts" + 1, "NextAttemptAt" = {claimedUntil}, "UpdatedAt" = {now}
WHERE "Id" = ANY(ARRAY(
    SELECT "Id" FROM "Payments" WHERE "Status" = 'Waiting' AND "NextAttemptAt" <= {now}
    ORDER BY "NextAttemptAt" LIMIT {max} FOR UPDATE SKIP LOCKED))
RETURNING "RentalId", "AmountInCents", "Attempts", "NextAttemptAt" AS "ClaimedUntil"
```

It runs through `Database.SqlQuery<ClaimedCharge>` and `ToListAsync()`, with nothing composed over it and no semicolon at the end. The order of the rows it returns is not guaranteed, and nothing depends on it.

`claimedUntil` is now + `AttemptTimeoutSeconds` + `FirstRetryDelaySeconds` (15 s by default): longer than a call can last, so no second worker asks while the first still may.

**The record**, one `UPDATE` for each charge, always with `WHERE "RentalId" = … AND "Status" = 'Waiting'`:

| Answer | What is written | Log |
|---|---|---|
| 200, 201 | `AcceptedAt` = now, `Attempts` = 0, `LastError` = null, `NextAttemptAt` = now + `AskAgainAfterSeconds` | Information: "The provider accepted the charge of rental {RentalId}: {Detail}" |
| 422 | `Status` = `Refused`, `LastError` | Warning: "The provider refused the charge of rental {RentalId} for good" |
| Another 4xx | `LastError`, `NextAttemptAt` = now + the growing wait; only while `NextAttemptAt` is still `ClaimedUntil` | Error: "The charge of rental {RentalId} was not accepted in attempt {Attempts}: {Detail}" |
| Anything else: 3xx, 5xx, no connection, no answer in time | The same | Warning, the same sentence |

- The growing wait is `GrowingWait.After(claim.Attempts, FirstRetryDelay, MaxRetryDelay)`: 5, 10, 20, 40, 80, 160, 300, 300 s.
- The condition on `ClaimedUntil` keeps a worker that was held for long from writing over what a later one did. An acceptance and a 422 do not need it: they are true whoever heard them.
- The condition on `Status` is what #68 needs (F10): a worker never brings a state back.
- `Detail` is written by us: "answered 201", "answered 503", "no answer in 10 s", "no connection (ConnectionRefused)". Never the body, the headers or the message of an exception.

**The adapter.** `PUT {Url}/charges/{rentalId}` with `Authorization: Bearer` and the body of ADR 0012, `currency` always `BRL`. It follows no redirect and uses no proxy, so the secret goes to one address only. It returns when the headers arrive (`ResponseHeadersRead`) and does not read the body, so an endless body holds nothing. `HttpClient.Timeout` is `AttemptTimeoutSeconds`. The cancellation of the worker that stops leaves as `OperationCanceledException`; the time limit becomes `Failed`.

**The loop.** With `None`: one Warning at the start, "No payment provider is configured (Payments:Provider): the charges wait", and it ends. With `Http`, each round: claims up to `BatchSize` in a scope of its own; asks for all of them at the same time, each in a scope of its own (one `AppDbContext` serves one operation at a time); waits for all. With a full batch the next round starts at once, otherwise after `PollingIntervalSeconds`. A round whose claim fails is an Error in the log, and the next comes after `FirstRetryDelaySeconds`. A record that fails is an Error of that charge alone. An answer already received is recorded even when the worker is told to stop (the record takes no cancellation).

A silent provider costs a round 10 s at most, whatever the number of its charges, and the rows leave in the order of `NextAttemptAt`, so a new one is not passed over. The dispatcher, the consumer and this loop are three hosted services that wait for nothing of each other.

### Settings (worker only)

| Key | Default | Refused at the start |
|---|---|---|
| `Payments:Provider` | `None` | Anything but `None` and `Http` |
| `Payments:Url` | none | With `Http`: absent, or not an absolute http or https address |
| `Payments:Secret` | none | With `Http`: absent, or with a character that a header cannot carry (space, control, outside ASCII) |
| `Payments:PollingIntervalSeconds` | 1 | Not above zero |
| `Payments:AttemptTimeoutSeconds` | 10 | The same |
| `Payments:FirstRetryDelaySeconds` | 5 | The same |
| `Payments:MaxRetryDelaySeconds` | 300 | The same |
| `Payments:AskAgainAfterSeconds` | 3600 | The same |
| `Payments:BatchSize` | 10 | The same |

The message names the setting and never writes the value of the secret. `PaymentSettings` is a class and not a record: a record writes all its values as text, the secret among them. Nothing goes in `appsettings.json`.

`docker-compose.yml`, service `worker`: `Payments__Provider: Http`, `Payments__Url: http://payment-simulator:8080`, `Payments__Secret: ${PAYMENT_CHARGE_SECRET...}` in the form the simulator uses. No `depends_on` the simulator: the worker must work without it. The comment about #320 and #68 there is corrected. `init-env.sh` already writes the secret.

### What the operator sees

`GET /health/charges` (administrator, out of the document and of `/health/ready`, inside the limit of requests, as `/health/outbox`):

```json
{ "waiting": 1, "oldestAgeSeconds": 95, "mostAttempts": 5, "refused": 0 }
```

- `waiting`: charges the provider never accepted (`Waiting` with no `AcceptedAt`); `oldestAgeSeconds`: since the oldest of them was stored; `mostAttempts`: the largest number of attempts among them. With one charge waiting, it is its number.
- `refused`: charges refused for good, which nobody asks for again.
- When the database does not answer: 503 "Unhealthy", as the other address.
- An old charge with 0 attempts means that nobody asks; with many, that the provider fails, and `LastError` and the log of the worker say why.

## Behaviour (BDD)

R1 is a rental of the plan of 7 days, returned on its expected end: 210.00. "The provider" is the simulator. Each scenario says what the client is answered and what is stored.

### The charge follows the return

**S1. A return is charged by itself** (criterion 1, FT-089)
Given R1 active
When its driver returns it, and nobody calls anything else
Then the return answers 200 with 210.00, one payment of 21000 cents is stored as waiting, and the provider receives one request for R1 with 21000 and BRL; after its 201 the payment has the time of the acceptance.

**S2. An early return is charged with its penalty** (criterion 1)
Given R1 returned early, with a final amount of 114.00
Then the provider is asked for 11400 cents, the amount that the return answered.

**S3. What is not a return asks for nothing** (criterion 5)
Given R1 active
When its return is simulated, or refused (no date, a date before today, R1 of another driver)
Then the answer is the one of today (200, 400, 409, 404) and no payment is stored. When R1 was already returned, the answer is 409 "Rental is not active" and the one payment stays as it was.

**S4. A client cannot choose the amount** (criterion 8)
Given R1 active
When the return is sent with the fields `finalAmount`, `amount` and `amountInCents` of 1 beside the date
Then the answer is 200 with 210.00 and the payment is of 21000 cents.

### The commit of the return with its payment

**S5. It fails half way** (F1)
Given the database refuses the payment while the return is stored
Then the answer is 500, as any unexpected failure today; the rental is still active and there is no payment. The driver repeats and is answered 200.

**S6. The answer is lost, and the return is repeated with its key** (criterion 3)
Given R1 returned with an `Idempotency-Key` and the answer lost
When the same request is sent again
Then the first answer comes back, with 210.00, and there is one payment.

**S7. Two returns at the same moment** (criterion 3, F2)
Given twelve returns of R1 together, with no key
Then one is answered 200 and eleven 409 "Rental is not active", never 500, and there is one payment, of the amount that was answered.

**S8. A return waits for another that is being stored**
Given a return of R1 written and not committed
When a second one arrives, it waits
Then, if the first is committed, the second is answered 409 "Rental is not active" and there is one payment; if the first is undone, the second is answered 200 and there is one payment, of the second.

**S9. The one it waits for never ends**
Given a return of R1 written and never committed
When the second passes the time limit of a command of the database
Then it is answered 500, as today for the row of the rental, and stores nothing; repeated after the first ended, it is answered as in S8.

### Asking the provider

**S10. The provider is stopped** (criterion 2, F4)
Given the provider stopped
When R1 is returned
Then the answer is the same 200 with 210.00. The payment waits, its attempts grow, and its last error says that there is no connection. When the provider is back, the charge is asked for and accepted with nobody doing anything.

**S11. The provider never answers** (F5)
Given a provider that accepts the connection and is silent
Then the attempt ends at 10 s, "no answer in 10 s" is stored, and the next one comes 5 s later. No connection to the database is held during the call.

**S12. It answers an error**
Given a provider that answers 503, a redirect or 401
Then the payment stays waiting, with the status as its last error and the growing wait: 5, 10, 20, up to 300 s, with no end. The redirect is not followed. The 401 is an Error in the log, the others a Warning. When the secret is corrected, the charge is accepted with nobody touching the row.

**S13. The answer is lost after the work was done** (criterion 4, F6)
Given the provider accepted the charge and its answer never arrived
When the platform asks again
Then the provider answers 200, it has one charge, and the payment is accepted.

**S14. The provider refuses the charge for good** (F9)
Given a provider that answers 422
Then the payment is refused and never asked for again; the rental stays completed, the motorcycle is free, the driver can rent again, and the operator sees one refused.

**S15. The confirmation does not come** (F19, FT-107)
Given a charge accepted at 10:00
Then it is not asked for at 10:59, and it is at 11:00, and each hour after. The provider still has one charge. If the request of 11:00 fails, the next one comes in 5 s and not in one hour, and the payment stays waiting.

**S16. The provider forgot its charges** (F18, PA-107)
Given a charge accepted and the simulator restarted
When the hour passes
Then it is asked for again, answered 201, and there is still one payment.

### The claim

**S17. The worker stops after the return and before asking** (criterion 6, F3)
Given no worker running and R1 returned
Then the payment waits with 0 attempts. When a worker starts, the charge is asked for.

**S18. The worker dies between the claim and the answer** (F7)
Given a charge claimed and its worker dead, or told to stop during the call
Then nothing is recorded; no worker takes it before the claim ends (15 s), and then one asks again: 200 or 201, one charge.

**S19. The answer cannot be recorded**
Given the provider accepted and the database does not answer the record
Then an Error of that charge is logged and the worker goes on; when the claim ends the charge is asked for again, answered 200, and recorded.

**S20. The database does not answer the claim**
Then the round fails with an Error in the log and nothing is asked for; the worker does not stop, and when the database is back the charge is asked for.

**S21. Two workers together** (F7)
Given 20 charges due and two workers
Then each charge is claimed by one, neither waits for the other, and each is asked for once.

**S22. A slow worker does not undo what a later one did**
Given a charge claimed, held past the end of its claim, and accepted by another worker
When the first records a failure
Then nothing changes: the payment stays accepted, with its next request in one hour.

**S23. The state changed during the call** (F10)
Given a payment whose state another process changed between the claim and the answer
When the acceptance or the failure is recorded
Then the state is not brought back.

### Others that need the same resources

**S24. One charge that fails does not hold the others** (F8)
Given one charge that the provider leaves with no answer and another that it accepts
Then the second is accepted while the first still waits.

**S25. The notifications do not wait for the provider** (criterion 7)
Given a provider that is down, silent or answering errors, with charges waiting
When a motorcycle of the cutoff year is registered
Then its notification is stored, and the charges are still waiting.

### The operator and the settings

**S26. The operator sees what waits** (criterion 9)
Given one charge tried five times and never accepted, one accepted and one refused
When the administrator asks `/health/charges`
Then the answer is 200 with 1 waiting, its age, 5 attempts and 1 refused, and nothing of a rental. A driver gets 403, no token 401. With the database down the answer is 503 "Unhealthy".

**S27. No secret in the log** (criterion 9)
Given a wrong secret, a refusal, a silent provider and an acceptance
Then no entry of the log and no `LastError` has the secret, or what the provider wrote in its body.

**S28. A setting is wrong**
Given `Http` with no address or no secret, an unknown provider, or a time of zero
Then the worker does not start and the message names the setting, never the secret. With nothing configured the worker starts, warns, and the charges wait.

## Test plan (TDD)

One test at a time, red first, in this order. Each cycle is one commit that builds and passes. Behind an interface in unit tests: database (`FakeUnitOfWork`, which gains `FakePayments`; `FailingUnitOfWork` gains the property), provider and clock. In a container: PostgreSQL and RabbitMQ. In the process: the simulator.

| # | Level | Class | Test (its name) | Scenario |
|---|---|---|---|---|
| 1 | unit | `Domain/PaymentTests` | `The_payment_of_a_returned_rental_is_of_its_final_amount_in_cents_and_waits` (210.00, 114.00, 99999999.99) | S1, S2 |
| 2 | unit | same | `A_rental_with_no_final_amount_has_no_payment` | S3 |
| 3 | unit | `Application/ReturnPaymentTests` | `A_return_stores_one_payment_in_its_own_commit` | S1 |
| 4 | unit | same | `A_simulation_or_a_refused_return_stores_no_payment` | S3 |
| 5 | unit | `EachOperationRefusalTests` | The row `("return", Rule)` changes list (see "The return") | S7 |
| 6 | integration | `ReturnPaymentStoredTests` | `A_return_is_stored_with_a_payment_of_the_amount_it_answered`. Asks for the table, the indexes and the migration | S1, S2 |
| 7 | integration | same | `A_simulated_or_refused_return_leaves_no_payment` | S3 |
| 8 | integration | same | `An_amount_sent_by_the_client_changes_nothing` | S4 |
| 9 | integration | same | `When_the_payment_cannot_be_stored_the_return_is_not_stored_either_and_can_be_repeated`: an interceptor fails the command with `INSERT INTO "Payments"`, once | S5 |
| 10 | integration | `IdempotencyTests.A_repeated_return_gets_the_first_settlement` | Extended: one payment | S6 |
| 11 | integration | `ConcurrencyTests.One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once` | Extended: one payment, of the accepted amount | S7 |
| 12 | integration | `ConcurrencyTests` | `A_return_that_waits_for_another_answers_as_if_it_had_come_after` (committed, undone), with `HeldTransaction`. Held in turn: a whole return, where the second waits in the unique index; and only the `UPDATE` of the rental, with no payment, where it waits in the row and the version refuses it. In this last case, committed, no payment is stored | S8 |
| 13 | integration | same | `A_return_that_waits_for_one_that_never_ends_stores_nothing_and_can_be_repeated`: a host with `Command Timeout=1` | S9 |
| 13a | integration | `ReturnPaymentStoredTests` | `The_payment_costs_the_return_one_trip_to_the_database_and_no_more`: `DatabaseTrips` lists them, compared with the list before the change | S1 |
| 14 | integration | `PaymentClaimTests` | `Only_the_charges_that_are_due_are_claimed_oldest_first_and_the_claim_counts_the_attempt`: with a limit below the number due, it checks which rows were taken, as a set, and not their order | S15, S17 |
| 15 | integration | same | `A_claimed_charge_is_not_claimed_again_before_its_claim_ends` | S18 |
| 16 | integration | same | `Two_claims_together_take_different_charges_and_neither_waits`: one held in a transaction, and then 20 charges with two callers | S21 |
| 17 | integration | same | `A_failure_recorded_after_another_claim_changes_nothing` | S22 |
| 18 | integration | same | `What_is_recorded_never_brings_the_state_back`: `Refused` is written by SQL between the claim and the record | S23 |
| 19 | unit | `Application/ChargeRequesterTests` | `Each_answer_of_the_provider_is_recorded_and_logged_at_its_level`: accepted, 422, another 4xx, failure | S12, S14 |
| 20 | unit | same | `The_wait_after_a_failure_doubles_from_five_seconds_to_five_minutes` | S12 |
| 21 | unit | same | `An_accepted_charge_is_asked_again_an_hour_later_and_a_failure_then_waits_five_seconds` | S15 |
| 22 | unit | `Infrastructure/PaymentSettingTests` | `With_nothing_configured_there_is_no_provider_and_the_times_are_the_defaults` | S28 |
| 23 | unit | same | `A_wrong_setting_stops_the_start_and_is_named_without_the_secret`: a row for each line of the table of settings | S28 |
| 24 | integration | `ChargeContractTests` | `The_simulator_accepts_the_charge_the_platform_asks_for_and_the_same_one_again`: 201, 200, and its event has the amount in cents | S1, S13 |
| 25 | integration | same | `A_wrong_secret_another_amount_and_a_refusal_are_told_apart`: 401, 409, 422 | S12, S14 |
| 26 | integration | same | `A_silent_provider_a_closed_port_a_503_and_a_redirect_are_failures`: with the receiver; the target of the redirect receives nothing | S10, S11, S12 |
| 27 | integration | same | `A_body_that_never_ends_does_not_hold_the_answer` | S11 |
| 28 | unit | `Infrastructure/ChargeRequesterServiceTests` | `With_no_provider_it_warns_once_and_asks_for_nothing` | S28 |
| 29 | unit | same | `While_the_database_fails_the_loop_goes_on_and_then_asks`, with `InstantDelays` | S20 |
| 30 | unit | same | `A_charge_that_cannot_be_recorded_does_not_stop_the_others` | S19 |
| 31 | unit | same | `Told_to_stop_during_a_call_it_records_nothing_and_an_answer_already_received_is_recorded` | S18 |
| 32 | unit | same | `One_charge_with_no_answer_does_not_hold_the_others_of_its_round` | S24 |
| 33 | integration | `WorkerTests` | `The_worker_hosts_…`: renamed with "and the requester of charges", four services | S17 |
| 34 | integration | `ChargeRequestTests` (with the broker) | `A_return_is_charged_with_nobody_calling_anything`: worker and simulator | S1 |
| 35 | integration | same | `A_return_registered_while_no_worker_runs_is_charged_when_one_starts` | S17 |
| 36 | integration | same | `A_charge_waits_while_the_provider_is_stopped_and_is_accepted_when_it_is_back`: the port is kept | S10 |
| 37 | integration | same | `A_charge_whose_answer_was_lost_is_asked_again_and_is_one_charge`: the receiver passes the first request to the simulator and closes the connection | S13 |
| 38 | integration | same | `A_charge_refused_for_good_is_not_asked_again_and_the_driver_can_rent` | S14 |
| 39 | integration | same | `A_charge_with_no_confirmation_is_asked_again_also_by_a_simulator_that_restarted`: `AskAgainAfterSeconds` 1 | S15, S16 |
| 40 | integration | same | `The_notification_of_a_motorcycle_arrives_while_the_provider_is_stopped_silent_or_failing` (three cases) | S25 |
| 41 | integration | same | `No_entry_of_the_log_and_no_stored_error_has_the_secret`. The secret is made at each run, and the test first proves that it would see it | S27 |
| 42 | unit | `Application/PaymentStateReaderTests` | `The_age_is_the_one_of_the_oldest_charge_never_accepted`; with none, zeros | S26 |
| 43 | integration | `ChargeStateEndpointTests` | `The_administrator_sees_how_many_wait_the_oldest_and_the_attempts_and_nothing_of_a_rental` (whole body) and `With_the_database_down_it_answers_503` | S26 |
| 44 | integration | `AuthorizationMatrixTests`, `RequestLimitTests`, `CorsLimitTests` | A row for `/health/charges` where `/health/outbox` has one | S26 |

- Tests 34 to 41 use a worker of their own: `WorkerOfItsOwn` takes optional settings (`Payments:*`, times in tenths of a second). It removes the dispatcher of the outbox, so test 40 publishes the event with `PublishAsync` of the helper and waits for the notification. That the dispatcher too does not wait is shown on Compose (C7). The worker of the suite has no provider and asks for nothing.
- Each guard of the return is seen failing by itself, with the output in `evidence/`. Without the line of `UniqueViolations`, test 11 and the case of test 12 that holds a whole return go red (500). Without the version of the rental, only the case of test 12 that holds the `UPDATE` alone goes red; test 11 stays green, because the index still refuses, and that is expected.
- Tests 14 to 18 are seen failing by removing `SKIP LOCKED`, the condition on `ClaimedUntil` and the condition on `Status`, one at a time.
- Existing tests that count the tables or the services change with the test that makes them red, not before.

## Proof on Compose

On the disposable copy of the stack (`docs/milestone-2/028-api-authorization/evidence/local-copy.sh`, which already has the simulator), by one script, `evidence/stack.sh`, with its output saved. A rental made today is returned with the date of tomorrow, its first day, so nothing waits for a day to pass. The secrets are read from the containers and never printed.

| # | Criterion | Steps | Expected |
|---|---|---|---|
| C1 | 1 | Rent, return, wait 5 s | The row has the amount of the answer times 100 and an `AcceptedAt`. The same charge sent by hand with that amount answers 200, and with one cent more 409: the provider has that amount |
| C2 | 2 | `docker compose stop payment-simulator`, return, wait 20 s, start | The return answers 200 with the amount; attempts grow; then accepted |
| C3 | 3 | The same return twice with one key; then two at once on another rental | One payment for each rental; 200 replayed; 200 and 409 |
| C4 | 4 | `NextAttemptAt` moved to now by SQL after an acceptance | The log says "answered 200": the same charge. The lost answer itself is test 37, because Compose has no way to lose one on purpose |
| C5 | 5 | Simulate; return with the date of yesterday | 200 and 409; no new payment |
| C6 | 6 | `stop worker`, return, `start worker` | 0 attempts while it is stopped; accepted after |
| C7 | 7 | With the simulator stopped, then paused (`docker compose pause`: silent), then with a wrong `Payments__Secret` in an override file (401), register a motorcycle of the cutoff year | The notification arrives each time, in under 10 s |
| C8 | 8 | Return with `finalAmount: 1` in the body | The amount of the platform |
| C9 | 9 | `/health/charges` during C2, as administrator and as driver; search the logs of all the containers for the two secrets | The numbers; 403; no match, and a match of a control word that the script puts there |
| C10 | FT-120 | Mode `refuse`, return, wait; mode `normal`, wait | `Refused`, 1 attempt, no other; `refused` is 1; the driver rents again |
| C11 | 10 | `bash MotorcycleRental/smoke-test.sh` | Exit 0 |

**What will be seen and is not a defect:** until #68 the API has no address for the events, so the simulator sends each one 8 times (about 11 minutes) and writes that it failed, and again after each hourly request.

## Pages and scripts to change

| File | Change |
|---|---|
| `README.md` | The simulator: the platform asks for the charge, #68 still to come. The `Payments` settings. `/health/charges` in its section and in the table of endpoints. The return in "O que a API faz" |
| `CLAUDE.md` | State, counts of tests, and one pattern: a call to an outside service is a row claimed before the call, never a transaction open during it, and not an event of the outbox when order does not matter |
| `docs/architecture.md` | Table, columns, two indexes, the foreign key, the edge worker to simulator, the address, the counts, the version |
| `docs/system-use-cases.md` | SUC-15 step 4 and SUC-16 E1 no longer "planned (#320)"; new SUC-16 E2: the provider refuses the charge for good, the payment is refused and not asked for again, the rental stays completed; the health addresses are four |
| `docs/functional-test-cases.md` | FT-089 automated; FT-105 and FT-107 without #320; new FT-120 (SUC-16 E2), automated by test 38; section 8; sections 9 and 10: the row of #320 leaves, FT-089 leaves the ones proved in part, FT-120 enters the cases that no screen issue receives; counts |
| `docs/collaborations.md` | COL-05 as built, the port `IPaymentProvider`, the repository, the states, the open choice "How the charge is stored" closed; counts |
| `docs/prototype/README.md` | SUC-16 E2 in "Flows with no state": what the screen says of a refused payment is of #70. `check-prototype.mjs` compares the flows |
| `docs/threat-model.md` | TB-8: what crosses it now, the secret in one header to one address, no redirect. Row and counts only if a threat is new |
| `docs/risk-analysis.md` | New RK-73: a charge waits for ever, or is refused for good, and nobody is told. Product, probability 2, impact 2, 4 Medium, FR-28. Mitigation: `/health/charges` and the log; no alert exists (#166). Counts 46, Medium 24, Product 22 |
| `docs/process.md`, `docs/business-use-cases.md`, `docs/requirements-specification.md` | The sentences that say the platform does not ask yet; FR-28 stays planned (#68); DR-05 has what is stored now |
| `docs/adr/0012-payment-events-and-live-updates.md` | A dated note: #320 is built, with D251 to D253. The decision does not change |
| `docs/milestones.md` | D251, D252, D253 |
| `docs/milestone-2/roadmap-andamento.md`, `docs/roadmap.md`, `docs/roadmap.html` | The task, PA-128, #320 closed |
| `docs/guide/testing.md` | How to test what calls the provider: the real simulator in the process, the receiver for what it cannot do |
| `docs/milestone-2/084-…/evidence/check-architecture.mjs`, `docs/milestone-2/085-…/evidence/check-use-cases.mjs` | Learn `ChargeStateEndpoint.Path`, as they know the one of the outbox. Seen failing before |
| `docs/milestone-2/086-…/evidence/deliberate-breaks.mjs` | It breaks the row of #320, which leaves: use the one of #68 |
| `docs/milestone-1/162-migration-identity/local-transition-test.sh` | Tables 7 to 8 (three places), migrations 11 to 12 |

Then run every checker (`check-references`, `check-artifacts`, `check-roadmap` and the five of the evidence folders): `RentalService.cs`, `Program.cs` and `docker-compose.yml` are cited by line.

No file of `.github/`, `infra/` or `web/` changes. In the cloud the table is empty until the worker exists there (#23), and #308 has to choose the provider.

**Characterization** (`docs/issues/004-dotnet10/run.sh`, not run here): the answers of the API do not change. The worker it starts has no provider and gains one Warning. The database gains a table with one row for each return; the script counts motorcycles, drivers and rentals by name, so its record of the rows does not change.

## Decisions for the owner

**PA-128. What the worker does when nobody chose a payment provider.** (Confirmed by the owner on 2026-12-30, after this plan: the recommended option.)
- Recommended, and planned: it starts, warns, and the charges wait; `/health/charges` shows them with 0 attempts. The scripts that start the worker alone keep working. The price: a published environment that forgets the setting charges nobody, and only the warning and that address say so.
- Other option: refuse to start with no choice, as the API does with no `Authentication:Issuer`. Four scripts and test hosts then have to say `None`.
- It is the same question as PA-108 (the storage of the photos); one answer can serve both.

## Not confirmed

The order of the two statements, the trip of the `COMMIT`, `SqlQuery` with `UPDATE … RETURNING`, the index of the foreign key and the absence of a deadlock between two returns were read by a researcher in the source of EF Core and Npgsql 10.0.0 and of PostgreSQL 16. None of it was run: tests 6, 11, 12, 13a and 14 show it. Still to be shown:

1. The time limit of a command when none is configured (30 s, from memory), and that passing it reaches the client as 500 (S9). Test 13 shows the second part.
2. What `HttpClient` throws at its time limit (`TaskCanceledException`, as #67 saw for the simulator) and that, with `ResponseHeadersRead`, `Timeout` ends at the headers. Tests 26 and 27 show it.
3. That `docker compose pause` keeps the port accepting connections with no answer (C7).
