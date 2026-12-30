# The question put to the owner and his answer (2026-12-30)

A faithful summary, translated from Portuguese. The amounts come from `MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs` (the calculation of a return) and `MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs` (30.00 a day and 20% on the 7-day plan, 50.00 for each extra day).

**Today:** the driver registers the return, informs a day from today up to the expected end, and the rental closes at once. Nothing checks that the motorcycle came back.

**Example:** plan of 7 days (R$ 210), starting on day 11, expected back on day 18 and handed back on day 25. The right amount is R$ 560 (210 + 7 x 50).

- Registering on day 12 with the date of day 18 pays R$ 210.
- Registering on day 12 saying "I returned it today" and keeping the motorcycle pays R$ 66 (one day, 30, plus 20% of the 6 unused days, 36). *Added to this summary: this amount was not in the question put to the owner.*

In both cases the motorcycle is free for somebody else to rent.

| Option | What it is | Cost |
|---|---|---|
| A (recommended) | Keep the rule and accept the limit | No code changes; the demonstration fits in one visit. Recorded as accepted, to look at again before real people use the platform |
| B | The administrator confirms that the motorcycle arrived and the day; only then the rental closes, is charged and frees the motorcycle. The only option that solves both cases | A new issue, one more screen for the administrator, the driver waits; #37 and #320 would wait for it |
| C | Accept only the date of today | A small change that solves the first case only; no rental and return in one visit any more, because a rental starts on the next day, which breaks the demonstration |

Reason of the recommendation: the scenario is fictional, and C does not close the gap.

**Answer of the owner, in writing, on 2026-12-30: A.**
