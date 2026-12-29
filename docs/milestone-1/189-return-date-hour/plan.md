# Issue #189: plan

Approach of the issue: **bdd+tdd** (specification by example). A defect: first the tests that reproduce it, then the fix.

## The defect

`Rental.ProcessReturn` kept `ReturnDate = returnDate` as it received it. The answer of `POST /api/rentals/{id}/return` for `2030-06-18T10:00:00` said `2030-06-18T10:00:00` (with `Z` when sent with `Z`), the column `ReturnDate` is a `date`, and the later read of the rental said `2030-06-18T00:00:00`. `simulate-return` answers the same field from the same rule (`CalculateReturnValues`) and carried the hour too. No rule compares the hour: the refusal before the start and the count of days use `returnDate.Date`.

## The fix

The return date becomes a day of the calendar (no time of day, no time zone) in the result of the calculation, which the simulation answers and `ProcessReturn` keeps. It is made by `RentalPeriod.WithReturnDate`, which already does it for `EndDate`.

## Behaviour

Today is 10 June 2030 (the clock of the suite) in the examples through the API: a rental of 7 days starts on 11 June and is expected back on 18 June. Forms of a date: no hour, `T00:00:00`, `T10:00:00`, `T23:59:59`, `T10:00:00Z`, with an offset.

| # | Given | When | Then |
|---|---|---|---|
| 1 | an active rental | it is returned with the date in each form | the answer of the return, the later read and the stored row have the day, `2030-06-18T00:00:00` |
| 2 | an active rental | a return is simulated with the date in each form | the answer has the day, with no hour and no `Z`, and nothing is stored |
| 3 | an active rental | it is simulated and returned before, on and after the expected day, the date sent with an hour | penalty, additional, final amount, status and sentence are those of the same day with no hour |
| 4 | an active rental | a return is dated the day before the start, at 23:59:59 | refused: "Return date cannot be before the rental start date"; the start day itself at 23:59:59 is accepted as zero days used |

A date with an offset reaches the entity as a day with no hour (#180), so the domain tests have no such form.

## Tests, in order

1. Scenarios 3 and 4, written before the fix and green on it: they hold what must not change. (U) `The_hour_of_a_return_changes_no_amount_and_no_status`, `A_return_the_day_before_the_start_is_refused_whatever_its_hour`; (I) `A_return_sent_with_an_hour_has_the_amounts_status_and_sentence_of_its_day`, `A_return_dated_the_day_before_the_start_is_refused_with_an_hour_too`. Seen failing against a deliberate break.
2. Scenario 1, red then green: (U) `A_return_keeps_the_day_of_the_date_sent_with_no_hour_and_no_time_zone`; (I) `The_return_and_the_later_read_answer_the_same_return_date`.
3. Scenario 2, red then green: (U) `A_simulated_return_answers_the_day_of_the_date_sent`; (I) `A_simulated_return_answers_the_day_of_the_date_sent`.

(U) unit, the domain with the day given to the entity; (I) the API with a real PostgreSQL.

## Answers that change

Only the text of `data.returnDate`, on `POST /api/rentals/{id}/return` and `POST /api/rentals/{id}/simulate-return`:

| Sent | Before | After |
|---|---|---|
| No hour, `T00:00:00`, any form with an offset | `2030-06-18T00:00:00` | the same |
| `T10:00:00`, `T23:59:59` (no offset) | `2030-06-18T10:00:00`, `2030-06-18T23:59:59` | `2030-06-18T00:00:00` |
| Ending in `Z` (also `T00:00:00Z`) | `2030-06-18T10:00:00Z` | `2030-06-18T00:00:00` |

No status, amount, sentence or stored value changes. The reading of the rental does not change.

One existing assertion said the old text: `BusinessDayTests.A_return_on_the_last_day_of_the_plan_at_22_00_is_on_time` expected the simulation to keep the `Z` of the date sent. It now expects the day.

## Verification

| What | Command | Evidence |
|---|---|---|
| The defect | the tests, before each change | `01-red.txt` |
| Where it came from | `git log -S`, `git blame`, the first commit built apart | `02-origin.txt` |
| The suite | `dotnet test MotorcycleRental/MotorcycleRental.sln` | `03-suite.txt` |
| Deliberate breaks | the code changed on purpose, one place at a time | `04-deliberate-breaks.txt` |
| No answer of a date with no hour changed | `run.sh` before and after | `05-characterization.txt` |
| No pending change of the model | `dotnet ef migrations has-pending-model-changes` | `06-pending-model.txt` |
| References and artifacts | the checkers | `07-references-and-artifacts.txt` |

At the public URL: after the deploy, by the orchestrator.
