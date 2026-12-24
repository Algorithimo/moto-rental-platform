# Issue #163: plan

Approach of the issue: **tdd**. Practice chosen by the owner on 2026-12-24: **TDD plus golden master**. There is no business scenario: each test is seen failing first, and the characterization of #4 shows that no answer of the happy path or of a refusal changed.

## How it is today, and after

| | Today (`main` at `9cc4739`) | After |
|---|---|---|
| Who decides the status | `BaseController.HandleResponse`: 404 when an error text contains "not found", 400 for the rest | The same method, from `ApiResponse<T>.Kind`: not found 404; validation and refusal 400; failure 500. No text is read |
| What a result says | Success or not, and sentences | Also the kind (`ErrorKind`), set by the factory that creates it: `ValidationFailure`, `NotFound`, `Refusal`, `Failure`. `FailureResponse`, which had no kind, no longer exists |
| The JSON of an answer | `success`, `data`, `message`, `errors` | The same: the kind is not serialized |
| An unexpected exception in a service | Caught by each of 16 methods, logged, answered 400 "An error occurred while ..." | Leaves the service; `ErrorHandlingMiddleware` logs it and answers 500 "An error occurred while processing your request" |
| The database unreachable | 400 | 500 |

What the middleware answers to an unexpected exception was already there: outside Development the generic sentence, in Development the message of the exception. The tests cover `Testing` and `Production`; the Compose file and the published API run as Production.

## Test plan

Integration (`tests/MotorcycleRental.IntegrationTests/ErrorStatusTests.cs`, real PostgreSQL):

| # | Test | Starts |
|---|---|---|
| 1 | `With_the_database_unreachable_a_list_and_a_read_by_id_answer_500_with_no_internal_detail` (as Testing and as Production) | Red: 400 |
| 2 | `With_the_database_unreachable_a_sign_up_answers_500_with_no_internal_detail` | Red: 400 |
| 3 | `An_unknown_id_still_answers_404` (eight requests), `A_photo_of_an_unknown_driver_still_answers_404`, `A_rental_for_an_unknown_driver_or_of_an_unknown_motorcycle_still_answers_404`: the 11 places where a service says not found | Green (behaviour kept); each place changed to a refusal on purpose fails one of them ([output](evidence/07-not-found-broken-on-purpose.txt)) |
| 4 | `A_second_driver_with_the_same_identifier_is_still_refused_with_400_and_the_same_message` | Green (behaviour kept) |
| 5 | `Of_twelve_deletes_of_one_motorcycle_together_one_is_done_and_the_others_are_refusals` | Green (behaviour kept) |
| 11 | `ForeignKeyConflictTests.A_motorcycle_rented_while_it_is_deleted_is_kept_and_the_delete_is_refused_as_the_check_does` | Red: 500 ([output](evidence/08-foreign-key-red.txt)) |
| 12 | `ForeignKeyConflictTests.A_rental_of_what_is_deleted_before_the_save_answers_404_as_the_check_does` (motorcycle, driver) | Red: 500 |

The refusals that stay 400 with the same message are already asserted by `DriverSignUpTests`, `MotorcycleRegistrationTests`, `RentalFlowTests` and `ConcurrencyTests`; they are not repeated.

Unit (`tests/MotorcycleRental.UnitTests`):

| # | Test | Starts |
|---|---|---|
| 6 | `BaseControllerTests.The_status_of_an_answer_does_not_depend_on_the_words_of_its_message` | Red: 404 for a refusal that says "Driver not found" |
| 7 | `BaseControllerTests.The_kind_of_a_result_is_not_part_of_the_answer` | Green, written with the property |
| 8 | `ErrorKindTests`: the kind of representative answers of each of the four services | Green, written with the classification |
| 9 | `ErrorKindTests.A_record_changed_by_another_request_is_a_refusal_with_the_message_of_the_operation` | Green (behaviour kept) |
| 10 | `ErrorKindTests.A_failure_of_the_database_leaves_every_service_as_the_exception_it_is` (the 16 operations that use the database) | Red: a result instead of the exception |

Removed: `LoggedRequestValuesTests.A_driver_identifier_with_a_line_break_is_logged_as_one_line` (#139). It made the database fail to read the log line of the catch-all of `DriverService.GetByIdentifierAsync`; that line, the only one of a service that logged a text of the request, no longer exists, and the call that cleaned it went with it. The two tests of the request log and those of `LogValue` stay.

A test that looks for a text search in the source of the controllers was not written: it would name one way of searching. Test 6 states the behaviour, and there is one place that translates.

## Decisions

### 1. How the application says which error it is

| Option | Cost | Chosen |
|---|---|---|
| A kind on the result that exists, stated by its factory | One property and the classification of each call site, which the compiler forces because the old factory is removed | Yes |
| Exceptions for everything, translated by the middleware | A request that is not valid and a refusal are ordinary answers, not exceptional ones; every service and its tests would change shape | No |
| A `Result` type of the application, separate from the DTO of the answer | The cleaner separation, and a larger change: every service, controller and test. #132 may take it up when it decides the shape | No, for now |

### 2. Which kind each answer has

By what it is, not by its text. A validator of the request, and the format of the photo, are validation. An entity that does not exist is not found. A check of a rule, a caught exception of the domain and a conflict with another request are refusals; so are the limits of rate and size, which keep their own status (429, 413). Only `ErrorHandlingMiddleware` creates a failure.

### 3. Refusals that only the catch-all answered

Three conflicts reached the client only through the catch-all blocks and would have become 500 with them. Each is now named. The first two keep their status and their sentence; the sentences are #132. The third was found by the review and follows ADR 0006: the loser gets the answer of the check it would have met one after the other.

| Conflict | Now |
|---|---|
| A second driver with an identifier in use (no check in the service; the unique index refuses it) | In `UniqueViolations`, with the other indexes |
| A record that another request changed or deleted between the read and the save (two deletes of one motorcycle, a change of plate, a photo) | `ConcurrencyConflictException` caught in the three methods |
| A motorcycle deleted and rented at the same moment: a foreign key of `Rentals` refuses the save (23503) | `ForeignKeyViolations`, used by `UnitOfWork` next to the unique indexes. The delete is refused with 400 and "Motorcycle cannot be deleted because it has rental records" (it was 400 with a generic sentence). The rental answers 404 "Motorcycle not found" or "Driver not found" (it was 400 with a generic sentence) |

The rental uses `EntityNotFoundException`, not `BusinessRuleException`: the check in turn answers 404, and a business rule would make it 400. One key refuses both sides and PostgreSQL names the same table for both, so the side is read from the entry that was being saved. No operation deletes a driver today; that key is translated for the rental only.

### 4. Values that only the database refuses

A NUL character in a text, and a return date so far away that the amount does not fit its column, were answered 400 by the same catch-all and are now answered 500 ([before and after](evidence/03-values-the-database-refuses.txt)). They are not refusals that somebody decided: no validator covers them. Refusing them needs new validation rules, which the issue leaves out; recorded in RK-28 for #132. Until then they answer 500.

## Out of scope

The shape, the messages and the final table of status codes (#132). New business rules. The check at the public URL is made after the merge, by the deploy of `main`.
