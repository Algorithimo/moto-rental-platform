# Issue #206: plan

Approach: bdd+tdd

Triage: the label is `bdd+tdd` and the Approach section of the issue agrees. The driver gets another answer in several cases (a date before today, today, after today, the day the rental is created), so the behaviour is described first and the tests follow it. It is a defect: the first test is the one that reproduces it, and no production code is written before that test was seen red.

Planned by an agent with no shell: nothing below was run. Every "today answers" is a reading of the code and stays a claim until test 1 runs.

## How it is today, and after

| | Today (read in the code) | After |
|---|---|---|
| What the return knows about the day | Nothing. `Rental.ProcessReturn(returnDate)` (`Rental.cs:79`) receives only the declared date; `RentalService.ProcessReturnAsync` (`RentalService.cs:194`) has the clock and does not ask it. The creation does: `Rental.Create(..., createdOn: _clock.Today())` | `ProcessReturn` receives the day of the business as a second parameter, from `_clock.Today()`, as the creation does |
| The only lower limit | The start of the rental (`Rental.cs:98`, "Return date cannot be before the rental start date") | The start of the rental, then the day of the business |
| A late rental returned with a past date | Accepted and charged by the declared date: a rental expected back on 18 June, returned on the 21st and declared as the 18th, pays 210.00 instead of 360.00 | Refused with 409; the rental stays active, with no return date and no final amount |
| A return dated today or later | Accepted | Accepted, same amounts (D47 stands) |
| The simulation | Any date from the start on | The same: `SimulateReturn` keeps its one parameter |

## Decisions taken without waiting

The plan does not wait for the owner, so each choice is recorded with its reason. They go to the list of `docs/milestones.md` with the result, to be confirmed at the gate.

| # | Decision | Reason | Not chosen |
|---|---|---|---|
| 1 | The scenarios are a table of examples (date declared, day of the business, answer, amount), with a few sentences around it | The note "Before starting" of the issue asks to assess it. The rule has two inputs and one outcome; each row becomes one `[InlineData]`, and a missing boundary shows as a missing row | One Given/When/Then paragraph per case: twelve paragraphs that differ in two dates |
| 2 | The rule lives in the entity: `ProcessReturn(returnDate, today)` refuses; the service supplies `_clock.Today()` | The issue asks for it, and it is the pattern of the repository: an entity receives the day as a parameter, so the rule is tested without a clock | A rule in `ProcessReturnRequestValidator` with the clock: it would answer 400 by field, another status than the refusal before the start, and put a business rule outside the domain |
| 3 | The answer is the one of the refusal before the start: `InvalidDomainOperationException`, kind `Refusal`, 409 with the sentence in `detail` | Asked by the issue; no new status in the document or in `EveryEndpointTests` | 400 with `errors.returnDate` |
| 4 | When a date is before the start and before today, the sentence of the start is given | Every answer that exists today stays as it is, the characterization included (its two refusals send today's date to a rental that starts tomorrow). Before the start of a rental the floor of today can never be the only rule broken | The floor first: it would change the sentence of existing refusals for no gain |
| 5 | The sentence is fixed: `Return date cannot be before today. Send today's date or a later one` | The smallest change that says what happened and what the driver can do (#181). A sentence with the day in it needs a format that does not follow the culture of the machine, and is stale when a refusal is replayed by its `Idempotency-Key` on the next day | `Return date cannot be before today, 2030-06-21. ...`: clearer for a client in another time zone; see the doubts |
| 6 | The simulation is not touched: no new parameter, no new refusal | Out of scope by the issue: it is a quote for a date the driver chooses (FR-23) | One rule for both |
| 7 | No new identifier in the artifacts: FR-25 gains the case and BR-20 the sentence about the day | The issue says "update the requirement, the business rule"; the counts (FR 34, BR 22) and the traces stay | A new BR-23 and FR-35: cleaner to read, costs the counts and the traces of three pages |
| 8 | The risk is a new row, RK-32, "not foreseen", found by the security audit of Milestone 1 | RK-28 is input that no validator covers; here the input is valid and the rule did not exist. RK-08 is the date before the start, closed by #5 | One more case of RK-28 |

## Consequences the owner has not seen yet

To be stated in `result.md` and shown at the next stop:

- **A motorcycle handed back on one day and registered on the next is charged for the next day.** Example with the rental of the scenarios (expected back on 18 June 2030): handed back on Friday 21 June and registered on Saturday 22 June, the date 21 June is refused, and the return registered on the 22nd charges 410.00, not 360.00 (one extra day, 50.00). On an early return the cost of the lost day is smaller (one daily rate more, less its share of the penalty). Nobody can declare the true earlier day: the API has no caller it could trust for that until #28 and #29.
- The same happens across midnight of Brasilia: a return sent at 00:05 cannot be dated the day before.
- A client in a time zone west of Brasilia, late in its evening, sends its own "today" and is refused, because the day of the business has already changed. The document of the API states the time zone; the sentence does not state the day (decision 5).
- Step 5 of the public demonstration still works in one visit: a date after today is accepted (D47).

## Practice

Specification by example with a table of examples, then test-driven development along the path of a defect of this repository:

1. The test that reproduces the defect, through the API, seen red, its output kept in `evidence/` (searched for the path of the machine before it is committed: hurdle of #185).
2. The cause proven before the fix: `git blame` and `git log -S "ProcessReturn"` on `Rental.cs` and `RentalService.cs`. The expected finding is an omission since the first version of the return (it never received the day), in which case there is no commit to bisect to; `git bisect` runs only if the log shows a floor that once existed. What was found goes to `evidence/02-origin.txt`.
3. One test at a time, red, green, refactor, one commit per cycle on a build that passes.
4. A test of behaviour that already exists (dates from today on, the simulation) starts green and is then seen failing against a deliberate break.

If test 1 does not go red, the work stops there: the issue is closed with that output as evidence and no code changes (first acceptance criterion).

## Alternatives considered

| Alternative | Why not |
|---|---|
| Ignore the declared date and close every return on the day of the clock | Closes the gap for good, future dates included, but it undoes D47 (no return on the day of the rental, the demonstration cannot walk step 5 in one visit) and the statement that the driver informs the date. Out of scope |
| Accept the past date and charge by the later of the two (declared, today) | The driver is charged for a day that was not sent, and the stored end date differs from the request. The issue asks for a refusal |
| The rule in the request validator | Decision 2 |
| Property-based tests over (date, day) | No such library in the solution; the rule is one comparison and the table holds its boundaries (the day before, the day, the day after; before and after the expected end; the start) |
| A Gherkin runner for the table | A separate decision with an ADR (`CLAUDE.md`); xUnit theories carry the rows |
| Prove the two time zones in a unit test only | The pattern of #180 asks for the proof through the API with two zones, because one of them may be the zone of the machine; the unit level already has `BusinessDayTests` for the clock itself |
| An upper limit for a mistyped year | Out of scope; not chosen by the owner in #130 |

## Behaviour (BDD)

The rental of every example: plan of 7 days (30.00 a day, 210.00 in total, penalty of 20% of the unused days, 50.00 for each extra day), created on Monday 10 June 2030, so it starts on 11 June and is expected back on 18 June. "Day of the business" is the day the return is registered, in the time zone of the business. "Today (code)" is what the code answers before the change, as read; row 2 is the defect.

### Table of examples: the return

| # | Day of the business | Date declared | Today (code) | After |
|---|---|---|---|---|
| 1 | 21 June (3 days late) | 17 June, before the expected end | accepted, 186.00 | refused: "Return date cannot be before today. Send today's date or a later one"; the rental stays active, with no return date and no final amount |
| 2 | 21 June | 18 June, the expected end | accepted, 210.00 | refused, as row 1 |
| 3 | 21 June | 20 June, after the expected end, the day before today | accepted, 310.00 | refused, as row 1 |
| 4 | 21 June | 11 June, the start | accepted, 42.00 | refused, as row 1 |
| 5 | 21 June | 10 June, before the start | refused: "Return date cannot be before the rental start date" | the same refusal, same sentence |
| 6 | 21 June | 21 June, today | accepted: 3 extra days, additional 150.00, final 360.00, completed | the same |
| 7 | 21 June | 22 June, after today | accepted: 4 extra days, additional 200.00, final 410.00 | the same |
| 8 | 15 June (during the plan) | 14 June | accepted, 114.00 | refused, as row 1 |
| 9 | 15 June | 15 June, today | accepted: 4 days used, penalty 18.00, final 138.00 | the same |
| 10 | 10 June (the day the rental is created) | 11 June, the first date after today | accepted: no day used, penalty 42.00, final 42.00 | the same |
| 11 | 10 June | 20 June | accepted: additional 100.00, final 310.00 | the same |
| 12 | 10 June | 10 June, today, and 9 June | refused: "Return date cannot be before the rental start date" | the same refusal, same sentence |

### Table of examples: one instant, two time zones

The instant is 2030-06-22T01:00:00Z: 22:00 of 21 June in Brasilia, 10:00 of 22 June in Tokyo. The date declared is `2030-06-21`.

| # | `Business:TimeZone` | Day of the business | After |
|---|---|---|---|
| 13 | `America/Sao_Paulo` | 21 June | accepted: final 360.00 |
| 14 | `Asia/Tokyo` | 22 June | refused, as row 1 |

### Table of examples: the simulation (nothing changes)

Day of the business 21 June. Nothing is stored in any row.

| # | Date declared | Today (code) and after |
|---|---|---|
| 15 | 17 June | 186.00, "Early return detected. A penalty of R$ 6.00 will be applied." |
| 16 | 18 June | 210.00, "Return on expected date. No additional charges." |
| 17 | 20 June | 310.00 |
| 18 | 21 June | 360.00 |
| 19 | 22 June | 410.00 |
| 20 | 10 June | refused: "Return date cannot be before the rental start date" |

### Scenarios

1. **The defect: a late return declared with a past date.** Given the rental expected back on 18 June, and the day of the business is 21 June, when the driver returns it declaring 18 June, then the return is refused with the sentence of row 1, and the rental read again is active, with no return date and no final amount. (Rows 1 to 4 and 8: the same for a date before the expected end, after it, on the start, and when the rental is not late.)
2. **A late return dated today.** Given the same rental on 21 June, when it is returned declaring 21 June, then it is completed and charged 210.00 plus 3 extra days: 360.00. (Row 6.)
3. **A return dated after today.** Given the same rental on 21 June, when it is returned declaring 22 June, then it is charged 410.00, as before. And on the day the rental is created, 10 June, a return declaring 11 June or 20 June is accepted and charged as before. (Rows 7, 10, 11.)
4. **Before the start is still told as before the start.** Given the rental, when a return declares a date before 11 June, on any day of the business, then the refusal is the one of the start. (Rows 5 and 12.)
5. **Today is the day of the business.** Given the rental and one instant, 2030-06-22T01:00:00Z, when a return declares 21 June to an API whose business is in Brasilia, then it is accepted; when the business is in Tokyo, then it is refused. (Rows 13 and 14.)
6. **The simulation is a quote for any date.** Given the rental on 21 June, when a return is simulated for a date before today, today or after today, then the answer is the one of before the change, and nothing is stored. (Rows 15 to 20.)
7. **The document says it.** Given the published document of the API, when a client reads `POST /api/rentals/{id}/return`, then the description and the answer 409 say that a date before today is refused and in which time zone today is counted; `simulate-return` does not say it.

Acceptance criteria against scenarios: seen failing, scenario 1 (test 1); refused before and after the expected end, scenario 1 (rows 1 and 3); dated today, scenario 2; after today and on the day of the creation, scenario 3; two time zones, scenario 5; the simulation, scenario 6. The risk register and the public URL are in "Verification besides the tests".

## Test plan (TDD)

(U) is a unit test, with no container: the entity receives the day as a parameter, the service gets `FixedClock` and the fakes of `Support/`. (I) is an integration test: the API in memory against the PostgreSQL container of `ApiFixture`, no broker (`Messaging:Provider` is `None`); the clock is the only thing replaced.

How an integration test moves the day: the rental is created by the client of the suite, whose clock is 10 June 2030; the return is sent to a second host on the same database, made by `ApiFixture.NewHost` with a `FixedClock` at the instant of the example, in the zone that the start of the API registered. `BusinessDayTests.HostAt` already does exactly this and is private: move it to `Support/` when the new class needs it, do not copy it.

| Order | Test | Level | Rows | Starts |
|---|---|---|---|---|
| 1 | `A_late_rental_returned_with_a_date_before_today_is_refused_and_stays_active` (new class `ReturnDateFloorTests`): asserts 409 through `AssertRefused` and the stored row (active, `ReturnDate` and `FinalAmount` null) | I | 2 | Red: expected 409, got 200 with 210.00. Output to `evidence/01-red.txt`. Not red: stop, close with the evidence |
| 2 | `A_return_dated_before_the_day_it_is_registered_is_refused_and_nothing_is_recorded` (theory, in `Domain/ReturnDateTests` or beside it) | U | 1, 2, 3, 4, 8 | Red: does not compile until `ProcessReturn` takes the day; then red on the assertion; then green |
| 3 | `A_return_dated_on_the_day_it_is_registered_or_later_is_charged_by_its_date` (theory) | U | 6, 7, 9, 10, 11 | Green once it compiles; broken on purpose with `<=` |
| 4 | `A_return_before_the_start_is_told_about_the_start_even_when_it_is_before_today` | U | 5, 12 | Green; broken on purpose by checking the floor first |
| 5 | `The_rental_service_refuses_a_return_dated_before_the_day_of_its_clock` (`ServicesUseTheClockTests`; kind `Refusal`, the rental of the fake still active) | U | 2, 6 | Red while the service gives the entity anything but `_clock.Today()` |
| 6 | Test 1 again | I | 2 | Green |
| 7 | `A_return_is_refused_or_charged_by_its_date_and_the_day_of_the_business` (theory: the answer and the stored row of each example) | I | 1 to 12 | Green after 2 to 5; broken on purpose by removing the floor |
| 8 | `For_one_instant_a_date_is_today_in_Brasilia_and_yesterday_in_Tokyo` | I | 13, 14 | Green; broken on purpose by asking the system clock |
| 9 | `A_simulated_return_answers_as_before_whatever_the_day_of_the_business` (theory; nothing stored) | I | 15 to 20 | Green before any change: write it right after test 1, so it holds the simulation while the entity changes. Broken on purpose by giving the floor to the simulation |
| 10 | `ApiDocumentTests`: one more `Expect` for the return ("before today is refused", with the time zone of that test, `Asia/Tokyo`), and that the description of the simulation does not carry it | I | scenario 7 | Red; green with the XML comments of `RentalsController.ProcessReturn` (the line in the remarks and the text of the 409), written with `{{businessTimeZone}}` |
| 11 | The whole suite: `dotnet test MotorcycleRental/MotorcycleRental.sln` | all | | Green; output to `evidence/` |

Existing tests the change touches:

- The unit tests that call `ProcessReturn` stop compiling and receive the day: `RentalCreationTests` (2 calls), `RentalPricingTests` (4), `Domain/ReturnDateTests` (3). Each gives a day on or before the date it returns, so none changes what it proves.
- No existing integration test should change: the suite runs on 10 June 2030 and every return it sends is dated 11 June or later; the rows of `BusinessDayTests.A_return_on_the_last_day_of_the_plan_at_22_00_is_on_time` were read one by one and none is before the day of its host; the refusals before the start keep their sentence (decision 4). A test that goes red here is a finding, not a test to adjust.
- `RentalCreationTripsTests` is not concerned: the return gains no trip to the database.

Deliberate breaks, one at a time, with the tests that must go red, kept in `evidence/04-deliberate-breaks.txt`: the floor removed (1, 2, 7, 8); `<=` in place of `<` (3, 7); the floor checked before the start (4, 7); the service asking `DateTime.Today` (5, 7, 8); the floor applied to the simulation (9).

Source files mix line endings and byte order marks: edit byte for byte and read `git diff --stat` after each change (hurdles of #6 and #64).

## Verification besides the tests

| What | How | Evidence |
|---|---|---|
| The defect | Test 1 before the change | `01-red.txt` |
| Where it came from | `git blame`, `git log -S` | `02-origin.txt` |
| The suite | `dotnet test MotorcycleRental/MotorcycleRental.sln` | `03-suite.txt` |
| Deliberate breaks | As listed above | `04-deliberate-breaks.txt` |
| No answer of the walked path changed | `bash docs/issues/004-dotnet10/run.sh net10.0 before` on the commit before the change and `... after` on the last one, after a build; `diff` empty. The scenario returns two days late with a date after today and sends today's date to a rental that starts tomorrow, so it does not reach the new refusal: it proves only that nothing else moved | `05-characterization.txt` |
| References | `RentalsController.cs`, `Rental.cs` and `RentalService.cs` change, and `docs/process.md`, `docs/requirements-specification.md` and `docs/diagnosis.md` cite them by line (22 references to the three files): `node docs/issues/001-diagnosis/check-references.mjs <page>` for each page, the printed lines read against the text | `06-references-and-artifacts.txt` |
| Artifacts | `node docs/tools/check-artifacts.mjs`, 0 problems, RK 32 | the same file |
| The refusal at the public URL | See below | `07-public-url.txt` |

Pages to update in the same pull request:

- `docs/requirements-specification.md`: FR-25 gains "or a return dated before the day it is registered (#206)", with the line of the entity; FR-24 points to the rule.
- `docs/process.md`: BR-20 says that a return is dated on the day it is registered or later, in the time zone of the business, so the extra days run at least up to that day; the references by line of `Rental.cs`.
- `docs/process/build.mjs`: the note of P4 that says "A return date before the start of the rental is refused" gains the new refusal; rebuild with `node docs/process/build.mjs`.
- `docs/business-use-cases.md`: UC-11 gains the exception; UC-10 does not.
- `README.md` (in Portuguese; check that the file is valid UTF-8 after the edit): the line of the return says that a date before the day of the registration is refused, in the day of Brasilia, and that the simulation takes any date from the start on.
- `docs/risk-analysis.md`: the row RK-32 (proposed: Product, probability 3 because it was simply true of the code, impact 2, 6 High, to re-rate at the review of the milestone now that a test keeps it), the totals by level and by category, the dated note, "Counts by identifier: RK 32". A high risk has a row in section 4 of `docs/test-plan.md`.
- `docs/milestones.md`: the decisions of this plan, and the consequences listed above, to confirm.
- `docs/roadmap.html` and `docs/roadmap.md`: #206 in the list and, when closed, in `SNAPSHOT.closed`.
- `CLAUDE.md`: under "Patterns", that the day a return is registered is a parameter of the entity, as the day of the creation is.

### The refusal at the public URL

A rental created today starts tomorrow, so on the day of its creation, and on the next, every date before today is also before the start and gets the old sentence. The new refusal can be seen only on a rental created at least two days of Brasilia before the check.

1. On the first day of the work, before any code: at the public URL, register one motorcycle, sign up one driver and rent for 7 days. Keep the three ids in `evidence/07-public-url.txt`. Nothing of this depends on the change.
2. After the deploy, and from the second day after step 1: send the return declaring the start date of that rental. Expected: 409 with the sentence of row 1. Read the rental: active, no final amount.
3. Send the return declaring today (the day of Brasilia): 200, completed. It also leaves no active rental behind.

If the pull request is ready before the second day, the criterion waits for the calendar and nothing else: say so to the owner instead of declaring it met. An active rental at least two days old, whose id is in the `evidence/` of an older issue, serves in place of step 1.
