# Issue #19: plan

Approach of the issue: **bdd+tdd**. Done before #18 by the owner's choice of 2026-12-22 (D64), by an agent in its own copy of the repository; reviewed, run again and documented by the orchestrator.

## Behaviour

1. **No motorcycle.** Given no motorcycle registered, when the driver asks for the available ones, then the list is empty.
2. **A free motorcycle.** Given a motorcycle with no rental, then it is listed.
3. **A rented motorcycle.** Given two motorcycles, one with an active rental, then only the other is listed.
4. **A returned motorcycle.** Given a motorcycle whose rental was returned, then it is listed again.
5. **The plans.** When the driver asks for the plans, then the five come in order of days, each with its days, daily rate, total, the penalty of an early return as a percentage (20, 40, 0, 0, 0) and the charge per extra day (50).
6. **What is shown is what is charged.** Given the 15-day plan as shown, when a rental of that plan is created, then its daily rate and total are the ones shown.
7. **One source.** The rental calculation and the list read the same catalogue; a plan that is not in it is refused as "Invalid rental plan".

## Test plan

| # | Tests | Level | Started |
|---|---|---|---|
| 1 | `RentalPlanCatalogTests` (13 cases: the five plans, the catalogue against the enum, each plan's terms, a rental priced with them, an unknown plan) | Unit | Red: the catalogue did not exist (it did not compile) |
| 2 | `AvailableAndPlansTests` (6: scenarios 1 to 6) | Integration, real database | Red: 6 of 6 failed before the endpoints |

## Decisions the issue left open

Routes `GET /api/motorcycles/available` and `GET /api/rentals/plans`; the available list has the shape of the administrator's list; the catalogue is `Domain/Pricing`; the order of the available list is the one of the existing query (by model).
