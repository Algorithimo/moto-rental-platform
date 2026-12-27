# Plan of #188: a change of plate passes when a rental of the motorcycle is created at the same moment

Approach: bdd+tdd

This plan is a proof of the planner agent, written from the text of the issue as it would be before the implementation. The fix is already in the code; where the code of today differs from the issue, a line says so under "The code today".

## Triage

- Label `bdd+tdd`, and it fits: the answer of the change of plate changes for an API client, with several cases (the two orders, the requests together, the delete).
- The issue is a defect, so the rule of `CLAUDE.md` "first write the test that reproduces it" comes before "simplest first" of the skill.
- Decided without waiting (the planner runs as an agent): the scenarios, the test list and the practice below are the recommended options, each with its reason.

## Practice

Specification by example for the behaviour, then test-driven development, with the defect procedure of `CLAUDE.md`: the reproducing test first, seen red; `git bisect` with that test to find the commit that introduced the gap, and `git blame` to say why; then the guard chosen by the owner on 2026-12-26, a lock of the row of the motorcycle (`SELECT ... FOR UPDATE`) taken by the change of plate, the delete and the creation of a rental.

The tests are integration tests against the real PostgreSQL: a fake repository has no lock, so a unit test would prove nothing about this rule.

## Alternatives considered

- **A row version on the motorcycle (optimistic concurrency, as the return of a rental in ADR 0006).** Not chosen: creating a rental does not write the row of the motorcycle, so its version does not change. It would work only if every rental also wrote the motorcycle, one more write on the happy path.
- **Serializable isolation for the three operations.** Not chosen: the loser gets a serialization failure that must be retried and translated, and every transaction that reads the motorcycle would have to run at that level to be seen.
- **Row lock (chosen by the owner).** The loser waits and then meets the sequential check, with its sentence and no translation. Its costs, from ADR 0006: it protects only the code that takes it, a wait needs a limit, and it adds trips to the database. The plan answers the first two with scenarios 5 and 6; the third is measured, not assumed (see "Other work").
- **Practice.** A characterization (golden master) was considered and dropped: its scenario walks one request at a time and cannot show a race.

## Behaviour (BDD)

Examples use the motorcycle `MOTO-001` with the plate `ABC1D23`, the new plate `DEF4G56` and one driver with licence A. The sequential refusal is 409 with the detail "Cannot update plate while motorcycle has active rentals" (`Motorcycle.UpdatePlate`).

1. **A rental created between the read and the save of the change (criterion 1)**
   Given `MOTO-001` with the plate `ABC1D23` and no rental
   When the administrator asks for the plate `DEF4G56` and, after the change read the motorcycle and before it saves, a rental of `MOTO-001` is stored
   Then the change answers 409 "Cannot update plate while motorcycle has active rentals", the stored plate is `ABC1D23`, and `MOTO-001` has one active rental.

2. **The change first, then the rental (criterion 2)**
   Given `MOTO-001` with the plate `ABC1D23` and no rental
   When the change to `DEF4G56` is saved and a rental of `MOTO-001` arrives while it is being saved
   Then the change answers 200 with `DEF4G56`, the rental answers 201, and the stored plate is `DEF4G56`.

3. **One after the other, as before (criterion 4)**
   Given `MOTO-001` with no rental, When the plate is changed, Then 200.
   Given `MOTO-001` with an active rental, When the plate is changed, Then 409 with the same sentence and the old plate stays.
   Given that rental returned, When the plate is changed, Then 200.

4. **The two requests together, many times (criterion 3)**
   Given 30 motorcycles and 30 drivers
   When, for each pair, the change of plate and the rental are sent at the same moment
   Then the rental answers 201; the change answers 200 or the 409 of scenario 1, never 500; the stored plate is the new one exactly when the change answered 200, and then its save began before the rental was stored; no session of the database is left waiting or inside a transaction.

5. **The delete while a rental is created (the same gap, asked by the issue)**
   Given `MOTO-001` with no rental
   When the delete and a rental of `MOTO-001` are sent at the same moment
   Then either the rental answers 201 and the delete 409 "Motorcycle cannot be deleted because it has rental records", or the delete answers 200 and the rental 404 "Motorcycle not found"; never a rental of a motorcycle that does not exist, never 500.

6. **A wait has an end (boundary of "no request left waiting")**
   Given another request that keeps `MOTO-001` for longer than three seconds
   When the administrator asks for the plate `DEF4G56`
   Then the change answers 409 with a sentence that says another request held the motorcycle and to repeat the operation, and the plate stays `ABC1D23`. The same for the delete and for the rental.
   Decision recorded: the limit is three seconds, the recommended option (long enough for a save, short enough for a client that waits); it goes into the ADR.

Not a scenario here: the status of a motorcycle deleted by another request (PA-32, out of scope).

## Test plan (TDD)

All integration, in `MotorcycleRental.IntegrationTests`, API in memory (`ApiFixture`), PostgreSQL 16 in a container, broker replaced, clock fixed. Refusals are read through `Support/Refusals.cs`. One test at a time, red, green, refactor.

| # | Test (named after the behaviour) | Scenario | Starts |
|---|---|---|---|
| 1 | `A_rental_stored_between_the_read_and_the_save_of_a_change_of_plate_refuses_the_change_and_keeps_the_old_plate` | 1 | red: today 200 and the new plate. The order is forced with `Support/AnotherRequestBeforeTheSave`. This is the check of `git bisect` |
| 2 | `One_after_the_other_the_plate_changes_before_and_after_a_rental_and_not_during_it` | 3 | green (behaviour that exists); shown failing by removing the check of `UpdatePlate` on purpose |
| 3 | `A_rental_that_arrives_while_a_plate_is_being_changed_waits_and_both_are_done` | 2 | red until the rental waits for the lock; the save of the change is held until the rental is seen waiting in the database |
| 4 | `A_change_of_plate_and_a_rental_sent_together_many_times_answer_as_in_sequence`, in `ConcurrencyTests` with `Together.RunAsync` | 4 | red some of the rounds before the guard; ends with the check that nothing is left open |
| 5 | `A_delete_and_a_rental_sent_together_many_times_answer_as_in_sequence`, in `ConcurrencyTests` | 5 | expected green if the foreign key already holds it; then shown failing on purpose |
| 6 | `A_change_of_plate_a_delete_and_a_rental_do_not_wait_for_ever_for_a_motorcycle_that_another_request_keeps` (one test for each operation) | 6 | red: with no limit the request waits until the test times out |

Notes on the order and the mechanics:

- Test 1 comes first because it reproduces the defect. Once the guard is a lock, the order it forces can no longer happen through the API: a rental played from inside the save of the change would wait for the lock that the change itself holds, and the test would wait for itself. Its green form therefore keeps the rental written and not committed by another connection (`Support/HeldTransaction`), sees the change waiting in the database, and commits. The red run with `AnotherRequestBeforeTheSave` is saved in `evidence/` before the test is rewritten.
- Unit tests: none new. The fake of the motorcycle repository gains the new method, which only runs the work; the unit tests of `MotorcycleService` stay green.
- Each guard is broken on purpose once (lock removed from the change, from the delete, limit removed) and the red output goes to `evidence/`.

Other work of the issue, not tests:

- `git bisect` and `git blame` with test 1; the origin and the reason go to `evidence/` and `result.md`.
- The ADR: a new one (recommended, so that ADR 0006 stays as decided), with the options not taken and the limit of the wait.
- The risk register (`docs/risk-analysis.md`): a risk nobody foresaw, a new row; then `node docs/tools/check-artifacts.mjs`.
- The whole suite and the characterization (`docs/issues/004-dotnet10/run.sh`), with the `diff` read.
- The lock adds trips to the database on the creation of a rental: count them before and after and run `response-time.yml` on `main` after the deploy.
- Criterion 5: at the public URL, scenario 3 by hand (register, change the plate 200, rent, change the plate 409, return, change the plate 200), output in `evidence/`.

## The code today

- The change of plate and the delete run inside `IMotorcycleRepository.WithLockedAsync`, as the issue asks; the decision is in a new ADR, 0011, not in ADR 0006.
- The creation of a rental takes no explicit lock (removed by #192): the foreign key of the insert meets the `FOR UPDATE` of the others, so the issue's "the creation of a rental reads the motorcycle with a lock" no longer describes the code.
- The delete was already kept by the foreign key before the lock (`ForeignKeyConflictTests`, #163), so scenario 5 was a gap already closed in the data.
- Tests 1 to 6 exist under other names in `PlateChangeRaceTests` and `ConcurrencyTests`; the risk register has the row RK-31.
