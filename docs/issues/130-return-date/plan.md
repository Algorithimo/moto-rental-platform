# Issue #130: plan

Approach of the issue: **bdd+tdd**. A defect: first the test that reproduces it, then the fix.

## Scope changed before the work started

The issue was written with two rules: the date is required, and a return dated after today is refused. Reading the code showed what the second rule does together with two rules that exist: a rental starts on the day after it is created (BR of #5), and a return dated before the start is refused. On the day a driver rents, no date would be accepted, so step 5 of the goal could not be walked in one visit to the public link.

| Option | Effect | Cost | Chosen |
|---|---|---|---|
| Only require the date | A return with no date is refused with its own message; a future date is still accepted, as the statement of the challenge has the driver inform the return date | Small, the size of the issue | Yes, by the owner on 2026-12-22 |
| Refuse a date after today | Closes finding 4.4, but no return on the day of the rental; tests and the characterization need a clock that advances, and the demonstration (#49) needs rentals that already started | The issue grows from M to L and pushes work to #49 | No |
| Refuse only dates far after the expected end | Stops a gross typing mistake | A rule nobody asked for | No |

Finding 4.4 of the client agent (a return dated in the future closes the rental at once) is dismissed with this reason. Recorded as D47 in `docs/milestones.md`.

## How it is today, and after

| | Today | After |
|---|---|---|
| A return or a simulation with no date | Reported by the client agent (#59, finding 4.9): answered "Return date cannot be before the rental start date" | Refused with "Return date is required"; the rental stays active |
| Why | The date of the request cannot be absent, so a missing field becomes the first day of the calendar, which is before any start | The date of the request may be absent, and a validator refuses the absence |
| A return dated after today | Accepted | Accepted (unchanged) |

## Behaviour

1. **No date on a return.** Given an active rental, when a return is sent with no date, then it is refused with "Return date is required" and the rental stays active with no final amount.
2. **Date sent as null.** The same refusal.
3. **No date on a simulation.** Given an active rental, when a simulation is sent with no date or with null, then the same refusal.
4. **A date on or after the start.** Given an active rental, when a return or a simulation carries a date on or after the start, then it behaves as before (the tests of #5, #7 and #131).

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_return_with_no_date_is_refused_and_the_rental_stays_active` (return and simulation; field missing, and null) | Integration: the defect is in how the request is read | Red |
| 2 | `The_return_date_is_required_to_return`, `The_return_date_is_required_to_simulate_a_return` | Unit, validators | Red (do not compile before the validators exist) |
| 3 | The existing tests of return and simulation, and the characterization | Integration, golden master | Green, unchanged |

Order: 1 red, the fix, 1 and 2 green, then the whole suite and the characterization.
