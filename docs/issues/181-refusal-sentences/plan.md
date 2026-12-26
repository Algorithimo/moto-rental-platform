# Issue #181: refusals that say what the customer can do

## Practice

BDD with TDD, the approach of the issue. Specification by example fits: each sentence has few causes and each cause is
one scenario. Status codes and the shape of [ADR 0007](../../adr/0007-error-shape-and-status-codes.md) do not change.

## The sentences

A search of the source for "An error occurred" finds five sentences. Four are the refusals of the issue
(`UniqueViolations`, `DriverService`, `MotorcycleService` twice). The fifth, "An error occurred while processing your
request" (`ErrorAnswer`), is the answer 500 and stays. All four are reachable: each cause below has a test that
reaches it through the API.

## Causes

| # | Cause | Today (409) | New answer (409) |
|---|---|---|---|
| S1 | The identifier of a driver is used; requests in turn. No service checks it before saving: the unique index `IX_Drivers_Identifier` refuses | An error occurred while creating the driver | Identifier already exists |
| S2 | The same identifier signed up at the same moment: the same index | An error occurred while creating the driver | Identifier already exists |
| S3 | A rental of the driver is returned between the read and the save of the licence photo. The save writes the driver with its rentals, and a rental has a version (`xmin`) | An error occurred while updating the CNH image | The driver was changed by another request. Read it again and repeat the operation |
| S4 | The motorcycle is deleted between the read and the save of a new plate | An error occurred while updating the plate | The motorcycle was changed by another request. Read it again and repeat the operation |
| S5 | A motorcycle with a returned rental gets two new plates at once: the first save writes the rental too, so the second holds an old version of it | An error occurred while updating the plate | The motorcycle was changed by another request. Read it again and repeat the operation |
| S6 | A motorcycle with a returned rental: the new plate is committed, the answer of the database is lost, and the retry holds the old version of the rental | An error occurred while updating the plate | The motorcycle was changed by another request. Read it again and repeat the operation |
| S7 | The motorcycle is deleted by another request between the read and the delete | An error occurred while deleting the motorcycle | The motorcycle was changed by another request. Read it again and repeat the operation |
| S8 | The delete is done, the answer of the database is lost, and the retry deletes nothing | An error occurred while deleting the motorcycle | The motorcycle was changed by another request. Read it again and repeat the operation |

Not causes: no endpoint deletes a driver; a motorcycle has no version, so a new plate does not stop a delete; a rental
created while a motorcycle is deleted is refused by the foreign key with its own sentence (#163).

## Scenarios

- **S1.** Given a driver with the identifier DRV-001, when another signs up with DRV-001 and other numbers, then it is refused with "Identifier already exists" and one driver is stored.
- **S2.** Given no driver, when twelve sign up with one identifier at the same moment, then one is stored and every other is told "Identifier already exists".
- **S3.** Given a driver with an active rental, when the rental is returned while the licence photo is being saved, then the photo is refused and the customer is told that the driver changed and to read it and repeat.
- **S4.** Given a motorcycle, when it is deleted while its new plate is being saved, then the change is refused and the customer is told that the motorcycle changed and to read it and repeat.
- **S5.** Given a motorcycle with a returned rental, when another new plate is saved first, then the second is refused with the same sentence and the first plate stays.
- **S6.** Given a motorcycle with a returned rental, when the answer of the database to a new plate is lost, then the client is told that the motorcycle changed, and reading it shows the new plate.
- **S7.** Given a motorcycle, when another request deletes it first, then this delete is refused with the same sentence; also for the losers of twelve deletes sent together.
- **S8.** Given a motorcycle, when the answer of the database to its delete is lost, then the client is told that the motorcycle changed, and reading it finds nothing.

## Test plan

All causes need the real database, so they are integration tests. A cause that needs a second request between the read
and the save plays it there, with a real request (`AnotherRequestBeforeTheSave`, moved from `ForeignKeyConflictTests`
to `Support/`), so it happens in every run. S2 and the twelve deletes are fired together. S6 and S8 drop the answer of
the database after the commit.

| # | Test |
|---|---|
| S1 | `ErrorStatusTests.A_second_driver_with_the_same_identifier_is_told_that_the_identifier_already_exists` |
| S2 | `ConcurrencyTests.One_identifier_signed_up_many_times_at_the_same_moment_is_stored_once_and_the_others_are_told_it_exists` |
| S3 to S8 | `RefusalSentenceTests`, one method each |
| S7, together | `ErrorStatusTests.Of_twelve_deletes_of_one_motorcycle_together_one_is_done_and_the_others_are_refusals` |
| Guard | `RefusalSentencesGuardTests`: no text compiled into the five projects starts a sentence with "An error occurred", except the one of the answer 500 |

The unit test of #163 that holds the three sentences of a conflict is updated to the new ones.

## Open points (chosen without waiting; see the alternatives)

1. **No sequential check for the identifier.** The index is the only guard, so requests in turn and together get one
   sentence from one place. A check in the service, like the one of the CNPJ, would add a query and a member of the
   repository, and would write the sentence in two places.
2. **A deleted motorcycle answers 409, not 404.** In turn, the same request answers "Motorcycle not found". The status
   was kept as the issue asks. Changing it means reading again after the conflict in `MotorcycleService`.
3. **S6 and S8 say "another request"** although it was the first attempt of the same one. The action asked (read it
   again) is right. Telling them apart needs the retry to check whether the change was applied.
