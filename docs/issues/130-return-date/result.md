# Issue #130: result

## What was done

- Finding 4.9 of the client agent was reproduced through the API: a return or a simulation with no date was answered "Return date cannot be before the rental start date".
- The date of both requests may now be absent, and a validator of each refuses the absence with "Return date is required", before the rental is read.
- The rule "a return dated after today is refused" was not implemented: the owner changed the scope before the work started (see `plan.md`). The issue on GitHub was edited to say so.

## Acceptance criteria (as edited)

| Criterion | Proof |
|---|---|
| A return or a simulation with no date is refused with a message that says the date is required; the rental stays active | `A_return_with_no_date_is_refused_and_the_rental_stays_active` (return and simulation; missing and null) |
| A return or a simulation dated on or after the start behaves as before, a future date included | The tests of return and simulation pass unchanged (they return on days after the day of the clock); the characterization is identical (`evidence/02-after-the-fix.txt`) |
| The test that reproduces the defect was seen failing before the fix | `evidence/01-defect-reproduced.txt` |

Suite: 107 unit and 36 integration pass.

## Root cause

The date of the two requests was a value that cannot be absent, so the JSON reader gave a missing field the first day of the calendar, and the only rule that looked at the date, "not before the start", answered for it. Neither request had a validator. The requests have been this way since the first commit of the API, so there is no commit to bisect.

## What changed from the plan

Nothing in the code. One mistake of mine on the way: the two validators were first written to a wrong folder, so the first run after the fix failed to build; they were moved and the suite ran green.

## Risk register

RK-28: its third case. The missing date is closed here; the future date is accepted by decision (D47), so the row no longer lists it as a defect.

## For the owner (nothing changed)

- A return dated in the future still closes the rental on the day it is sent, and nothing undoes it. If that becomes a problem with real users, the options are the ones of `plan.md`; the cheapest then is a clock the tests can move and seeded rentals for the demonstration.
- A request with no body at all, or with a date in a wrong format, is still answered by the framework in its own shape. It belongs to #132.
