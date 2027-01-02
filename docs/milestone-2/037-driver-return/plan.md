# Plan of #37: Driver screen: return with simulated and final amount

Approach: bdd+tdd

Issue: [#37](https://github.com/Algorithimo/moto-rental-platform/issues/37). Written on 2027-01-01 against `8c7ea43`. Short code paths start at `web/src/app/`.

## Practice

BDD and TDD, specification by example. The cases are the approved ones: UT-076, UT-079 to UT-092, UT-094 to UT-098, and the functional cases the issue lists. The scenarios below add what those cases do not say. The triage agrees with the label: the behaviour is seen by a person and has many cases.

**No C# changes.** The API already simulates and returns, and its tests prove the rules (section "What the API already proves"). If the coder finds that a change of C# is needed, that is a stop: tell the caller first.

### How it is today

- `POST /api/rentals/{id}/simulate-return` takes `{ "returnDate": "yyyy-MM-dd" }` and answers `returnDate`, `totalDays`, `dailyRate`, `baseAmount`, `penaltyAmount`, `additionalAmount`, `finalAmount` and `message`. It stores nothing and takes no key.
- `POST /api/rentals/{id}/return` takes the same body and an `Idempotency-Key`, and answers the rental, completed. That answer has no days used (PA-99, third item).
- The order of the refusals of a return, and their sentences, are in SUC-14 and SUC-15 of the [system use cases](../../system-use-cases.md). Two returns at once: the database lets one pass, and the other is "Rental is not active", with any key.
- `rentals/:id/return` is served by the stand-in `area/area.ts`. `rental/rental.ts` shows a returned rental with "Charged" only (D296), and the list opens only the active rental.
- `rental/renting.ts` keeps the key of each request to rent whose end is not known. Nothing forgets it when the motorcycle is returned: renting the same motorcycle with the same plan again, in the same page and within 24 hours, repeats the old key, the API gives the old 201, and the screen says "Rented" with no active rental.

### How it will be

One new component, `rental/return.ts`, at `/rentals/:id/return`. It reads the rental, then goes through these states:

| State | Title | What it shows | Way out |
|---|---|---|---|
| reading, not found, failed read | Return the motorcycle | as `rental/rental.ts` does: "Loading the rental", "Rental not found", the failed read | "See my rentals", "Try again" |
| form | Return the motorcycle | "Your rental of 7 days, 11 to 18 June 2030.", the date, the hint of the prototype | "See the amount" |
| calculating | the same | "Calculating", with the date and the button closed | none |
| amount | the same | the sentence of the API and six rows: return date, days used, days charged, penalty, extra days, final amount | "Return this motorcycle" |
| date refused | the same | the sentence of the API over the form, with the date as it was | "See the amount" after a simulation, "Choose the date again" after a return |
| failed simulation | the same | the sentence, "Nothing was stored" | "Try again" |
| confirm | Confirm the return | "Return on 14 June 2030 for R$ 114.00? It cannot be undone" and three rows: return date, days used, final amount | "Confirm the return", "Go back" |
| registering, still running | the same | "Registering the return"; "Your first request is still being processed. Trying again in a moment" | the button closed |
| unknown end | the same | "No answer arrived. Try again: the motorcycle will not be returned twice", or the sentence of a 500 or a 429 | "Try again" |
| done | Motorcycle returned | "Returned. R$ 114.00" and the three rows | "See the rental" |
| not active | Return the motorcycle | "Rental is not active", "It was already returned." | "See the rental" |

The words are the ones of [the prototype](../../prototype/states.js) (states `return-*`). "Try another day" is not built: it is how the prototype, whose date cannot be typed, shows four days. "The charge was asked for" and the way to the payment are of #70.

### Decisions

Taken under the standing instruction; they go to [milestones](../../milestones.md).

| Id | Decision | Why, and what was not chosen |
|---|---|---|
| D299 | The date comes filled with the later of two days: today, by the clock of the browser, and the start of the rental. It is a suggestion that the person can change; only the API decides what is accepted, and the page copies no rule of dates | The prototype draws the date filled. A rental made today cannot be returned before its start, so today would always be refused. Not chosen: an empty field, one more step for the common case; the day of the business through `GET /api/rentals/plans`, one more request for a suggestion. In another time zone the suggestion may be one day off, and the API says so |
| D300 | The days used of a registered return are the ones of its simulation; everything else comes from the answer of the return | It is the recommendation of PA-99, third item. The day is the same one, so the number is the same. Not chosen: a new field in the API |
| D301 | The key of a return lives in its screen, one for the date being returned. It is used again until an answer tells the end, and is not kept after the screen is left | A second return is refused by the database with any key, and opening the screen again reads the rental first, which tells the truth. Not chosen: a service as `Renting`, which exists because a second rental could be real |
| D302 | Sending a return makes `Renting` forget its keys and its doubt, before the answer arrives | The answer of the return can be lost too, and then nothing would forget them. An active rental on the screen already tells how those requests ended. If the return is refused, renting again is refused by "already has an active rental", which is true. Not chosen: to forget only after a success |
| D303 | A returned rental shows the day, the penalty and the extra days (UT-076), and its card in the list gains "Open this rental" | D296 left both to this issue. The card of a returned rental has no button in the prototype: see "Decisions for the owner" |

## Alternatives considered

- **`tdd` alone**: less to write, but the lost answer and the change of the date are behaviours of the person, and they would stay implicit in the tests.
- **Approval (snapshot) tests of each state**: cheap for twelve states, but they accept a wrong amount as easily as a right one, and the criterion is that the amounts equal the answer.
- **One component for each step, with routes**: the browser's "back" would go from the confirmation to the amount, but the date, the simulation and the key would need a service, and an address of a confirmation with nothing to confirm needs a guard. One component with states is how `rental/confirm.ts` works.

## Behaviour (BDD)

R1: 7 days, 11 to 18 June 2030, R$ 30.00 a day, of D1. Today is 14 June 2030 unless said. Each UT case of the issue is a scenario already; these are the ones that add to them, and the ones of the criteria.

**The amounts are the ones of the API (criterion 1)**

1. Given the API answers an early, an on-time or a late return, when D1 asks for the amount, then each row has the value of its field in the answer and the sentence is the one of the API (UT-081 to UT-085). Nothing is added up by the page, and nothing is stored.
2. Given the amount of 14 June is on the screen, when D1 changes the date to 20 June, then the amounts go away and "See the amount" is back: an amount is never beside another date.
3. Given the amount of 14 June, when D1 presses "Return this motorcycle" and "Go back", then the same amount is there, with no new request.

**The date**

4. Given R1 starts on 11 June and today is 10 June, when the screen opens, then the date is 11 June; given today is 14 June, 14 June; given today is 20 June, 20 June.
5. Given the field is empty, when D1 asks for the amount, then the request leaves with no date and "Return date is required" is the sentence of the API, tied to the field.
6. Given a return refused for its date (before today, after the expected end, before the start), then R1 is still active; when D1 presses "Choose the date again", then the form has the date that was typed and the focus is on it.

**Returning (criterion 2)**

7. Given the confirmation of 14 June, when D1 confirms, then one request leaves with that date and a key, and the screen says "Returned. R$ 114.00" with the final amount of the answer. Opening the rental shows "Completed" with its amounts (UT-076), and the motorcycle is in the available list again.
8. Given two presses of "Confirm the return" before the screen is drawn again, then one request leaves.
9. Given the return was stored and its answer is lost, when D1 presses "Try again", then the same key and the same date leave, and the first answer is shown as a return done. One return is stored.
10. Given a 500 (PA-102), then the sentence of the API is shown, the date and the amount stay, nothing says "Nothing was stored", and "Try again" uses the same key. A 429 is the same.
11. Given "still running", then the page asks again every 3 seconds with the same key, for 90 seconds at most, and then says that no answer arrived; an answer or "Rental is not active" in between is shown as such (UT-098). One return at most is stored.
12. Given a refusal for the date and another date chosen, when D1 confirms, then the key is another one: the old one would repeat the old refusal (FT-092).
13. Given R1 was already returned, when its return is opened by the address, then the screen says "Rental is not active" and "It was already returned.", with no request to return.

**What the return changes in the rental screens**

14. Given a request to rent M1 for 7 days whose answer was lost after the rental was stored, when D1 returns M1 and rents it again for 7 days in the same page, then the new request has another key and a second rental is stored. The same when the answer of the return is lost. `/rent` no longer says that the person may have a rental already.

**Typing the date** (entered by the review of the pull request)

16. Given the date filled, when D1 types in the field with the keys, then only the part typed changes: nothing the page does writes over it, also while the date is incomplete and reads as empty; Backspace erases one part. The date simulated and the one of the confirmation are the one typed, and a field made again (after "Go back" or a refused return) has it.

**Leaving**

15. Given a simulation, a return or the wait for the next try, when D1 leaves the screen, then it is cancelled and nothing else leaves. A return that had reached the API may be stored: opening the rental, or its return, tells which (scenario 13). If it is still at work and D1 returns again with a new key, one of the two is refused with "Rental is not active", and one return is stored.

## Test plan (TDD)

All are component or unit tests of `web/` (Vitest, the HTTP replaced by `HttpTestingController`, the clock by fake timers). Fixtures are real answers, copied from a running API with their envelope, with the days of the cases; the coder takes them from the disposable copy and does not write them from the type. One at a time, in this order, each seen failing first.

| # | Test | Scenarios, cases | File |
|---|---|---|---|
| 1 | `simulateReturn` and `returnMotorcycle` send the address, the body and, the second, the key; give `data`; end after 30 seconds | 1, 7 | `api/api-client.spec.ts` |
| 2 | sending a return forgets every key and the doubt of `Renting` | 14, D302 | `rental/renting.spec.ts` |
| 3 | UT-076: a returned rental shows the day, the penalty, the extra days and what was charged | UT-076 | `rental/rental.spec.ts` |
| 4 | the card of a returned rental opens it | D303 | `rental/rentals.spec.ts` |
| 5 | the route asks the role driver and opens the screen; loading, not found, failed read and read again | SUC-14 E2 | `rental/return.spec.ts` |
| 6 | UT-079 and the date filled on 10, 14 and 20 June | 4 | same |
| 7 | UT-080 to UT-085, each amount equal to the answer | 1 | same |
| 8 | UT-086 to UT-089 | 5 | same |
| 9 | a change of the date takes the amounts away | 2 | same |
| 10 | UT-090, and "Go back" | 3 | same |
| 11 | UT-091, UT-092, two presses at once | 7, 8 | same |
| 12 | UT-094, by the simulation, by the return and by the address | 13 | same |
| 13 | UT-095, UT-096, the date kept, another key for another date | 6, 12 | same |
| 14 | UT-097: lost answer, 500 and 429, the same key again | 9, 10 | same |
| 15 | UT-098: the answer, "Rental is not active", and the end of the 90 seconds | 11 | same |
| 16 | a lost rental, its return (answered, and lost) and the same rental again: another key | 14 | same |
| 17 | leaving cancels the simulation, the return and the wait | 15 | same |
| 18 | the focus goes to the title at each change of state, and to the date after "Choose the date again"; the period in one month, in two and in two years | 6 | same |
| 19 | added by the review: an input event with an empty value writes nothing on the field; the field made again has the date | 16 | same |

Each UT number is in a plain `it`, because the checker of the UI cases finds it only there.

Notes for the code:

- "Ask again while it is still running" (`REPEAT_AFTER`, `REPEATS`, `repeat`) exists in `rental/confirm.ts`. It goes to one place used by both screens, and the tests of the confirmation stay as they are and green.
- The sentences the screen tells apart are in `rental/rental-refusals.ts`; only "Rental is not active" enters. Any other answer that tells the end of a return, but a 404, goes to "date refused" with its own sentence. `tellsTheEnd` is used as it is.
- 401 and 403 are of the interceptor. `focusAfterRender`, `FailedRead`, `sentenceOf` and the classes of `styles.css` are used as they are; a style goes in `styles.css` only if the drawn state needs it.
- The refused date is tied to its field (`aria-invalid`, `aria-describedby`), and the field is `type="date"`, with no `min` or `max`: a limit in the page would be a copy of the rule.
- `area/area.ts` and its test are removed if nothing else uses them.

### In the browser, on a disposable copy of the stack

Script `evidence/browser.mjs`, with `docs/tools/local-browser.mjs` and the way of `../036-driver-rental/evidence/browser.mjs`. Days are moved by SQL on the copy, never by the clock. Waits are for what the new state shows, and never fixed; cases that do not share a rental run at the same time where the copy allows it.

| # | Check | Criterion, case |
|---|---|---|
| R1 | early, on the day, late, on the first day, and a plan with no penalty: each row on the screen equals the field of the answer heard on the network | criterion 1; FT-078 to FT-083 |
| R2 | confirm: the rental is Completed in the database, in its screen and in the list, and the motorcycle is in the available list again | criterion 2; FT-089, FT-090 |
| R3 | each refusal of a simulation and of a return, with the sentence of the running API | FT-084, FT-086 to FT-088, FT-096, FT-098 to FT-101 |
| R4 | the answer cut after the return was stored, then "Try again": one return, the first answer | FT-091, FT-094 |
| R5 | a 500 with the database out, then "Try again" with it back: one return | FT-093; PA-102 |
| R6 | the first request held, tried again: "still being processed", then done by itself; and a claim whose process died, then "Rental is not active" | FT-102, FT-104 |
| R7 | scenario 14 from end to end: two rentals in the database, the second active | D302 |
| R8 | pictures at 1100, 550, 390 and 320 pixels: nothing overflows, no button under 44 pixels; compared with the pictures of the prototype | prototype |
| R9 | keyboard alone from the rental to the return; no error in the console under the policy of the page | accessibility |
| R10 | added by the review: real keys in the date field, in the order of the language of the browser: a whole date, "05" on the day, Backspace on a part; the date simulated and confirmed is the typed one | 16; "Let the driver choose a return date" |

### What the API already proves

FT-073, FT-078 to FT-084, FT-086 to FT-094, FT-096, FT-098 to FT-102 and FT-104 are `automated` in the [functional test cases](../../functional-test-cases.md), each with its test. The screen adds R1 to R7. The 24 hours of FT-092, and the 12 returns at one moment of FT-098, are not sent by a screen: their proof is the one of the API.

### Criteria and proof

| Criterion | Proof |
|---|---|
| The amounts equal the answer of the API for early, on-time and late dates | test 7; R1 |
| After confirming, the rental is completed and the motorcycle is available again | tests 3, 11; R2 |
| Verified on the local Compose stack | R1 to R9 |
| The functional cases listed | the section above; R1 to R7 |
| A component test for each UI case listed | tests 3, 6 to 8, 10 to 15 |
| PA-102 | test 14; R5 |

### Known limit

A motorcycle returned in another tab or device leaves the keys of this page as they are: renting the same motorcycle with the same plan here, after an earlier rental with no answer, would still be given the old answer. It needs a lost answer and two pages at once, and a reload clears it. It goes to `result.md` and to RK-83.

### Records, in the same pull request

- `docs/ui-test-cases.md` (names of the tests, UT-076, UT-092, sections 6 and 7), `docs/functional-test-cases.md` (section 9), `docs/system-use-cases.md` (every "planned (#37)" and "screen of the return is planned"), `docs/requirements-specification.md` (FR-33), `docs/collaborations.md`, `docs/architecture.md`, `docs/test-plan.md`, `README.md`, and "State" and the command rows of `CLAUDE.md`. Search for every place that says the return has no screen, and not only these.
- `docs/risk-analysis.md`: RK-83 gains the return, and the old key after a return, found by the review of #36. A new risk (RK-84) only if something else is found.
- `docs/milestones.md`: D299 to D303.
- `docs/milestone-2/roadmap-andamento.md`: the row T89, the third item of PA-99, PA-149, and the observations of the review of #36: the notice in `/rent` stays after the rental was seen in My rentals; a 403 at the confirmation leaves the doubt on; "Nothing was charged." beside the notice of doubt; fixtures copied in `confirm.spec.ts` and `shell.spec.ts`; the `result.md` of #36 does not say that the characterization was not run.
- `docs/guide/testing.md`: the row of the browser check of this issue, and the counts.
- `docs/roadmap.html` and `docs/roadmap.md`: #37 closed.

## Decisions for the owner

- **PA-149: the card of a returned rental in My rentals gains "Open this rental"**, which the approved prototype does not draw. Recommended, and planned so: with no button, the day, the penalty and the extra days are seen only right after the return. Other option: leave the card as drawn. To change it is one line.
