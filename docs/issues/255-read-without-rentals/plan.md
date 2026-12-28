# Plan of #255: read a driver or a motorcycle without every rental it ever had

Approach: tdd

## Practice

TDD for a defect: the first test reproduces it and is seen red on the code as it is. No answer of the API changes, so there are no business scenarios (BDD skipped, as the label says). The two rules that lean on the rentals that were read (BR-05, plate; BR-06, removal) are held by tests written green before the change and seen failing by a break on purpose.

### Today

- `DriverRepository.GetByIdAsync` and `GetByIdentifierAsync`, and `MotorcycleRepository.GetByIdAsync`, include all the rentals. `WithLockedAsync` calls that same `GetByIdAsync` after the lock.
- `Motorcycle.UpdatePlate` and `Motorcycle.CanBeDeleted` look at the rentals in memory. With none read, the first accepts a rented motorcycle and nothing in the database refuses it. The second lets the delete go to the foreign key, which refuses it with the same sentence, so an answer alone does not tell which of the two refused.

### The change

| Where | What |
|---|---|
| `DriverRepository`, `MotorcycleRepository` | `GetByIdAsync` and `GetByIdentifierAsync` lose the `Include`. The photo uses `GetByIdAsync`, so it needs nothing else |
| `IMotorcycleRepository.WithLockedAsync` | Same signature. After the lock it reads the motorcycle with its active rental only (`Include` with the filter that `RentalRepository.WithPartiesAsync` already uses). Used by the change of plate, whose service does not change |
| `IMotorcycleRepository.WithLockedForRemovalAsync<T>(Guid id, Func<Motorcycle?, bool, Task<T>> work)` | New. After the same lock, one statement brings the motorcycle alone and whether any rental of it exists (`Any`). Used by the removal |
| `MotorcycleRepository` | The transaction, the lock and its limit stay in one private method that receives the reading; the two public ones differ only in it. The reading stays a statement of its own, after the lock (ADR 0011) |
| `MotorcycleService.DeleteAsync` | Refuses when told that a rental exists, with the same sentence |
| `Motorcycle.CanBeDeleted` | Removed: with the rentals not read it would always say yes |
| Comments | `WithLockedAsync` and `GetByIdAsync` say which rentals come with the record |
| `Fakes.cs` | `FakeMotorcycles.WithLockedForRemovalAsync` answers from the rentals of the item in memory |

### Choices

1. **Two locked readings, and the one with the old name stays safe for BR-05.** Who calls `WithLockedAsync` and changes a plate cannot forget the active rental; who removes is handed the fact and cannot forget to ask.
2. **The removal asks in the same statement as the motorcycle**, not with `HasRentalsAsync` in a second one: a trip costs about 14 ms at the published API and would be made with the lock held.
3. **Item 6 (PA-19): recorded as acceptable, with no new guard.** `Rental.Create` is called in one place of the product, `RentalService`, inside `WithPartiesAsync`, which reads the active rentals and has a test for it (`Of_the_rentals_of_the_driver_and_of_the_motorcycle_only_the_active_ones_are_read`). If another reading were used by mistake, the unique indexes of ADR 0006 refuse the second active rental. The plate has no such guard in the database, so its protection is choice 1 and test 3.

## Alternatives considered

| Alternative | Why not |
|---|---|
| One reading, with a limit on how many rentals it brings (the one the issue asks to assess) | The removal would know of a rental only by accident of the cut, and the plate needs the active one, which a cut may leave out |
| `WithLockedAsync` gives the motorcycle alone and each service asks what it needs | One more trip under the lock, and BR-05 leaves the entity or depends on a call that can be forgotten |
| `WithLockedAsync` with the active rental for both, plus `HasRentalsAsync` | The removal would read the active rental, which the criteria refuse, and make one more trip |
| The entity throws when its rentals were not read | Closes PA-19 for good, but depends on how EF Core fills a collection that starts null, and breaks tests that rent with a motorcycle read alone (`ListPagesTests.RentAsync`). Too much for a case the indexes already refuse |
| Golden master (`run.sh`) alone as the proof that the answers are the same | As versioned it drops the development database, which may not be touched, and its scenario does not ask for every refusal. The tests below assert the answers; the owner asked for the characterization too, run from a copy that points to containers made for it (`evidence/04-characterization.txt`) |

## Test plan (TDD)

New class `ReadWithoutRentalsTests` (integration, PostgreSQL in the container of `ApiFixture`). Rows: one driver and one motorcycle with three finished rentals between them, stored as `ListPagesTests` does; the tests that say so add one active rental. Two observers on a host of `ApiFixture.NewHost`: `DatabaseTrips`, which exists, and `RentalsRead` (new, in `Support/`), an interceptor that counts the `Rental` objects EF Core builds from rows. Counting objects, and not looking for the table in the SQL, tells "asks whether one exists" from "reads them".

| # | Test | Before the change |
|---|---|---|
| 1 | `An_operation_on_one_record_reads_none_of_its_finished_rentals`, a theory of six: driver by id, driver by identifier, motorcycle by id, licence photo, change of plate, removal. Each asserts its answer (200 for five; the removal is refused, "Motorcycle cannot be deleted because it has rental records") and zero rentals read | **Red** in the six, three rentals read. Save the output. If one is not red, record it; if none is, stop and close the issue |
| 2 | `Reading_one_record_makes_one_trip`: the three readings by id and by identifier send exactly `SELECT Drivers` or `SELECT Motorcycles` | Red |
| 3 | `A_rented_motorcycle_with_finished_rentals_refuses_a_new_plate_and_reads_only_the_active_rental`: "Cannot update plate while motorcycle has active rentals", the stored plate is the old one, one rental read | Red by the count only (four read); the refusal is already right |
| 4 | `A_motorcycle_with_finished_rentals_only_accepts_a_new_plate`: 200 and the new plate stored | Green |
| 5 | `A_motorcycle_with_finished_rentals_only_is_not_removed_and_no_delete_is_sent`: refused, still stored, the finished rentals still stored, and no trip starts with `DELETE` | Green |
| 6 | `A_removal_that_waited_for_a_rental_is_refused_by_the_check_and_no_delete_is_sent`: `HeldTransaction.OfARentalAsync` holds the rental, the removal is seen waiting, the rental commits | Green. `ForeignKeyConflictTests` has this race, but passes also when the foreign key is the one that refuses |
| 7 | `A_removal_reads_the_motorcycle_and_asks_for_rentals_in_one_trip_after_the_lock`: of a motorcycle never rented, 200; one `LOCK`, then one `SELECT`, then the `DELETE`, and as many trips in all as a run before the change made | Green. The names of the tables in the `SELECT` are not asserted: `DatabaseTrips` lists them in the order of the text, which changes |

Order, one commit each, the build always passing:

1. `RentalsRead` and test 1, seen red for each of the six; the output goes to `evidence/01-red.txt`. A red case is committed together with the change that turns it green, never alone: two of the six in step 3, four in step 4.
2. Tests 2 to 7 on the old code: 4 to 7 green and committed; 2 and 3 red, committed with steps 4 and 3.
3. Give the removal its reading (`WithLockedForRemovalAsync`, service, fake, `CanBeDeleted` removed), and `WithLockedAsync` its own reading with the active rental. **Before step 4**, as item 5 of the issue asks. The removal and the plate turn green.
4. Take the `Include` out of the three readings: the other four of test 1, and test 2, turn green.
5. Breaks on purpose, each seen red and undone, saved in `evidence/02-deliberate-breaks.txt`:
   - the active rental left out of `WithLockedAsync`: test 3 fails with the new plate stored (criterion 4);
   - the removal told that no rental exists: tests 5 and 6 fail because a `DELETE` was sent;
   - the existence asked before the lock: test 6 fails.
6. Whole suite, with `ConcurrencyTests`, `PlateChangeRaceTests`, `ForeignKeyConflictTests`, `RefusalSentenceTests` and `RentalCreationTripsTests` **not changed** (`git diff --stat` shows it). Output in `evidence/03-suite.txt`.

### Failures of the lock, the transaction and the retry

The mechanism does not change, only what is read inside it. Each case has a test already, which has to pass as it is, except the one that is test 6.

| Failure | What the client is answered | What is stored | Test |
|---|---|---|---|
| The wait for the lock passes three seconds | 409, "The motorcycle was changed or deleted by another request. Read it again and repeat the operation" | Nothing changes | `PlateChangeRaceTests`: `A_change_of_plate_does_not_wait_for_ever...`, `A_delete_does_not_wait_for_ever...` |
| A rental is being stored when the operation arrives | The refusal of the sequential case, after the wait | The rental, the old plate, the motorcycle | `PlateChangeRaceTests`: `A_plate_changed_while_a_rental_is_being_stored...`; test 6 |
| A rental arrives while the operation holds the lock | After a change of plate, 201; after a removal, 404 "Motorcycle not found" | The new plate and the rental; or neither the motorcycle nor the rental | `PlateChangeRaceTests`: `A_rental_asked_while_the_plate_is_being_changed...`; `ForeignKeyConflictTests`: `A_rental_of_what_is_deleted_while_it_is_saved...` |
| The connection drops half way, after the lock | 200, from the retry, which locks and reads again | The operation, once | `RefusalSentenceTests`: `A_delete_whose_connection_drops_before_the_commit...` |
| The commit is done and its answer is lost | Plate: 200. Removal: 404, as ADR 0011 accepts | The operation, once | `PlateChangeRaceTests`: `A_change_of_plate_whose_answer_is_lost...`; `RefusalSentenceTests`: `A_delete_whose_answer_is_lost...` |
| The motorcycle is removed by another request during the wait | 404 "Motorcycle not found" | No motorcycle | `RefusalSentenceTests`: `A_new_plate_for_a_motorcycle_that_is_being_deleted...`, `A_delete_of_a_motorcycle_that_another_request_is_deleting...` |

### Acceptance criteria and their proof

| Criterion | Proof |
|---|---|
| Seen failing before | `evidence/01-red.txt` |
| Four readings read no rental | Tests 1 and 2 |
| Plate reads at most the active one; removal reads none and asks whether one exists | Tests 1, 3 and 7 |
| Active and finished: plate refused, not changed, seen failing | Test 3 and the first break |
| Finished only: new plate accepted | Test 4 |
| Finished only: not removed, by the check | Tests 5 and 6 |
| ADR 0011 still holds | Its tests, not changed |
| Same answers | The answers asserted in tests 1 and 3 to 6, and the suite |
| Same trips of the creation of a rental | `RentalCreationTripsTests`, not changed |
| Suite green and records updated | `evidence/03-suite.txt` and the list below |

No request to the public URL can show this change (same answers), so it is not checked there: `result.md` says so and everything goes in one pull request.

### Records, in the same pull request

- `docs/risk-analysis.md`: RK-34 gains FR-04 and FR-05 and a note (the readings of one record were left out by #207; not measured), and section 6 an entry of the day: the risk of RK-34 happened again. No new row, RK stays 37.
- `docs/roadmap-andamento.md`: PA-19 says which readings bring rentals now and why the rest is acceptable (choice 3); its line "the only path that rents reads both with their rentals" becomes "with their active rentals". A row and a section T41 for #255. No new open point: PA-57 stays free.
- `docs/milestones.md`: D129, a record is read alone; the change of plate reads the active rental and the removal asks whether one exists, both after the lock; PA-19 stays with no new guard.
- `docs/adr/0011-motorcycle-row-lock.md`: a dated note at the end with the two locked readings. The decision does not change.
- `CLAUDE.md`: the pattern that says "both are read with their rentals (`GetByIdAsync`)" becomes: to rent, both are read by `WithPartiesAsync` with their active rental; `GetByIdAsync` brings none. The pattern of the lock names `WithLockedForRemovalAsync`. The counts of tests in "Commands".
- Moved references: `CanBeDeleted` leaves lines 38 to 42 of `Motorcycle.cs`, so in `docs/process.md` and `docs/diagnosis.md` line 38 becomes the check in `MotorcycleService.DeleteAsync`, 51 becomes 46, 58 becomes 53 and 75 becomes 70. Run the reference checker on both pages and on `docs/requirements-specification.md`, and read the lines it prints.
- `docs/roadmap.html`: #253, #254, #255 and #256 in `ISSUES` with `"m":1`, after #232 and before #25, in the order of their numbers; the `aria-label` from 114 to 118 issues; 255 in `SNAPSHOT.closed`, with the date.
- `docs/roadmap.md`: the row of phase 1 gains "#253 to #256", its estimate grows by the sizes of the four (S 1h, M 2h, L 4h), and the timeline an entry ending in "Backlog: 118 issues".
- `node docs/tools/check-artifacts.mjs` with 0 problems.

## Not confirmed

- EF Core 10: that an interceptor of the kind `IMaterializationInterceptor`, added by `AddInterceptors` in `ConfigureDbContext` as the others are, is called for each `Rental` built from a row. Step 1 shows it: the red must say three. If it does not, `RentalsRead` counts on the event `ChangeTracker.Tracked` of the context instead.
- EF Core 10: that a projection of the motorcycle together with `Any` over its rentals goes in one statement and leaves the motorcycle tracked, so the delete works on it. Test 7 and the removals of the suite show it.
- The title, size, kind of work and approach of #253, #254 and #256, which the two pages of the roadmap need: read them with `gh issue view`. If one of them depends on another, the order of work follows that and not the number.
