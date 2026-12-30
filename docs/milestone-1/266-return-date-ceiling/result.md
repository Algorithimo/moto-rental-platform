# Result of #266: a return dated after the expected end is refused, unless that day is today

## What was done

The last day a return accepts is the later of today, in the time zone of the business, and the expected end of the rental (`Rental.ProcessReturn`). A later date is answered 409 with one sentence, whatever the distance, and nothing is recorded. The check of the amount before the entity left the return and stays in the simulation. The document of the API says the last day. The pages, the characterization scenario and D136 to D138 follow.

## Criteria

| Acceptance criterion | State | Proof |
|---|---|---|
| Rental in progress: the expected end is accepted, the day after is 409 and leaves it active | Met | `ReturnDateFloorTests` (unit and integration), rows of 15 June |
| A late rental is returned today and charged; tomorrow is 409 | Met | same, rows of 21 June |
| On the day of creation: the start and the expected end are accepted | Met | same, rows of 10 June |
| Before today and before the start keep their sentences | Met | same, rows that existed |
| Every date after the limit, 9999 included, gets the same answer | Met | integration rows 19 and 20 June, 7506-04-08, 9999-12-31 (`evidence/03`) |
| "Today" is the day of the business, in two time zones | Met | `For_one_instant_tomorrow_in_Brasilia_is_today_in_Tokyo` and the test of the floor beside it |
| The simulation answers as before | Met | `A_simulated_return_answers_as_before_whatever_the_day_of_the_business`, unchanged; `The_simulation_of_a_return_so_late_...` |
| The document states the last day, and its example is accepted | Met | `ApiDocumentTests` (`evidence/04`; the example test is green in `evidence/06`) |
| The characterization differs only in the steps of the late return | Met | `evidence/05` |
| D47 marked, pages updated, checkers with 0 problems | Met | `evidence/07` |
| Refusal and accepted return seen at the public URL | Met | 2026-12-29, after the merge (`43b17e5`): `evidence/07-public-url.txt` |

## Characterization

Only `responses.json` differs, in three steps: the return two days late was 200 with 310.00 and is now 409 with the new sentence; the return on the expected day was 409 "Rental is not active" and is now 200 with 210.00; the rental read again holds day 8, no extra and 210.00 instead of day 10, 100.00 and 310.00.

## Changed from the plan

- The integration rows 21/22 and 10/20 of `ReturnDateFloorTests`, and the data of test 3, went in the commit of test 2, because that commit turns them red and the build must pass. Test 3 was shown failing after it.
- The first date whose amount does not fit, written in the test, is 7506-04-08.
- No test outside the plan turned red.

## Client agent

`MotorcycleRental/client-agent/charter.md` is not changed: "two days late" is asked of the simulation and the return of the charter fixes no date. An agent that tries a late date meets the refusal as a customer would, which is what the session looks for.

## What was learned about the practice

The table of (day of the business, date declared, answer) served as the data of the unit and of the integration test with no translation.
