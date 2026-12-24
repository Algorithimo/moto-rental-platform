# Issue #163: result

## What was done

- A result that is not a success states its kind (`ErrorKind`: validation, not found, refusal, failure) where it is created. The kind is not serialized: the JSON of every answer is what it was.
- `BaseController.HandleResponse` translates the kind only: not found is 404, validation and refusal are 400, failure is 500. Nothing in the API looks for words in a message.
- The services no longer turn an unexpected exception into a refusal: the sixteen catch-all blocks are gone, the exception reaches the error middleware and is answered 500 with a generic sentence outside Development.
- Three refusals that only the catch-all used to answer are now named: a repeated identifier of a driver (unique index), a record changed by another request, and a foreign key refused when a motorcycle is deleted and rented at the same moment. The last one answers what the sequential check answers (ADR 0006): 400 "Motorcycle cannot be deleted because it has rental records", or 404 "Motorcycle not found" / "Driver not found".

## Proof

| Criterion | Proof |
|---|---|
| No controller decides a status from the text of a message | `BaseControllerTests.The_status_of_an_answer_does_not_depend_on_the_words_of_its_message`; the search in the text put back on purpose fails it |
| With the database unreachable: 500, never 400, no internal detail | `ErrorStatusTests.With_the_database_unreachable_*` (as Testing and as Production), `ErrorKindTests.A_failure_of_the_database_leaves_every_service_as_the_exception_it_is` (sixteen operations); red first in `evidence/01-red.txt` |
| Every refusal that answered 400 or 404 keeps status and message | The characterization, identical; the eleven places that answer 404 each held by a test (`evidence/07-not-found-broken-on-purpose.txt`: each turned into a refusal on purpose fails exactly one test); `ForeignKeyConflictTests` (red in `evidence/08-foreign-key-red.txt`) |
| Verified at the public URL | `evidence/10-public-url.txt`, after the deploy |

Whole suite on the branch rebased on `main`, run by the orchestrator: 242 unit and 107 integration pass (`evidence/09-suite-merged.txt`; baseline 235 and 89; one unit test removed, see below).

## Review

Rejected once, approved at the second reading. The first reading found four of the eleven places that answer 404 with no test (each could become 400 with the suite green) and a change from 400 to 500 that nobody had recorded, the foreign key of a motorcycle deleted while it is rented. Both were corrected by the coding agent, test first.

## Differences from the plan

- One test of #139 was removed: it read a log line written by a catch-all of the driver service, which no longer exists. The cleaning of logged values is still covered by the tests of the request logging middleware.
- The translation of the foreign key was not in the plan; it came from the review.

## Open points for the owner

- **Values only the database refuses answer 500 now** (they answered a generic 400): a NUL character in an identifier, a plate or a filter, and a return date in the year 9999, which overflows the column of the amount (`evidence/03-values-the-database-refuses.txt`). They need a validation that does not exist; left for #132 and noted in RK-28.
- **The request log writes "Status: 200" for an answer 500**: the logging middleware runs inside the error middleware. It existed before and shows more now. Swapping the two in `Program.cs` should fix it; out of the scope here.
- **In Development the 500 carries the text of the exception.** It existed before; the image and Compose run as Production.
- **The sentences of two refusals are still generic** ("An error occurred while creating the driver" for a repeated identifier): kept on purpose, #132 owns the messages.

## What was learned about the practice

A golden master proves what its scenario walks through and nothing else: it was identical while four statuses were unprotected. A change that replaces "free" behaviour (the 404 came from the words) by a choice made at each place needs a test for each place, and the way to know they exist is to break each one on purpose.
