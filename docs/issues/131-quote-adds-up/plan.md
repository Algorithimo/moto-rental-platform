# Issue #131: plan

Approach of the issue: **bdd+tdd**. A defect: first the test that reproduces it, then the fix.

## How it is today, and after

| Simulation on the 7-day plan | Today (base + penalty + additional vs final) | After |
|---|---|---|
| 3 days early | 120 + 18 + 0 = 138, final 138 | the same |
| On the expected day | 210 + 0 + 0 = 210, final 210 | the same |
| 2 days late | 270 + 0 + 100 = 370, final **310** | 210 + 0 + 100 = 310, final 310 |

The final amounts are right by the rule and do not change. The base amount of the answer was calculated apart from the rule, as "days used times the daily rate", which charges the extra days twice on paper: once at the daily rate and once as the extra-day charge. The characterization of the API already recorded 270, 100 and 310 since #4; nobody had added them up.

## Decision taken under the standing instruction

**The base amount is what is charged at the daily rate**: the days used on an early return, the days of the plan otherwise. So base + penalty + additional is always the final amount. It is calculated in the entity, next to the other parts, and the answer only shows it. Alternative: remove the field from the answer, which would break clients for no gain.

## Behaviour

1. **Late.** Given a rental of 7 days, when a return 2 days late is simulated, then the base amount is 210, the additional 100 and the final amount 310.
2. **Early.** Given the same rental, when a return 3 days early is simulated, then base 120, penalty 18, final 138.
3. **On the expected day.** Base 210, final 210.
4. **In every case** the base, the penalty and the additional amount add up to the final amount.

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `The_amounts_of_a_simulated_return_add_up_to_the_final_amount` (early, on the day, late) | Integration, through the API: the wrong number is made in the answer | Red on the late case |
| 2 | `The_base_amount_is_what_is_charged_at_the_daily_rate` (early, on the day, late; 7 and 15 days) | Unit, entity | Red (does not compile before the entity has the amount) |
| 3 | The pricing tests of #5 | Unit | Green, unchanged |
