# Issue #64: result

## What was done

- The defect was reproduced first, with tests that fire 12 requests together against a real PostgreSQL (`evidence/01-defect-reproduced.txt`).
- The owner chose among the options shown; the decision is [ADR 0006](../../adr/0006-concurrency.md).
- Two partial unique indexes on the active rentals (by motorcycle, by driver); a version on the rental row; one place, `UnitOfWork.CommitAsync`, that answers a unique violation or a version conflict as a business refusal.
- Three migrations, one per change of the model.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The options were compared, the owner chose, and the decision is in an ADR | `plan.md` (the comparison), ADR 0006 |
| Concurrent requests for one motorcycle: one rental, the others a clear business error | `Many_drivers_asking_for_one_motorcycle_at_the_same_moment_get_exactly_one_rental`: before, 12 rentals; after, 1, and 11 answers "Motorcycle is not available" |
| Concurrent requests from one driver: one rental | `One_driver_asking_for_many_motorcycles_...`: before, 10 to 12; after, 1 |
| Concurrent returns of one rental: one completes it | `One_rental_returned_many_times_...`: before, 12 accepted with 12 amounts; after, 1, and the stored amount is the one of that answer |
| A duplicate plate, company or licence number sent concurrently is refused as such | `One_plate_registered_many_times_...` and `One_company_or_licence_number_...`: before, most losers got "An error occurred while creating the driver"; after, all get "... already exists" |
| The concurrency tests run in the integration suite | `evidence/04-test-run.txt`: 99 unit and 24 integration pass; each cycle was run three times in a row (`evidence/02-red-to-green-cycles.txt`) |

## How the TDD went

- Red first, for every scenario but the plate (which already behaved, because the retry of the service runs the check again). Then four cycles, one commit each: motorcycle, driver, registrations, return. In each commit the test file holds only the scenarios already green, so every commit passes.
- The characterization of the API is identical to the one of #6 for responses, rows and the start with no broker; the schema gained the two indexes (`evidence/03-api-before-and-after.txt`).

## What changed from the plan

- The wording "already registered" of the issue was not used; the existing messages were kept, as recommended and accepted.
- A new exception of the domain, `ConcurrencyConflictException`, so that the application does not learn about EF Core (the architecture tests of #58 would refuse it).

## Risk register

RK-06, RK-07 and RK-26 are the risks that happened here, foreseen and now reproduced; their rows record the mitigation. Their probability is to be lowered at the review of the milestone.

## For the owner (nothing changed)

1. The messages of a refusal exist in two places (the service and `UniqueViolations`).
2. The losing request still answers 400, like every refusal of this API; 409 would say "conflict" more precisely. It belongs with the open question of the status codes (creation answers 200, not 201).
3. The migration of the version declares a column `xmin`; the provider knows it is a system column and creates nothing. Seen working: the suite applies the migrations to an empty database.

## What was learned about the practice

- Reproducing before choosing changed the conversation: "can happen" became "12 of 12", and one case thought broken (the plate) was shown to be fine.
- A concurrency test that only passes proves little; these were seen failing on the old code and were run three times per cycle to look for flakiness.
- Keeping every commit green with a test file that grows scenario by scenario kept `git bisect` usable.
