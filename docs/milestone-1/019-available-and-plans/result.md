# Issue #19: result

## What was done

- `GET /api/motorcycles/available`: the motorcycles with no active rental, through the repository query that already existed.
- `GET /api/rentals/plans`: the five plans with days, daily rate, total, penalty of an early return and charge per extra day.
- The prices left the private methods of `Rental` for one catalogue in the domain (`Domain/Pricing`); the calculation and the endpoint read it. No calculated value changed.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| Integration tests cover both endpoints, including a rented motorcycle not being listed | Met | `AvailableAndPlansTests`, 6 tests |
| Plan values come from the same place the rental calculation uses | Met | `RentalPlanCatalogTests`; changing one value in the catalogue breaks five tests of the calculation (`evidence/01-verification.txt`) |
| Verified at the public URL after the pipeline deploys it | Met on 2026-12-23 | With the database published (#18), `/api/motorcycles/available` listed a motorcycle just registered and `/api/rentals/plans` answered the plans, both 200 ([evidence](../018-managed-postgres/evidence/04-pipeline-and-running.txt)) |

Suite: 143 unit and 55 integration. The characterization gained the two routes and nothing else changed.

## How the work was done, and what the review found

An agent wrote the code and the tests in a copy of the repository, without access to GitHub or to the pages. The orchestrator read the whole diff, rebased it, ran the suite, broke the catalogue on purpose and ran the characterization. The review found nothing to change in the code. It found two things in its own checks: the first characterization ran a binary built from the deliberate break and showed a daily rate of 29 (now a known hurdle), and eleven line references of the pages to `Rental.cs` had moved.

## For the owner

- The penalty goes out as a percentage (`20` means 20%), and the plan as its name (`Days7`).
- The integration test of the plans compares the list with a rental, not with fixed numbers; the fixed numbers are in the unit tests of #5. Both are needed.
- Use case UC-08 stays "Planned" in the pages of the use cases: it includes the screen (#36).
