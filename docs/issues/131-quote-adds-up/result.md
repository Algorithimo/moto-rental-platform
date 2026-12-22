# Issue #131: result

## What was done

- The defect reported by the client agent was reproduced through the API: a return simulated 2 days late answered a base amount of 270 with a final amount of 310.
- The base amount is now calculated in the entity with the other parts: what is charged at the daily rate (the days used on an early return, the days of the plan otherwise). The answer shows it instead of calculating its own.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| For an early, an on-time and a late return, the amounts of the simulation add up to its final amount | `The_amounts_of_a_simulated_return_add_up_to_the_final_amount` (API) and `The_base_amount_is_what_is_charged_at_the_daily_rate` (entity, 7 and 15 days) |
| The final amounts are the same as before | The pricing tests of #5 pass unchanged; the characterization differs in one number, the base amount of the late simulation (`evidence/02-after-the-fix.txt`) |
| The test that reproduces the defect was seen failing before the fix | `evidence/01-defect-reproduced.txt` |

Suite: 105 unit and 32 integration pass.

## Root cause

The answer of the simulation calculated the base amount by itself, as days used times the daily rate, apart from the rule in the entity. On a late return the extra days are charged at the fixed extra-day charge, not at the daily rate, so the answer counted them twice. The number was in the characterization since #4 (270, 100, 310): it was recorded faithfully and never added up. A golden master keeps a wrong answer as carefully as a right one.

## What changed from the plan

Nothing.

## Risk register

RK-28: its second case, closed here.

## For the owner (nothing changed)

`totalDays` of the answer is the days used (9 on a return 2 days late), not the days of the plan; with the daily rate beside it, 9 times 30 still suggests 270. The description of the fields belongs to #133.
