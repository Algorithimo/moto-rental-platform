# Plan of #257: charge at least one day when a motorcycle is returned on the first day

Approach: bdd+tdd

The label fits: the amount and the sentence a driver receives change, with a case for each plan.

## Practice

Specification by example: the table of the issue becomes the test data, with the amounts written as numbers and not calculated by the test. Then TDD, one test at a time, each seen failing with today's amounts.

How it is today:

- `Rental.CalculateReturnValues` is the only calculation. `SimulateReturn` and `ProcessReturn` both call it, so one change reaches both. It counts the days from the start to the return, which is 0 on the first day.
- `RentalService.SimulateReturnAsync` chooses the sentence by the amounts. An early return with no penalty falls into the last branch, "Return on expected date. No additional charges."

The change in the code, two places:

1. `Rental.cs`: the days used are never fewer than 1 (`Math.Max(1, ...)` where `actualDays` is calculated). Base, penalty, final amount and the number of days of the simulation follow from it. The recorded date comes from `returnDate`, not from the count, so it stays the first day.
2. `RentalService.cs`: a new branch, after the penalty and the extra charge and before the last one, when `result.ActualDays < (int)rental.Plan`: "Early return detected. No penalty will be applied; the days used are charged." The other three sentences keep their words.

No column, migration, setting or new mechanism. The lock, the version of the row and the idempotency key are not touched: a repeated return with the same key still replays its first answer, and a second return is still refused with "Rental is not active".

### Decisions taken in this plan

| Id | Decision | Why |
|---|---|---|
| D133 | A return on the first day counts as one day used, on every plan, and the penalty falls on the days left. By the owner, 2026-12-28. Replaces the part of D24 that charges only the penalty; the return stays allowed | On the plans with no penalty the first day cost nothing |
| D134 | The new sentence, as written above. "Early" is decided by the days used against the days of the plan, not by the amount of the penalty. Under the standing instruction | It keeps the opening words of the other early sentence, and stays right if a plan changes its penalty |

D135, PA-60 and PA-61 are not used. The future return date is recorded in RK-32 only, as the issue asks, and not repeated as an open point.

## Alternatives considered

- **A minimum amount only when the total would be zero.** Assessed as the issue asks, and not chosen by the owner: it is a second rule beside the count of days, and on the 7 and 15-day plans the first day would still not be charged as a day (R$42.00 and R$168.00).
- **Counting the start day as used in every return.** Changes the amount of every early return. Out of scope.
- **The minimum in the service, or in the simulation and in the return apart.** Two places for one price rule. The rule belongs to the entity.
- **A golden master alone** (the characterization of #4). Its scenario has no first-day return and only the 7-day plan, so it proves only that the rest did not change. It is used for that.

## Behaviour (BDD)

The rental is created on 10 June 2030 and starts on the 11th. The 7-day plan is expected back on the 18th.

1. **A return on the first day is charged as one day used, on each plan.** Given an active rental, when the driver simulates the return for 11 June and then returns on 11 June, then both answer the amounts below, the simulation says 1 day used, and the rental is stored as completed with these amounts and the return date 11 June.

   | Plan | Base | Penalty | Extra days | Final | Final today |
   |---|---|---|---|---|---|
   | 7 days | 30.00 | 36.00 | 0 | 66.00 | 42.00 |
   | 15 days | 28.00 | 156.80 | 0 | 184.80 | 168.00 |
   | 30 days | 22.00 | 0 | 0 | 22.00 | 0 |
   | 45 days | 20.00 | 0 | 0 | 20.00 | 0 |
   | 50 days | 18.00 | 0 | 0 | 18.00 | 0 |

   The answer of the return has no base amount. Its base is the final amount less the penalty and the extra days, and has to equal the base of the simulation.
2. **The second day costs the same as the first, and what it cost before.** Given a rental of each plan, when the return is on 12 June, then base, penalty and final are the ones of the table, with 1 day used.
3. **Any later day is unchanged.** Given a rental of each plan, when the return is on another day, then the final amount is the one of today:

   | Plan | Two days after the start | One day before the expected end | On the expected end | One day after it |
   |---|---|---|---|---|
   | 7 days | 90.00 | 186.00 | 210.00 | 260.00 |
   | 15 days | 201.60 | 403.20 | 420.00 | 470.00 |
   | 30 days | 44.00 | 638.00 | 660.00 | 710.00 |
   | 45 days | 40.00 | 880.00 | 900.00 | 950.00 |
   | 50 days | 36.00 | 882.00 | 900.00 | 950.00 |

   In every case base, penalty and extra days add up to the final amount.
4. **An early return with no penalty is told as early.** Given a rental of 30, 45 or 50 days, when the driver simulates a return on the first day or on the day before the expected end, then the sentence is "Early return detected. No penalty will be applied; the days used are charged."
5. **The other sentences do not change.** On the 30, 45 and 50-day plans, on the expected end: "Return on expected date. No additional charges." One day after it: "Late return detected. An additional fee of R$ 50.00 will be applied." On the 7-day plan, on the first day: "Early return detected. A penalty of R$ 36.00 will be applied."
6. **A refused return is refused as before.** When the return is dated 10 June, then it is refused with "Return date cannot be before the rental start date". When it is dated 11 June and registered on the 21st, then it is refused with "Return date cannot be before today. Send today's date or a later one". In both the rental stays active, with no return date and no amount.
7. **A completed rental keeps what it was charged.** Given a rental of 30 days completed on its first day before the change, stored with final amount 0, when it is read by its id and in the list of its driver, then both answer 0.
8. **An active rental created before the change follows the new rule.** Nothing about a return is stored while a rental is active, so its row is the same as the one of a rental created after. Scenario 1 proves it, with no test of its own.

## Test plan (TDD)

No new test double. Unit tests use `Support/Renting` and `FixedClock`; integration tests use `ApiFixture` with PostgreSQL in a container.

In this order:

| # | Test | Level and class | Starts |
|---|---|---|---|
| 1 | `Return_on_the_first_day_is_charged_as_one_day_used`: five plans, days, base, penalty and final of `SimulateReturn`; the same penalty and final after `ProcessReturn`; the recorded date is still the start date (scenario 1). Replaces `Return_on_the_first_day_charges_only_the_penalty` | Unit, `RentalPricingTests` | red |
| 2 | `Return_on_the_second_day_costs_what_it_did`: five plans, against the same numbers as test 1, so the two days are proven equal (scenario 2) | Unit, `RentalPricingTests` | green; shown failing by counting one day more in every return |
| 3 | `Return_after_the_second_day_costs_what_it_did`: the 20 amounts of scenario 3 and the sum of the parts | Unit, `RentalPricingTests` | green; shown failing by raising the minimum to 3 days and by changing the extra day |
| 4 | `An_early_return_with_no_penalty_is_told_as_early`: three plans, first day and day before the end (scenario 4) | Unit, `ReturnMessageTests` | red |
| 5 | `On_a_plan_with_no_penalty_the_expected_day_and_a_late_day_are_told_as_before` (scenario 5) | Unit, `ReturnMessageTests` | green; shown failing by using `<=` in the new branch |
| 6 | `A_return_on_the_first_day_answers_and_stores_what_its_simulation_said`: five plans, with the host on 11 June (`HostAt`); base, penalty, extra days, final, `totalDays` 1, stored row and date (scenario 1) | Integration, `RentalFlowTests` | green by then, because test 1 brought the change; shown failing with change 1 undone, which gives today's amounts |
| 7 | `A_rental_completed_before_the_rule_is_read_with_the_amount_it_was_charged`: complete it through the API, write final and penalty 0 in the row by SQL, read by id and in the list of the driver (scenario 7) | Integration, `RentalFlowTests` | green; shown failing by making the mapping answer another amount |
| 8 | The document says the rule: in the simulation and in the return, "a return on the start date counts as one day used"; the description of `totalDays` says "at least 1" | Integration, `ApiDocumentTests`, beside the lines of BR-19 | red |

Scenario 6 is already proven by `Return_before_the_start_is_refused_and_nothing_is_recorded` and by the two `ReturnDateFloorTests`; they must stay green with no change.

Tests whose amounts change, all because of the 7-day row of the table (penalty 42 to 36, final 42 to 66). `result.md` lists them, and any other test that goes red is a finding, not a number to update:

- `RentalPricingTests.Return_on_the_first_day_charges_only_the_penalty` (unit), replaced by test 1; also 0 days to 1
- `ReturnDateFloorTests` (unit), the row `(10, 11, 42, 0, 42)`
- `ReturnDateTests` (unit), the row `(2, 42, 0, 42)`
- `ReturnDateTests` (integration), the row `2030-06-11T23:59:59`, with its sentence (R$ 36.00)
- `ReturnDateFloorTests` (integration), the row `"2030-06-10", "2030-06-11", 42`

### Records, in the same pull request

- **API document** (XML comments): the bullet "Early return" of the simulation and of the return in `RentalsController.cs`, and `TotalDays` in `RentalReturnSimulationResponse.cs`. Extend the existing lines instead of adding new ones: `ApiDocumentTests` looks for the present words, and the pages cite lines 132 and 165 of the controller.
- `docs/process.md`: BR-19 gains the rule, with the line of `Rental.cs`. BR-21 does not change.
- `docs/process/build.mjs`: the note on `Task_Early` gains "The first day counts as one day used."; rebuild with `node docs/process/build.mjs`, and look at the picture. Only the two files of `rental-return` may differ.
- `docs/requirements-specification.md`: FR-23 and FR-24 say that at least one day is charged. Counts do not change.
- `README.md`, the paragraph on simulation and return (in Portuguese): a return on the first day charges one day, and the penalty, when the plan has one, falls on the rest. Check that the file is valid UTF-8.
- `docs/test-plan.md`: RK-02 says "first day of each of the five plans, charged as one day" and names #257.
- `docs/milestones.md`: D133 and D134; D24 marked "replaced in part by D133 (#257)". D47 does not change.
- `docs/risk-analysis.md`:
  - RK-32 gains the known limit: a driver can register today a return dated in the future (D47), which closes the rental at once, and days late after that are not charged; a return confirmed by the administrator would stop it; to be decided with the sign-in of Milestone 2. The rating does not change.
  - RK-39, new: the simulation tells the driver something false about a return (an early return with no penalty told as on the expected date). Product, traced to FR-23, not foreseen, fixed and kept by tests 4 and 5; probability 1, impact 2. Add its line to the history and update the stated count and the introduction. The parallel session may add RK-38: count again after updating from `main`.
- `docs/roadmap.html`, `docs/roadmap.md` and `docs/roadmap-andamento.md`: #257 in the list of issues, in the number of issues (label of the chart and backlog), in the closed ones, and a row of progress. The parallel session edits the same lines: take the numbers from `main` at the merge.

### Checks before merging

- The whole suite (`dotnet test MotorcycleRental/MotorcycleRental.sln`), output in `evidence/`, with the red of each test that starts red and of each deliberate break. Replace the local path in the outputs by `<repo>`.
- `node docs/tools/check-artifacts.mjs`: 0 problems. The reference checker for `docs/process.md`, `docs/diagnosis.md` and `docs/requirements-specification.md`, reading the printed lines, because `Rental.cs` and `RentalService.cs` may move.
- Characterization before and after, built each time: no difference expected. `run.sh` drops the database it uses, so run it only from a copy that names disposable PostgreSQL and RabbitMQ containers, as in `docs/issues/212-one-conversion/evidence/06-characterization.txt`, never against the development ones.
- `git diff --stat`: the source files mix line endings.

After the merge, by another session, at the public URL: create a rental of 30 days, simulate and return it dated on its start date (accepted on the day of creation, D47), and read R$22.00 in both answers, with 1 day in the simulation. `result.md` leaves this criterion open until then.
