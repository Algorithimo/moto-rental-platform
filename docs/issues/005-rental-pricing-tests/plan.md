# Issue #5: plan

## Triage

Label `bdd+tdd`: the issue changes what a client of the API perceives (a return before the start is refused, the start date is no longer chosen by the client, the end date appears) and has many cases. So: scenarios first, then the test list. The approval steps of the `bdd-tdd` skill are recorded here instead of waiting, as the loop defines.

## Behaviour (BDD)

Dates are examples. A rental "created on 1 March" is created on 2026-03-01. Amounts in reais.

**Scenario 1: the total of each plan.** Given the plans of the statement, when a rental is created, then the daily rate and the total are: 7 days at 30 = 210; 15 days at 28 = 420; 30 days at 22 = 660; 45 days at 20 = 900; 50 days at 18 = 900.

**Scenario 2: a rental starts on the day after it is created.** Given a rental of the 7-day plan created on 1 March, then it starts on 2 March and its expected end is 9 March. *(changes: today the client chooses the start)*

**Scenario 3: whatever the client sends, the start is the day after.** Given a request to rent that carries no start date, when it is validated, then it is accepted. *(changes: today the start date is required)*

**Scenario 4: early return on the 7-day plan.** Given a 7-day rental that starts on 2 March, when the driver returns on 6 March (4 days used, 3 unused), then the charge is 4 x 30 = 120 plus a penalty of 20% of 90 = 18, total 138.

**Scenario 5: early return on the 15-day plan.** Given a 15-day rental that starts on 2 March, when the driver returns on 12 March (10 used, 5 unused), then the charge is 280 plus 40% of 140 = 56, total 336.

**Scenario 6: early return on the plans without penalty.** Given a 30, 45 or 50-day rental, when the driver returns 10 days early, then only the days used are charged (440, 700, 720) and the penalty is zero. *(rule confirmed by the owner at the LCO gate: the statement defines a penalty only for 7 and 15 days)*

**Scenario 7: return on the expected day.** Given a 7-day rental that starts on 2 March, when the driver returns on 9 March, then the total is 210, with no penalty and no additional amount.

**Scenario 8: late return.** Given the same rental, when the driver returns on 11 March (2 days late), then the total is 210 + 2 x 50 = 310. On the 50-day plan, 1 day late is 900 + 50 = 950.

**Scenario 9 (boundary): return on the first day.** Given the same rental, when the driver returns on 2 March, then no day is charged and the penalty is 20% of 210 = 42.

**Scenario 10 (error): return before the start.** Given the same rental, when a return is simulated or processed for 1 March, then it is refused with "Return date cannot be before the rental start date", and the rental stays active with nothing recorded. *(changes: today it is accepted and calculated on negative days)*

**Scenario 11: a processed return is recorded.** Given the same rental, when the return of 11 March is processed, then the rental is completed and stores the return date, the end date of its period (11 March), no penalty, an additional amount of 100 and a final amount of 310. *(changes: today the end date is never stored)*

**Scenario 12: a simulation changes nothing.** Given an active rental, when a return is simulated, then the rental is still active and has no return recorded.

**Scenario 13 (error): a rental is returned once.** Given a rental already returned, when a return is simulated or processed again, then it is refused with "Rental is not active".

Acceptance criteria and scenarios: "each rule in the challenge text has a named test" is scenarios 1, 2, 4, 5, 7, 8 and 11; "returning before the start is rejected" is 10; "the rental stores its end date" is 11.

## Test plan (TDD)

All unit tests, xUnit, no database, no HTTP, no clock: the creation date is a parameter of the rental. Order, simplest first:

| # | Test | Scenario | Starts |
|---|---|---|---|
| 1 | `Each_plan_has_its_daily_rate_and_total` | 1 | green: describes existing code |
| 2 | `Expected_end_is_the_start_plus_the_days_of_the_plan` | 2 | green |
| 3 | `Early_return_on_the_7_day_plan_charges_days_used_plus_20_percent_of_the_unused` | 4 | green |
| 4 | `Early_return_on_the_15_day_plan_charges_days_used_plus_40_percent_of_the_unused` | 5 | green |
| 5 | `Early_return_on_the_30_45_and_50_day_plans_has_no_penalty` | 6 | green |
| 6 | `Return_on_the_expected_day_charges_the_total_of_the_plan` | 7 | green |
| 7 | `Late_return_adds_50_for_each_extra_day` | 8 | green |
| 8 | `Return_on_the_first_day_charges_only_the_penalty` | 9 | green |
| 9 | `A_simulation_does_not_change_the_rental` | 12 | green |
| 10 | `A_rental_is_returned_only_once` | 13 | green |
| 11 | `Return_before_the_start_is_refused_and_nothing_is_recorded` | 10 | **red** |
| 12 | `A_processed_return_is_recorded_with_its_end_date` | 11 | **red** |
| 13 | `A_rental_starts_on_the_day_after_it_is_created` | 2 | **red** |
| 14 | `A_request_to_rent_needs_no_start_date` | 3 | **red** |

Tests 1 to 10 describe behaviour that exists, so they cannot start red. To show that they can fail, the rates, the penalty and the extra-day amount are changed on purpose, one at a time, and the tests that fail are recorded (`evidence/`). Tests 11 to 14 are one red, green, refactor cycle each, one commit per cycle.

## Learning note

- **Practice:** specification by example (the scenarios above, with real amounts) and TDD.
- **Alternative considered: property-based tests** for the pricing (for any plan and any return date, the final amount is never negative, and so on). Not chosen now: the statement gives the rule by examples, and the examples are what a reader checks against it. Worth revisiting once the examples exist.
- **Alternative considered: characterization only** (record what the code does and keep it). Not chosen: three behaviours here are wrong against the statement and the issue asks to fix them.

## Decisions taken under the standing instruction

- **xUnit v3** (`xunit.v3`), not the v2 package that the SDK template still generates: v3 is the line that receives new versions. The issue names xUnit; the version was open.
- **The start date leaves the request.** The test plan of the method already says "a rental created today starts tomorrow, whatever the client sends". The field is removed from the request; a client that still sends it is not refused, the value is ignored. The alternative, refusing a request whose date is not tomorrow, keeps a field that can only have one value.
- **The day of creation is a parameter of the rental** in the domain; the service passes today. The clock behind an interface is #6.
- **Return on the first day stays allowed** (scenario 9): the statement does not forbid it.
