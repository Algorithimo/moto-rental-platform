# Issue #6: result

## What was done

- The rules that depend on the current day no longer ask the system for it. `TimeProvider` is registered by the application layer, and one extension, `Today()`, gives the day. The driver and motorcycle validators and the three services receive the clock; `Driver` and `Motorcycle` receive the day as a parameter, as `Rental` does since #5.
- Unit tests of the three value objects (plate, company number, licence), of the three request validators, of the age and year rules in the entities, of the rule that only category A or AB rents, and of the three services using the clock. The suite went from 24 to 92 cases.
- A fixed clock and small fakes of the repositories, publisher, retry and storage, in `tests/MotorcycleRental.UnitTests/Support`.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `dotnet test` passes | `evidence/05-test-run.txt`: 92 pass. Build: `evidence/04-build.txt`, 0 errors, 13 warnings, as before |
| No domain or validator code calls `DateTime.Today` or `DateTime.Now` directly | `evidence/06-no-direct-clock.txt`: no match in `src`. The same file lists the audit timestamps that still read `DateTime.UtcNow`, on purpose |
| Exactly 18 years and next-year motorcycle are covered | `A_driver_who_turns_18_today_is_accepted`, `A_driver_one_day_short_of_18_is_refused` and the 29 February case, in the validator and in the entity; `A_year_from_1900_to_next_year_is_accepted` and `A_year_before_1900_or_after_next_year_is_refused`, in both. The clock of the tests is in 2030, so a rule that asked the system would fail them |

## How the TDD went

- Seven red, green cycles, one commit each (`evidence/02-red-green-cycles.txt`): the day in the time zone of the clock, the registration of the clock, the two validators, the driver, the motorcycle, the rental service. In five of them the red was a compilation error (a constructor that did not take a clock yet), which is the honest red of adding a parameter.
- The tests of existing behaviour started green and were shown failing by changing one rule at a time: 8 changes in the value objects (`evidence/01-...`) and 9 in the validators (`evidence/03-...`). Every change failed at least one test.
- The characterization of the API was run after the change and compared with the run that closed #5: responses, rows, schema and the start with no broker are identical (`evidence/07-api-before-and-after.txt`).

## What changed from the plan

- Nothing in the test list. The rule "only category A or AB rents", left to this issue by #5, was added to `DriverTests`.
- The commits were rewritten once before the push: the edits had changed the line endings of four files, so each commit showed the whole file as changed. The content of every commit is the same; only the endings were restored. Recorded under "Known hurdles".

## Not done, and why

- The check digits of the company number: out of scope by the issue, and no test showed the need.
- `DateTime.UtcNow` in audit timestamps and in the time of an event: they are not rules. If a test ever needs to fix them, the same clock can be passed.

## For the owner (nothing changed)

1. **Time zone of "today".** The day comes from the time zone of the machine that runs the API. A container runs in UTC by default: between 21:00 and midnight in Brasília the API would already be on the next day, and a rental created then would start one day later than the driver expects. The clock now makes this a one-line setting, but which zone the business uses has to be decided; the natural place is #15 (configuration per environment). Not in the risk register yet.
2. **A plate in lower case is refused by the request validator** (its pattern is case-sensitive), although the value object would accept and normalize it. The API answers 400 to `abc1d23`. Whether to accept it is a choice of behaviour.
3. **A birth date more than 100 years ago** is refused by the entity with the message "Driver must be at least 18 years old", and only there: the validator accepts it, so the answer comes from the exception path.
4. **The source files mix line endings** (LF and CRLF, some with a byte order mark). A `.gitattributes` would settle it, at the cost of one commit that touches many files.

## Decisions taken under the standing instruction

D25 to D28 in `docs/milestones.md`: the clock and where it is read; the time zone of "today"; fakes written by hand; check digits not verified and the removal of `Driver.GetAge`, which nothing called.

## What was learned about the practice

- With a parameter to add, the first red is the compiler. It still does the job of a red: it proves the test reaches the code that will change.
- Setting the clock of the tests years away from the real date turned "does this code use the clock?" into something a test answers. A clock set to today would pass even if the code ignored it.
- Tests of behaviour that already exists prove nothing until one sees them fail. Changing one rule at a time took two minutes and showed that every rule had a test watching it.
- The unit tests and the characterization answer different questions. Here the characterization was the one that said the API still answers the same after three constructors changed.
