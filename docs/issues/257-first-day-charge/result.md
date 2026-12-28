# Result of #257: at least one day is charged

## What was done

- `Rental.CalculateReturnValues`, shared by the simulation and the return, counts at least one day used. Base, penalty,
  final amount and the days of the simulation follow from it; the recorded date is still the day declared.
- `RentalService.SimulateReturnAsync` tells an early return with no penalty as early (D134).
- The records of the plan: API document, BR-19, the return diagram, FR-23 and FR-24, README, RK-02, D133 and D134 (D24
  replaced in part), RK-32 and the new RK-39, the roadmap pages.

## Proof of each acceptance criterion

| Criterion | Proof |
|---|---|
| Each plan, first day, the amount of the table; seen failing | `RentalPricingTests.Return_on_the_first_day_is_charged_as_one_day_used` (`evidence/01`) |
| Simulation and return give the same amounts | `RentalFlowTests.A_return_on_the_first_day_answers_and_stores_what_its_simulation_said` (`evidence/04`) |
| Base, penalty and extra days add up | The same test and `Return_after_the_second_day_costs_what_it_did` |
| The simulation says 1 day used | The same test (`totalDays`) |
| The second day costs what it did, and the same as the first | `Return_on_the_second_day_costs_what_it_did` (`evidence/02`) |
| Later days unchanged | `Return_after_the_second_day_costs_what_it_did` (`evidence/02`), characterization (`evidence/08`) |
| The recorded date is the first day | The tests of the first day |
| An early return with no penalty is told as early | `ReturnMessageTests` (`evidence/03`) |
| Refused returns as before | `Return_before_the_start_is_refused_and_nothing_is_recorded` and both `ReturnDateFloorTests`, no change to their refusals (`evidence/06`) |
| A completed rental keeps what it was charged | `RentalFlowTests.A_rental_completed_before_the_rule_is_read_with_the_amount_it_was_charged` (`evidence/04`) |
| Records updated, artifacts with 0 problems | `evidence/07` |
| Public URL: a rental of 30 days answers R$ 22.00 in both | **Open.** Checked after the merge and the deploy, by another session |

Whole suite: 519 unit and 473 integration, 0 failures (498 and 467 on `main`), `evidence/06`.

## Tests whose amounts changed

Each only because of the 7-day row of the table (penalty R$ 42 to R$ 36, final R$ 42 to R$ 66). No other test went red.

- `RentalPricingTests.Return_on_the_first_day_charges_only_the_penalty`: replaced by test 1 (days used 0 to 1)
- unit `ReturnDateFloorTests`, row `(10, 11, ...)`
- unit `ReturnDateTests`, row `(2, ...)`
- integration `ReturnDateTests`, row `2030-06-11T23:59:59`, with its sentence
- integration `ReturnDateFloorTests`, row `"2030-06-10", "2030-06-11"`

## What differs from the plan

- One test more than planned, `A_first_day_return_on_the_7_day_plan_is_told_with_its_penalty`, for the last sentence of
  scenario 5.
- The document test also reads the description of `totalDays`.
- The risk register on this branch has 38 rows: RK-38 is reserved for a parallel piece of work. Count again when both
  are in `main`.

## What was learned about the practice

The table of the issue as test data made the second day free to prove: the same rows serve both days. The amounts that
must not change start green, so each needed a deliberate break to show that it can fail.
