# Issue #5: result

## What was done

- A unit test project, `MotorcycleRental/tests/MotorcycleRental.UnitTests` (xUnit v3), in the solution: 15 tests named after the scenarios of `plan.md`, 24 cases with the data rows.
- Three behaviours changed, each asked by a test that failed first:
  - a simulation or a return dated before the start is refused, and nothing is recorded;
  - a processed return records the end date of the period;
  - a rental starts on the day after it is created. The start date left the request; a client that still sends one is not refused, the value is ignored.
- The rule that plans of 30, 45 and 50 days have no early-return penalty, confirmed by the owner at the LCO gate, is now fixed by a test.
- Documents that describe these behaviours follow: divergences 2, 3 and 5 of the process model are resolved and its two diagrams were rebuilt; FR-18, FR-24 and FR-25 are met (14 met, 5 partial, 15 planned); UC-10 exists in full; the README lost two divergences.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `dotnet test` passes | `evidence/03-test-run.txt`: 24 passed, 0 failed, 0 skipped |
| Each rule in the challenge text has at least one named test | `evidence/03-test-run.txt` lists the tests by name: plans and rates, start on the day after creation, expected end, penalty of 20% and of 40%, extra day at 50, end date recorded. **Limit**: these are the rules of rental and return. The rule that only category A rents and the rules of registration belong to the value objects and validators of #6 |
| Returning before the start date is rejected with a domain error | Test `Return_before_the_start_is_refused_and_nothing_is_recorded` (`evidence/02-red-green-cycles.txt`, cycle 1); through HTTP it answers 400 with the message (`evidence/04-api-before-and-after.txt`) |
| The rental stores its end date on return | Test `A_processed_return_is_recorded_with_its_end_date` (cycle 2); read back from the database through the API in `evidence/04-api-before-and-after.txt` |

## How the TDD went

- Tests 1 to 10 of the plan describe behaviour that existed, so they passed on their first run. They were then shown failing: seven changes made on purpose to the rule, one at a time, each failed the tests that name it (`evidence/01-characterization-tests-can-fail.txt`).
- Tests 11 to 14 were one red, green cycle each, with one commit per cycle and one refactoring commit (`evidence/02-red-green-cycles.txt`). Two of the reds are compilation errors: the test used a parameter or a constructor that did not exist yet.

## A defect found, and how

After the four cycles the unit tests were green. The characterization script of #4, run against the real API and database, showed a difference nobody intended: the start date of a new rental came back with a time zone offset. Cause: the day of creation now comes from the local clock (`DateTime.Today`), and the period kept that kind. It was introduced by the commit of cycle 3 of this branch, so no bisect was needed. A test reproduced it (cycle 5, red), the value object now keeps plain days of the calendar, and the script was run again: the only differences left are the intended ones.

Compared with the risk register: foreseen as RK-22 (a conclusion that holds in one place and fails when the code runs); the row carries the reference.

## What changed from the plan

- A fifth cycle, for the defect above.
- The scenario of #4 gained five steps and `run.sh` now refuses to start when PostgreSQL or RabbitMQ do not answer: one run recorded an empty file because the broker container was not accepting connections and the API stopped. Why that container stopped on two attempts was not found (its log was lost when the containers were removed); it started normally afterwards.

## Not done, and why

- The service takes the day from `DateTime.Today`, the local time of the server. The clock behind an interface is #6.
- No test at the level of the service or of HTTP: out of scope here, they are #7. The HTTP behaviour was observed with the characterization script, which is a record, not a test in the suite.
- `MotorcycleRental/docs/Guia_API.md` still shows a start date in the request. It was already marked in the README as not checked against the code.

## For the owner (nothing changed)

1. **How days are counted.** A 7-day rental that starts on day 2 expects the return on day 9, and a return on day 9 counts 7 days used. Returning on day 8 is "one day early". The statement does not say whether the last day is day 8 or day 9. The tests record what the code does; say if the business reads it differently.
2. **The start date in the request.** The original statement pointed to a reference API description that I could not read. If it requires a start date in the request, decision D23 has to be revisited.

## Decisions taken under the standing instruction

D22 (xUnit v3), D23 (the start date leaves the request), D24 (a return on the first day stays allowed), in `docs/milestones.md`.

## What was learned about the practices

- **Specification by example.** Writing the amounts forced the question of how days are counted, which no reading of the code had raised.
- **TDD on existing code.** Most tests could not start red. Changing the rule on purpose is a cheap way to see them fail, and it showed one test (`A_simulation_does_not_change_the_rental`) that none of the seven changes touched: it guards a behaviour those changes do not break.
- **Unit tests and a golden master see different things.** The defect lived in how a value is written to JSON; no unit test of the rule would have looked there.
