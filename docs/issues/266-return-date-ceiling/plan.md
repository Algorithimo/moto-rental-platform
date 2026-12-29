# Plan of #266: refuse a return dated after the expected end, unless that day is today

Approach: bdd+tdd

The label fits: what the driver is answered changes, with several cases. Planned by an agent with no shell: "red" and "green" below are readings of the code until each test runs.

## Practice

Specification by example: a table of (day of the business, date declared, answer), each row a line of test data. Then TDD, one test at a time, one commit per cycle on a build that passes. It is a changed decision (D47) and not a defect, so there is no `git bisect`.

### The change in the code

1. `MotorcycleRental.Domain/Entities/Rental.cs`, `ProcessReturn`, right after the refusal of a date before today:

   ```csharp
   // The last day accepted is the expected end or, once it has passed, today
   var lastDay = today.Date > Period.ExpectedEndDate ? today.Date : Period.ExpectedEndDate;
   if (returnDate.Date > lastDay)
       throw new InvalidDomainOperationException("Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed");
   ```

   Order of the refusals: not active, before the start, before today, after the last day. `CalculateReturnValues` and `SimulateReturn` do not change.
2. `MotorcycleRental.Application/Services/RentalService.cs`, `ProcessReturnAsync`: remove the check of the amount before the entity is called (the comment and the `if` with `TooFarInTheFuture`) and read `request.ReturnDate!.Value` in the call. In `SimulateReturnAsync` it stays; `TooFarInTheFuture` takes its name from `SimulateReturnRequest.ReturnDate`.
3. The text of the document (XML comments; keep the number of lines of `RentalsController.cs`, because pages cite its lines 132 and 165):
   - the bullet of the floor in `ProcessReturn`: "A return dated before today, in the time zone {{businessTimeZone}}, is refused, and so is one after the last day accepted: the expected end or, when the rental is already late, today."
   - its 409: "The rental is not active, or the day is before its start date, before today, in the time zone {{businessTimeZone}}, or after the last day accepted."
   - `ProcessReturnRequest.ReturnDate`: "The day the motorcycle is returned, as yyyy-MM-dd: not before the start date nor before today, and not after the last day accepted, which is the expected end or, when the rental is already late, today."
   - The example does not change: `DocumentFacts.ReturnDate` is already the expected end of the shortest plan rented today.

No migration, setting, status or trip to the database is added.

### Decisions taken in this plan

| Id | Decision | Why |
|---|---|---|
| D136 | By the owner, 2026-12-29: the last day a return accepts is the later of today and the expected end. Replaces the part of D47 that accepts any date after today | A mistyped year closed the rental at once with a charge of years, and a return cannot be undone |
| D137 | The sentence above, fixed, with no day in it. To confirm: a client east of Brasilia whose day has already changed sends its own today for a late rental and is refused without being told the day | As D112: a day in the sentence needs a format and is stale when the refusal is replayed by its `Idempotency-Key` |
| D138 | The 400 "Return date is too far in the future" leaves the return and stays in the simulation | Kept before the entity it would answer first for distant dates. Without it, an amount that does not fit needs a rental more than 5,000 years late |

PA-62, PA-63 and RK-40 are not used. The mistyped year was accepted by decision (D47, written in RK-28), so it is no unforeseen risk.

## Alternatives considered

- **The rule in the request validator.** It would answer 400 by field, needs the rental to know the limit, and puts a business rule outside the domain (D109).
- **Accept the date and charge up to the limit.** The stored date would differ from the one sent.
- **Refuse every date after today.** No return on the day of the creation, the reason of D47.
- **Property-based tests.** No such library in the solution, and the boundaries fit in one table.
- **The characterization alone.** Its scenario walks only one day, the one of the creation.

## Behaviour (BDD)

The rental: 7 days (210.00, 50.00 for each extra day), created on 10 June 2030, starts on the 11th, expected back on the 18th. AFTER is the new sentence. After every refusal the rental is active, with no return date and no amount stored.

| # | Day of the business | Date declared | Answer |
|---|---|---|---|
| 1 | 10 June, creation | 11 June, the start | 200, 66.00 |
| 2 | 10 June | 18 June, the expected end | 200, 210.00 |
| 3 | 10 June | 19 June; 20 June; 31 December 9999 | 409 AFTER |
| 4 | 15 June, in progress | 18 June | 200, 210.00 |
| 5 | 15 June | 19 June | 409 AFTER |
| 6 | 18 June, expected end | 18 June | 200, 210.00 |
| 7 | 18 June | 19 June | 409 AFTER |
| 8 | 21 June, late | 21 June | 200, 3 extra days, 360.00 |
| 9 | 21 June | 22 June | 409 AFTER |
| 10 | 21 June | 20 June | 409, the sentence of #206 |
| 11 | 21 June | 10 June | 409, the sentence of the start |

1. **A date up to the last day is accepted, a later one is refused.** Given the rental, when it is returned as in rows 1 to 9, then it is answered as the row says.
2. **Every date after the limit gets one answer.** Given the rental on 10 June, when the return is dated 19 June, the first date whose amount does not fit, or 31 December 9999, then the status and the sentence are the same.
3. **The other refusals keep their sentence.** Rows 10 and 11.
4. **Today is the day of the business.** Given the instant 2030-06-22T01:00:00Z, the 21st in Brasilia and the 22nd in Tokyo, when the late rental is returned dated 22 June, then Brasilia refuses it with AFTER and Tokyo charges 410.00.
5. **The simulation does not change.** Given the rental on 21 June, when a return is simulated for 17, 18, 20, 21 or 22 June, then the quote is the one of today; for a date whose amount does not fit, 400 "Return date is too far in the future". Nothing is stored.
6. **The document says it.** When a client reads the return in the document, then it finds the last day accepted, and the example of the request is accepted for a rental created that day. The simulation does not speak of a last day.

The mechanisms the return already has, none of them changed:

7. **A refused return repeated with its key.** Given a late rental refused on the 21st for the date 22 June with an `Idempotency-Key`, when the same request is repeated on the 22nd, within 24 hours, then the same 409 is replayed and the rental stays active; with a new key it is accepted. Kept by `IdempotencyTests.A_repeated_request_gets_the_first_refusal_even_after_its_cause_is_gone`.
8. **The answer is lost after the return was saved.** Repeated with the key: the first 200 is replayed. Without it: 409 "Rental is not active", whatever the date, because the state is asked first. One settlement is stored.
9. **Two returns at the same moment.** One is stored; the other gets 409 "Rental is not active" (`ConcurrencyTests`).
10. **Midnight passes while the request runs.** The service asks the day once. A late rental returned for the 21st and read by the API on the 22nd gets the sentence of #206, as today; the new limit only moves forward, so it refuses nothing more.

## Test plan (TDD)

Unit tests give the day to the entity. Integration tests use `ApiFixture` (PostgreSQL in a container, no broker); another day is another host, `api.HostAt(instant, zone)`. No new class or test double. Both `ReturnDateFloorTests` now keep the two limits: update their summary, keep the name, which RK-32 cites.

| # | Test | Level and class | Starts |
|---|---|---|---|
| 1 | `The_simulation_of_a_return_so_late_that_its_amount_does_not_fit_is_told_by_its_date_and_the_day_before_is_accepted`: the present test without its row `return` (scenario 5) | Integration, `ValuesTheDatabaseRefusesTests` | green; shown failing by removing the check from the simulation |
| 2 | `A_return_dated_after_the_last_day_accepted_is_refused_and_nothing_is_recorded`: rows 3, 5, 7, 9 | Unit, `ReturnDateFloorTests` | red: nothing is thrown |
| 3 | `A_return_dated_on_the_day_it_is_registered_or_later_is_charged_by_its_date`: rows 1, 2, 4, 6, 8; row `(21, 22, ...)` leaves, `(10, 20, 0, 100, 310)` becomes `(20, 20, 0, 100, 310)` | Unit, same class | green; shown failing with `>=` and with the limit always today |
| 4 | `A_return_is_refused_or_charged_by_its_date_and_the_day_of_the_business`: every row of the table and the first date whose amount does not fit, which `ValuesTheDatabaseRefusesTests` calculates (7506 or so; write the date). `AssertStillActiveAsync` also asks for null penalty and additional amounts. Rows `21/22, 410` and `10/20, 310` become refusals | Integration, `ReturnDateFloorTests` | red for the two distant dates (400) until change 2; the others green after test 2 |
| 5 | `For_one_instant_tomorrow_in_Brasilia_is_today_in_Tokyo` (scenario 4) | Integration, same class | green by then; shown failing with the clock of the system in the service |
| 6 | The document: "the last day accepted" in the description of the return, in its 409 and in `ProcessReturnRequest.returnDate`; absent from the simulation (beside the floor, near line 146). The example is already proven by `The_example_of_each_request_is_accepted...` | Integration, `ApiDocumentTests` | red |

Rows 10 and 11 and scenarios 7 to 9 are kept by tests that exist and must stay green unchanged, `A_simulated_return_answers_as_before_whatever_the_day_of_the_business` among them.

### Existing tests that move

Change them in the commit of test 2, so the build always passes. None changes an amount it expects.

| Test | Change |
|---|---|
| `RentalFlowTests.A_return_2_days_late_charges_310_and_completes_the_rental` | The return goes to `HostAt("2030-06-20T12:00:00Z")` |
| `ReturnDateTests` (integration) `.A_return_sent_with_an_hour_has_the_amounts_status_and_sentence_of_its_day` | Not in the list of the issue. Both requests go to a host on the day sent, `HostAt($"{sent[..10]}T12:00:00Z")` |
| `BusinessDayTests.A_return_on_the_last_day_of_the_plan_at_22_00_is_on_time` | Not in the list of the issue. The three rows that charge 50 are dated the day after the end: the instant of the return becomes a column, `2027-01-03T01:00:00Z` for them and `2027-01-02T01:00:00Z` for the others |
| `ReturnDateTests` (unit) `.The_hour_of_a_return_changes_no_amount_and_no_status` | `today` is the day of the row, not 2 March |
| `ConcurrencyTests.One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once` | Not a later clock: a late rental accepts one date only, and this test needs 12 different amounts. Rent `Days15` (11 to 26 June) and date the returns 12 to 23 June |
| `IdempotencyTests`: `One_return_sent_many_times...`, `A_repeated_return_gets_the_first_settlement`, `The_same_key_on_two_addresses_is_two_keys` | Date 18 June in place of 20 June. They are about the key, so the late day is not needed and no host is added. The simulation in `An_endpoint_that_did_not_ask_for_it...` stays |

Read and found right as they are: the returns dated 18 June or `Today.AddDays(8)` in `AvailableAndPlansTests`, `DriverSignUpTests`, `PlateChangeRaceTests`, `RefusalSentenceTests`, `RentalCreationTripsTests`, `ListPagesTests`, `ReadWithoutRentalsTests`; `RentalPricingTests`, `RentalCreationTests`, `ExpectedRefusalLogTests`, `ServicesUseTheClockTests`. Another test that goes red is a finding, not a number to update.

### Scripts that register a return

- `perf/response-time.js` returns on the expected end: accepted, no change. `perf/outbox-baseline.js`, `MotorcycleRental/smoke-test.sh` and the workflows register no return.
- `MotorcycleRental/client-agent/charter.md`: no change. "Two days late" is asked of the simulation, and "then return the motorcycle" fixes no date. An agent that tries the late date meets the refusal as a customer would, which is what the session looks for. Say so in `result.md`.
- `docs/issues/004-dotnet10/scenario.mjs`: with no change, the refused late return would leave the driver with an active rental and break every step of the second rental. Keep `return: process, 2 days late` (`day(10)`), add after it `return: process, on the expected day` (`day(8)`), and date `return: process again` with `day(8)`.

### Characterization

Run the changed scenario on `main` (its build, with this `scenario.mjs`) and on the branch, building each before. `run.sh` drops the database it uses: run a copy that names disposable PostgreSQL and RabbitMQ containers with their own ports, as in `docs/issues/212-one-conversion/evidence/06-characterization.txt`, never the development ones, and not near midnight of Brasilia. The only differences expected, each explained in `result.md`:

| Step | `main` | Branch |
|---|---|---|
| process, 2 days late | 200, 310.00 | 409 AFTER |
| process, on the expected day | 409 "Rental is not active" | 200, 210.00 |
| the returned one, read again | day 10, 100.00 extra, 310.00 | day 8, no extra, 210.00 |

### Pages, in the same pull request

Each page with a version gains one and its note.

- `docs/process.md`: BR-20 says that a return is dated from the day it is registered up to the expected end or, when that has passed, on that day only, with the line of the new check.
- `docs/process/build.mjs`, note on `Gw_RentalActive`: "A return date before the start, before today or after the last day accepted is refused." Rebuild with `node docs/process/build.mjs`, look at the picture (the box is 140 by 90), and see that only the two files of `rental-return` differ.
- `docs/business-use-cases.md`, UC-11: extend the exception of the date before the day of the registration with "or after the expected end when that day is not today", in the same line, so the number of exceptions stays; "Today" names #266.
- `docs/requirements-specification.md`: FR-24 (the dates accepted) and FR-25 (the new refusal, with its line). Counts do not change.
- `docs/risk-analysis.md`: RK-28, the sentence about D47 gains "until #266: refused after the expected end, unless that day is today". RK-32, "a date after today stays accepted (D47)" becomes "up to the expected end (D136)", and the known limit gets smaller: a return can still be registered today with a later date up to the expected end, and days late after that are not charged. A dated line in section 6: accepted by decision until now, no row added. Ratings and counts do not change.
- `docs/test-plan.md`, RK-32: a date after the last day accepted is refused, the two time zones, and #266.
- `README.md` (Portuguese), the paragraph on the return. After "contado em Brasília", in place of what goes up to "dia seguinte.": "e uma data posterior ao fim previsto, a não ser que seja o próprio dia do registro: a locação já atrasada só aceita a data de hoje. A moto entregue num dia e registrada no seguinte é cobrada pelo dia seguinte." The sentence on the simulation stays. Check that the file is valid UTF-8.
- `docs/milestones.md`: D136 to D138; D47 gains "replaced in part by D136 (#266)".
- `docs/guide/testing.md`, Patterns: a test of a late return sends it to `ApiFixture.HostAt` on that day, because a date after the expected end is refused.
- `CLAUDE.md`: the counts of the suite in "Commands".
- `docs/roadmap.md`: `#266, #267, #268` in the row of Milestone 1 after #264; its estimate goes from 114h to 121h (M, S and L); a timeline line of 2026-12-29 with the three, saying where each comes from, and "Backlog: 124 issues".
- `docs/roadmap.html`: in `ISSUES`, after #264 and before #25, with `"m":1`: #266 (`backend`, `M`, `BDD + TDD`, the title of the issue); #267 (`infra`, `S`, `Verification`, "Publish the ports of the local Compose stack on the machine itself only"); #268 (`backend`, `L`, `TDD`, "Remove expired idempotency keys and sent outbox events after a time"). The label of the chart says 120 and the list has 121 today: it becomes 124. The three are open: `SNAPSHOT.closed` is not touched; #266 enters it when it closes. Open the page and look.
- `docs/roadmap-andamento.md`: the row and the section T46 of #266. #267 and #268 write their own.

`docker-compose.yml`, `smoke-test.sh`, `ci.yml` and `MotorcycleRental/perf/README.md` are not touched.

### Checks before merging

- `dotnet test MotorcycleRental/MotorcycleRental.sln`, output in `evidence/` with each red and each deliberate break; search the evidence for the path of the machine.
- `node docs/tools/check-artifacts.mjs`: 0 problems.
- `node docs/issues/001-diagnosis/check-references.mjs` for `docs/diagnosis.md`, `docs/process.md` and `docs/requirements-specification.md`. The lines of `Rental.cs` after 89 move, so their references to lines 92, 101, 104, 107 and 130 do too: read the printed lines, not only the count.
- `git diff --stat`: the source files mix line endings.

### At the public URL, after the deploy, by another session

`result.md` leaves this criterion open until then. All on one day of Brasilia, not near midnight:

1. `POST /api/admin/motorcycles`, `POST /api/drivers` (category A), `POST /api/rentals` with `Days7`; keep `expectedEndDate`, here E.
2. `POST /api/rentals/{id}/simulate-return` with E + 1 day: 200, additional 50.00, final 260.00. With `9999-12-31`: 400, "Return date is too far in the future".
3. `POST /api/rentals/{id}/return` with E + 1 day, and with `9999-12-31`: 409 both, with the new sentence.
4. `GET /api/rentals/{id}`: active, `returnDate` and `finalAmount` null.
5. `POST /api/rentals/{id}/return` with E: 200, completed, 210.00. It leaves no active rental behind.

A late rental needs a rental at least nine days old, so rows 8 and 9 are proven by the tests only.
