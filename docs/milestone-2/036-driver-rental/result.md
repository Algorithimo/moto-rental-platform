# Result of #36: Driver screen: available motorcycles, plan choice and start rental

Done on 2027-01-01, by [the plan](plan.md).

## What was done

- `/rent` shows the five plans with their prices and the start of a rental made today, and the free motorcycles in pages; `/rent/confirm` shows the motorcycle, the plan, the dates and the total, rents, and says each refusal where the prototype draws it; `/rentals` and `/rentals/:id` show the rentals of the driver (`web/src/app/rental`).
- The answer of the plans has the start and the expected end of each one, and every answer with a rental has the model and the plate of its motorcycle, with no migration and no new endpoint (D287, D288).
- A request whose end is not known is repeated with the same `Idempotency-Key`, and the page says that the person may have a rental already until an answer tells the end (D289 to D292, `rental/renting.ts`).
- The failed read, "You are not registered as a driver yet" and the move of the focus went to `web/src/app/tell`, used by these screens and the ones of #33 and #35 (D297).
- PA-139 (the width of the screens stays) and PA-140 (FT-030 is a case of #36) were decided by the owner on 2027-01-01.

## The criteria, one by one

| Criterion | State | Proof |
|---|---|---|
| A driver with an allowed licence starts a rental and the motorcycle leaves the available list | met | UT-060; B1 in [browser.txt](evidence/browser.txt) |
| Each rejection shows a clear message | met | UT-061 to UT-067; B3 |
| Verified on the local Compose stack | met | B1 to B18 |
| The functional cases | met, but for what is of another issue or of the API alone, as the plan says: FT-052 changing by itself (#69, #70); FT-058 and FT-060, which a screen does not send, and the 24 hours of FT-056, by the tests of the API | the table "Criterion and proof" of the plan |
| Each of UT-051 to UT-054, UT-057 to UT-075, UT-077 and UT-078 has a component test | met | the tests with those numbers |
| PA-102: a 500 at the confirmation shows the error of the API and keeps what was chosen | met | UT-068; B11 |

## In the browser

B1 to B18 pass ([browser.txt](evidence/browser.txt), pictures `evidence/36-*.png`), on a disposable copy of the stack, with Edge. The checks of #32 and #35 were run on the same commit ([32](evidence/browser-032.txt), [35](evidence/browser-035.txt)).

- The policy of the page that `curl` receives is the one of the server. The one that the browser receives has the address of the antivirus of the machine in it; without that address the directives are the same (B18).
- The pictures at 1100 and 390 pixels were read beside the states of the prototype. The sentences, their order and what is shown are the same. The differences: the screens are wider and the buttons are not of the whole width (PA-139, D298); My rentals has the pager of the other lists also with one page, which `rentals-list` does not draw.
- No defect of the application was found by the run. The focus on the title of each state of the confirmation (B15) was missing and was added before it, with its test seen failing.
- The skill `impeccable` was not run: reading the pictures gave nothing of finish that would change without changing sentences, order, content or width.

## Known limits

- **Two tabs, the same motorcycle, the same instant.** With two plans asked at once for one motorcycle, the one that loses can read "Someone rented it first" when it was the person. One rental is stored.
- **A first request that never ends.** After 90 seconds of "still being processed" the screen says "No answer arrived", which is the state that has "Try again" (D292).
- The choice and the doubt live in the memory of the page: after a reload or a new sign-in, only My rentals tells what was stored (D290).
- `crypto.randomUUID` exists only in a secure context: `localhost` is one, and the published address has to be HTTPS (Milestone 5).
- Firefox and Safari were not checked.
- `docs/milestone-2/087-screen-prototype/evidence/deliberate-breaks.mjs` takes an open point of #36 as its example and is out of date; it is evidence and was not corrected.

## How the practice worked

BDD and TDD with the approved cases as the specification. The cases said what each state shows; what they did not say, and the scenarios of the plan added, was the answer that is lost after the rental was stored, which is where the decisions and most of the tests of `renting.ts` came from. Two gaps were seen only by writing the tests and the browser check: a first request turned away by the limit of requests leaves no doubt (the table of the plan was corrected), and the focus of the confirmation. The run in the browser needed corrections in its own script before it passed (a page that holds 20, a link to the screen already open that reads nothing again), and none in the application.

## What differs from the plan

- The skill `impeccable` was not used.
- The warning of D291 is also a component of its own, `rental/unsure.ts`, shown in `/rent` and in the confirmation.
- UT-077 is one plain test, and the 400 of a text that is not an id another, because the checker of the UI cases finds a number only in a plain `it`.
- In section 9 of the functional test cases #37 receives FT-072 too: SUC-13 is its screen for what comes after a return, and the checker asks each case of that use case of it.

## The quality gate

On the commit `4e043f8`: build with no warning, format, 901 unit and 901 integration tests, 405 tests of `web/` with lint and build, the 55 requests of the guide of the API ([gate](evidence/gate.txt)), and the checkers of the [pages guide](../../guide/pages.md) ([checkers](evidence/checkers.txt)). The commits after it add these proofs only.
