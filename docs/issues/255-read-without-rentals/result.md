# Result of #255: read a driver or a motorcycle without every rental it ever had

## What was done

- Reading a driver by id or by identifier, or a motorcycle by id, brings the record alone, in one statement. The licence photo uses the same reading.
- The change of plate reads, after the lock, the motorcycle with its active rental only (`WithLockedAsync`).
- The removal reads, after the lock and in one statement, the motorcycle alone and whether any rental of it exists (`WithLockedForRemovalAsync`). `Motorcycle.CanBeDeleted` was removed.
- PA-19 stays with no new guard, for the reason recorded in `docs/roadmap-andamento.md`.
- Records: RK-34, PA-19, T41, D129, a note in ADR 0011, the patterns in `CLAUDE.md`, the moved references of `docs/process.md` and `docs/diagnosis.md`, and #253 to #256 in the two pages of the roadmap.

## Proof

| Criterion | Proof |
|---|---|
| Seen failing before | `evidence/01-red.txt`: each of the six operations read three rentals |
| The four readings read no rental | `An_operation_on_one_record_reads_none_of_its_finished_rentals`, `Reading_one_record_makes_one_trip` |
| Plate reads at most the active one; removal reads none | The first test, `A_rented_motorcycle_with_...`, `A_removal_reads_the_motorcycle_and_asks_for_rentals_in_one_trip_after_the_lock` |
| Rented motorcycle refuses a new plate, seen failing | `A_rented_motorcycle_with_...`; break 1 in `evidence/02-deliberate-breaks.txt` |
| Finished rentals only: new plate accepted, removal refused by the check | `..._accepts_a_new_plate`, `..._is_not_removed_and_no_delete_is_sent`, `A_removal_that_waited_for_a_rental_...`; breaks 2 and 3 |
| ADR 0011 still holds, same trips of a rental's creation | Their tests pass and were not changed (`evidence/03-suite.txt`) |
| Same answers | The answers asserted in the new tests, the suite, and `evidence/04-characterization.txt` |
| Suite green and records | `evidence/03-suite.txt`: 498 unit and 467 integration, 0 failures |

No request to the public URL can show this change, because the answers are the same, so it is not checked there: the tests are its proof and everything goes in one pull request.

The CI of the pull request, the merge and the deploy had not happened when this was written.

## What changed from the plan

- The overrides of `GetByIdAsync` in the two repositories were removed, instead of losing their `Include`: without it they did what `BaseRepository.GetByIdAsync` does. One difference: a record the context already tracks is now returned with no statement.
- The characterization was run, at the request of the owner, from a copy of the script that names containers made for it.
- The trips of a removal include a savepoint and its release, which the plan did not list; the test names them.

## What was learned

- The foreign key refuses the removal with the same sentence as the check, so only the absence of a `DELETE` tells which guard refused.
- Counting the `Rental` objects built from rows (`IMaterializationInterceptor`) tells "asks whether one exists" from "reads them", which the text of the SQL does not.
- That interceptor is a singleton of EF Core: one instance for each test builds one internal service provider each, and EF Core fails after twenty. The review found it by adding cases. Reproduced here with 25 temporary cases, each on a host of its own (19 of 39 tests failed, answered 500, with `ManyServiceProvidersCreatedWarning` in the log); with one instance for the class, reset at the start of each test, the 39 passed. The temporary cases were removed.

Not measured: the effect on the time of a request. `IMotorcycleRepository.HasRentalsAsync` has no caller in the product, as before this issue; it was left.
