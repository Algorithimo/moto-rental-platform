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
| S3 | The driver is removed between the read and the save of the licence photo. No endpoint removes a driver, so only a change made straight in the database does it | An error occurred while updating the CNH image | The driver was changed or deleted by another request. Read it again and repeat the operation |
| S4 | The motorcycle is deleted between the read and the save of a new plate | An error occurred while updating the plate | The motorcycle was changed or deleted by another request. Read it again and repeat the operation |
| S5 | The motorcycle is deleted by another request between the read and the delete | An error occurred while deleting the motorcycle | The motorcycle was changed or deleted by another request. Read it again and repeat the operation |
| S6 | The delete is done, the answer of the database is lost, and the retry deletes nothing | An error occurred while deleting the motorcycle | The motorcycle was changed or deleted by another request. Read it again and repeat the operation |

### What looked like a cause and is not

The first version of this plan followed the comments of the two services: a change to a rental of the record (it has a
version, `xmin`) would refuse the save. Tried against the database, the save goes through: `DbSet.Update` on a record
already tracked marks that record only, so no rental is written. The comments were corrected, and two tests hold what
really happens: a photo sent while a rental of the driver is returned is stored, and a new plate saved while another
plate of a motorcycle with a returned rental is saved is accepted.

Also not causes: a motorcycle has no version, so a new plate does not stop a delete; a rental created while a
motorcycle is deleted is refused by the foreign key with its own sentence (#163).

## Scenarios

- **S1.** Given a driver with the identifier DRV-001, when another signs up with DRV-001 and other numbers, then it is refused with "Identifier already exists" and one driver is stored.
- **S2.** Given no driver, when twelve sign up with one identifier at the same moment, then one is stored and every other is told "Identifier already exists".
- **S3.** Given a driver, when the record is removed while the licence photo is being saved, then the photo is refused and the customer is told that the driver changed or was deleted and to read it and repeat.
- **S4.** Given a motorcycle, when it is deleted while its new plate is being saved, then the change is refused and the customer is told that the motorcycle changed or was deleted and to read it and repeat.
- **S5.** Given a motorcycle, when another request deletes it first, then this delete is refused with the same sentence; also for the losers of twelve deletes sent together.
- **S6.** Given a motorcycle, when the answer of the database to its delete is lost, then the client is told that the motorcycle changed or was deleted, and reading it finds nothing.

## Test plan

All causes need the real database, so they are integration tests. A cause that needs a second change between the read
and the save plays it there (`AnotherRequestBeforeTheSave`, moved from `ForeignKeyConflictTests` to `Support/`), so it
happens in every run. S2 and the twelve deletes are fired together. S6 drops the answer of the database after the
delete ran.

| # | Test |
|---|---|
| S1 | `ErrorStatusTests.A_second_driver_with_the_same_identifier_is_told_that_the_identifier_already_exists` |
| S2 | `ConcurrencyTests.One_identifier_signed_up_many_times_at_the_same_moment_is_stored_once_and_the_others_are_told_it_exists` |
| S3 | `RefusalSentenceTests.A_photo_of_a_driver_removed_while_it_is_saved_is_told_that_the_driver_changed` |
| S4 | `RefusalSentenceTests.A_new_plate_for_a_motorcycle_deleted_while_it_is_saved_is_told_that_the_motorcycle_changed` |
| S5 | `RefusalSentenceTests.A_delete_of_a_motorcycle_that_another_request_deleted_first_is_told_that_the_motorcycle_changed`, and `ErrorStatusTests.Of_twelve_deletes_of_one_motorcycle_together_one_is_done_and_the_others_are_refusals` |
| S6 | `RefusalSentenceTests.A_delete_whose_answer_is_lost_is_told_that_the_motorcycle_changed_and_the_motorcycle_is_gone` |
| Guard | `Architecture.RefusalSentencesTests`: no text compiled into the five projects says "An error occurred", except the one of the answer 500 |

The unit test of #163 that holds the three sentences of a conflict is updated to the new ones.

## Open points (chosen without waiting; see the alternatives)

1. **No sequential check for the identifier.** The index is the only guard, so requests in turn and together get one
   sentence from one place. A check in the service, like the one of the CNPJ, would add a query and a member of the
   repository, and would write the sentence in two places.
2. **A deleted record answers 409, not 404.** In turn, the same request answers "Motorcycle not found" (or "Driver
   not found"). The status was kept as the issue asks, and the sentence says "changed or deleted", since in S3 to S6
   the record was removed. Answering 404 means reading again after the conflict in the service.
3. **S6 says "another request"** although the first attempt of the same one deleted the record. The action asked (read
   it again) is right. Telling them apart needs the retry to check whether the change was applied.
4. **S3 has no way through the API.** The branch was kept, with the new sentence: without it, a driver removed by hand
   would answer 500. Removing it is the other option.
