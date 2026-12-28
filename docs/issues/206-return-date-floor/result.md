# Issue #206: result

A return dated before the day it is registered is refused with 409 and the sentence "Return date cannot be before today. Send today's date or a later one". The rental stays active, with no return date and no final amount. The day is the one of the business (`Business:TimeZone`). The simulation is unchanged.

## What was done

- `Rental.ProcessReturn(returnDate, today)` refuses the date; `RentalService.ProcessReturnAsync` gives it the day of the clock.
- The document of the API says it in the description and in the answer 409 of the return.
- Requirement FR-25 (and FR-24), rule BR-20, use case UC-11, the diagram of P4, the README, `CLAUDE.md`, the diagnosis (lines it cites), the risk RK-32, the test plan and the decisions D109 and D111 to D114.
- Tests: 420 unit and 357 integration before, 434 and 379 after, 0 failures.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The defect seen failing before the change | `evidence/01-red.txt`: 200 with 210.00 where 409 was expected; origin in `evidence/02-origin.txt` |
| A date before today is refused, before and after the expected end; rental active, no amount | `ReturnDateFloorTests` (unit and integration), `ServicesUseTheClockTests` |
| A late return dated today is charged up to today | row of 21 June in the same theories: 360.00 |
| A date after today is accepted and charged as before, also on the day of the creation | rows of 22 June, and of 11 and 20 June on 10 June |
| "Today" is the day of the business | `For_one_instant_a_date_is_today_in_Brasilia_and_yesterday_in_Tokyo` |
| The simulation answers as before | `A_simulated_return_answers_as_before_whatever_the_day_of_the_business`, green before the change |
| The risk register is updated | RK-32 |
| The refusal verified at the public URL | `evidence/07-public-url.txt` (2026-12-28): a rental that started on 2026-12-27, declared returned on that day, was answered 409 with the sentence and stayed active with no final amount; declared on 2026-12-28, 200 and completed |

## What changed from the plan

- The risk is RK-32 as planned; `docs/risk-analysis.md` is version 1.10, because #209 enters first with 1.9.
- With the floor checked before the start date, only the unit test goes red, not the integration table: the service simulates before it processes, and the simulation already refuses a date before the start (`evidence/04-deliberate-breaks.txt`).
- The decisions of the plan are D109 and D111 to D114, five rows: the three consequences and the reasons are inside them, and the choices of form (table of examples, place of the rule) are not repeated.
- `docs/roadmap.html` and `docs/roadmap.md` were left to the caller.
- The characterization was written to a folder outside the repository and is summarized in `evidence/05-characterization.txt`.

## Consequences for the owner

- **A motorcycle handed back on one day and registered on the next is charged for the next day.** In the example of the plan (expected back on 18 June, handed back on the 21st, registered on the 22nd) the date 21 June is refused and the return registered on the 22nd charges 410.00, not 360.00. Nobody can declare the earlier day until the API knows who calls (#28, #29).
- The same happens across midnight of Brasilia: a return sent at 00:05 cannot be dated the day before.
- A client in a time zone west of Brasilia, late in its evening, sends its own "today" and is refused. The document of the API states the time zone; the sentence does not state the day.
- A date after today is still accepted (D47), so step 5 of the demonstration still works in one visit.

## What was learned

- The order of two refusals inside the entity is not observable through the API when the service asks the simulation first.
