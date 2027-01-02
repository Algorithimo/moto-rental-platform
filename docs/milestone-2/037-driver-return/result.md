# Result of #37: Driver screen: return with simulated and final amount

Done on 2027-01-01, by [the plan](plan.md).

## What was done

- `/rentals/:id/return` takes the day, shows what the return would cost as the API answers it, confirms and shows the motorcycle returned, with each refusal where the prototype draws it (`web/src/app/rental/return.ts`). The stand-in of the screens not built is removed.
- A return whose end is not known is tried again with the same `Idempotency-Key`, and "still being processed" is asked again by the page (D301).
- Sending a return makes the page forget the keys of the requests to rent: one kept past a return brought the old rental back and said "Rented" (D302, found by the review of #36).
- A returned rental shows the day, the penalty and the extra days, and its card in My rentals opens it (D303).
- The date comes filled with the later of today and the start (D299); the days used of a registered return are the ones of its simulation (D300).
- No C# changed.

## The criteria, one by one

| Criterion | State | Proof |
|---|---|---|
| The driver chooses a return date | met, after the review | the tests of the field in `return.spec.ts`; R10 |
| The amounts equal the answer of the API for early, on-time and late dates | met | UT-080 to UT-085; R1 in [browser.txt](evidence/browser.txt) |
| After confirming, the rental is completed and the motorcycle is available again | met | UT-076, UT-091, UT-092; R2 |
| Verified on the local Compose stack | met | R1 to R10 |
| The functional cases listed | met through the screen, but for what a screen does not send, proved by the tests of the API: a return with no date (FT-096: the screen cannot send it, because the amount of an empty date is refused first and there is nothing to confirm), the 24 hours of FT-092 and the returns at one moment of FT-098 | R1 to R7 |
| Each of UT-076, UT-079 to UT-092 and UT-094 to UT-098 has a component test | met | the tests with those numbers |
| PA-102: a 500 at the confirmation shows the error of the API and keeps what was chosen | met | UT-097; R5 |

## In the browser

R1 to R10 pass ([browser.txt](evidence/browser.txt), pictures `evidence/37-*.png`), on a disposable copy of the stack, with Edge, and the copy was removed with nothing of others changed.

- The pictures at 1100 and 390 pixels were read beside the states of the prototype. The titles, sentences and order are the same. The differences: the screens are wider and the buttons are not of the whole width (PA-139, D298); the date is a field of the browser, shown in the format of its language, and "Try another day" is not built; "The charge was asked for" and the way to the payment are of #70; a refused date has the red border of a wrong field.
- The run of that moment found no defect of the application; the review then found one that the script could not see (next section). The script needed one correction of its own before it passed.
- The skill `impeccable` was not run.

## What the review found

The pull request was refused for one defect. The date field was bound to what its own `input` event stored: a date that is incomplete reads as empty, and the page wrote that back, which erased what was typed; "01052027" typed in Edge in Portuguese became 10 May 2027, with no warning. The field is now written only when it is made. The tests and the browser script had assigned the whole value, and the plan had no scenario of typing: scenario 16 and R10, with real keys, were added. The risk register gains RK-84, a risk nobody had foreseen. Also from the review: a 404 at the confirmation kept the title "Confirm the return"; the focus after a failed simulation had no test, though a test name promised it; the introduction of the UI test cases was out of date; an unused variable of the script.

## Known limit

A motorcycle returned in another tab or device leaves the keys of this page as they are: renting the same motorcycle with the same plan here, after an earlier rental with no answer, would still be given the old answer. It needs a lost answer and two pages at once, and a reload clears it (RK-83).

## How the practice worked

BDD and TDD with the approved cases as the specification. What the cases did not say, and the scenarios added, was what a return does to the rental screens (scenario 14) and what leaving the screen cancels. The tests of leaving were green when written and were shown failing by removing the cancellation on purpose.

## What differs from the plan

- The read of one rental went to `rental/one-rental.ts`, used by the screen of a rental and by the one of its return, and the repeat of "still running" to `rental/still-running.ts`.
- The checks of the browser run one after another: they share the one active rental of the driver.
- The characterization of the API and the run of the guide of the API were not run: no file of the API changed.
- PA-149 and the third item of PA-99 wait for the owner; both are built as recommended.

## The quality gate

Build with no warning, format, 901 unit and 901 integration tests, 473 tests of `web/` with lint and build ([gate](evidence/gate.txt)), and the checkers of the [pages guide](../../guide/pages.md) ([checkers](evidence/checkers.txt)).
