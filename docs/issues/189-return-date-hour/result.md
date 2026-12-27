# Issue #189: result

## What was done

- The return date is a day of the calendar in the entity: the result of the calculation takes `Period.WithReturnDate(returnDate).EndDate`, and `ProcessReturn` keeps that day. Two lines of `Rental.cs` are the whole change in the production code.
- The simulation of a return had the same defect by the same rule (both read one calculation) and is fixed with it, with its own test.
- The line is there since the first commit of the code (d5503d0, `evidence/02-origin.txt`). The column is a `date` and removed the hour when the row was saved, so only the answer built from the entity in memory showed it.

## Answers that changed

Only the text of `data.returnDate`, in `/return` and `/simulate-return`:

| Sent | Before | Now |
|---|---|---|
| No hour, `T00:00:00`, or with an offset | `2030-06-18T00:00:00` | the same |
| `T10:00:00`, `T23:59:59`, no offset | with the hour sent | `2030-06-18T00:00:00` |
| Ending in `Z` | with the hour and the `Z` | `2030-06-18T00:00:00` |

One assertion of #180 (`BusinessDayTests`, the simulation at 22:00 of the last day) required the `Z` to be kept and now requires the day; its amounts are untouched.

## Proof

| Criterion | Proof |
|---|---|
| The return and the later read answer the same return date for a date sent with an hour, with and without `Z` | `ReturnDateTests` (integration: the answer of the return, the read and the stored row; unit: the day and its kind); red in `evidence/01-red.txt` |
| No amount, status or sentence of a return changes | `The_hour_of_a_return_changes_no_amount_and_no_status`, `A_return_sent_with_an_hour_has_the_amounts_status_and_sentence_of_its_day`, the refusals before the start; the reviewer ran 5,310 inputs through the domain of `main` and of the branch and found no difference but the text of the date |
| Verified at the public URL | `evidence/08-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator: 412 unit and 285 integration pass (baseline 405 and 266). The orchestrator put the old line back and one unit test failed. Characterization identical to `main` (its scenario sends dates with no hour, so the tests are what holds the change). No pending change of the model.

## Review

Approved at the first reading.

## Risk register

Recorded as a second occurrence of RK-30, with another effect: nothing was refused, two answers disagreed. The reviewer notes that the sentence of the risk ("so a valid request is refused") no longer describes both occurrences and that its probability stayed 1 after two occurrences in one day; the owner decides at the review of the milestone (open point PA-33).

## Found and not changed

The examples of answers in `MotorcycleRental/docs/Guia_API.md` show `"returnDate": "2024-08-22"`, with no `T00:00:00` and without the envelope `success`/`data` (open point PA-41).

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-33 (RK-30, now with two occurrences), PA-41 (examples of the guide).
