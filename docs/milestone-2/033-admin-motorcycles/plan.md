# Plan of #33: Admin screen: motorcycle list and registration

Approach: bdd+tdd

Issue: [#33](https://github.com/Algorithimo/moto-rental-platform/issues/33). Written on 2026-12-30 against `main` at `b1cc858`.

## Practice

**BDD + TDD, specification by example**, as labelled: the administrator sees something new, with normal cases, boundaries and errors. The examples were approved before: [UT-009 to UT-021](../../ui-test-cases.md) and the [prototype](../../prototype/README.md). This plan does not write their text again: the scenarios below are the ones those cases leave open (the rules of the fields, the 500 of PA-102, where the new motorcycle is found, the failures). Each becomes a component test, one at a time: red, green, refactor.

### How it is today

- `/motorcycles` is the stand-in `web/src/app/area/area.ts`: a title, "This screen is not built yet" and the status of one read.
- The API has all that is needed: `GET /api/admin/motorcycles?plate=&page=&pageSize=` (order of the plates, 20 in a page by default, with `page`, `pageSize` and `total`) and `POST /api/admin/motorcycles`. **No C# file changes.**
- A refusal is problem details: `errors` by field, or `detail` ([ADR 0007](../../adr/0007-error-shape-and-status-codes.md)). Every value of `errors` is a list of sentences.
- `auth.interceptor.ts` sends the token, renews it on 401, shows the screen of a 401 or 403, and still gives the error to who asked.
- `web/src/styles.css` has six lines. `@angular/forms` is not installed.
- `POST /api/admin/motorcycles` takes no `Idempotency-Key` (question 1 of [ADR 0009](../../adr/0009-idempotency-key.md)): a repetition is refused with "Plate already exists".

### How it will be

```
web/src/app/
  api/api-client.ts                 gains motorcycles(...) and registerMotorcycle(...), with their types
  api/refusal.ts                    what an error of the API says: the sentence, the fields, or that no answer arrived
  motorcycles/motorcycle-list.ts    /motorcycles       UT-009 to UT-016
  motorcycles/motorcycle-form.ts    /motorcycles/new   UT-017 to UT-021, PA-102
  motorcycles/motorcycle-rules.ts   the rules of the four fields, with the sentences of the API
  area/areas.ts                     "reads" becomes optional: a built screen has none
  app.routes.ts                     the two screens, role admin; the stand-ins only for areas with "reads"
  shell/shell.ts                    classes and a <main>, as drawn; no new behaviour
web/src/styles.css                  the parts of docs/prototype/style.css that these screens use
```

- Both addresses have the role `admin` and are inside the shell. "Motorcycles" stays marked in the menu on `/motorcycles/new`, as drawn.
- The search and the page are in the memory of the screen, not in the address: a reload shows the first page. No case asks for more.
- The size of a page is not sent: the screen uses `pageSize` and `total` of the answer. The tests answer with 5, as the cases say.
- `statusOf` and `Area` stay for #34 to #36.

### Decisions taken in this plan

Under the standing instruction; they enter the table of `docs/milestones.md`.

| # | Decision | Why, and what was not chosen |
|---|---|---|
| D248 | The types of the client stay written by hand, now for the first documented bodies: D233 and D189 are looked at again and kept. Each call of these screens has a limit of 30 s, the renewal of the token included | Two operations and one shape of list. A difference between the types and the API is seen by the browser check here and by #38 later. Not chosen: types generated from the document of the API, which needs a versioned document and one more check in the pipeline; to be looked at when hand-written types cause a defect. With no limit, "Registering" would stay for as long as the browser waits |
| D249 | The screen checks the four fields before sending, with the sentences of the API, and the API has the last word: what it refuses is shown in the same places. The last year accepted is next year by the clock of the browser. The form uses no package | The issue asks for the rules in the screen, and UT-019 for the four mistakes together, the year among them. No answer of the API brings its year. A browser with a wrong clock, or in another time zone on the night of the new year, can refuse a year that the API takes, and the sentence shows the range used (RK-72). Not chosen: an endpoint with the rules, which changes the API; leaving the year to the API, so the four are not told together; `@angular/forms`, one more package for four fields whose errors also come from the API by name |
| D250 | After a registration, the list opens on the page that has the new motorcycle, found by the screen: it reads page 1 and then halves the interval, comparing plates, until the page that has it. The plate goes to the list in the state of the navigation, not in the address | UT-016 asks for its row marked in "Page 2 of 2, 8 motorcycles", and the API does not say in which page a plate is. With 20 in a page: 1 read up to 20 motorcycles, 2 up to 40, about 12 with 50,000. A read may cost two of the 100 requests a minute, because of its preflight. Not chosen: a list filtered by the plate, which shows "1 motorcycle" and not what was approved; an answer of the API with the position, which changes the API. An address that says "registered" would say it to whoever opens it (the lesson of the review of #32) |

## Alternatives considered

| Practice | Why not |
|---|---|
| TDD alone | The behaviour is seen by a person and has several cases; only the client and the rules of the fields are logic with no scenario |
| Visual regression, comparing images | Out of #38, and no case asks for it. The look is compared by a person with the prototype, in screenshots |
| End to end in the pipeline | It is #38. Here a script runs a real browser once and its output goes to `evidence/` |
| Contract test between the screen and the API | See D248. C3 compares the sentences of the screen with the ones of the running API |

## Behaviour (BDD)

Every scenario starts with an administrator signed in. The day is 10 June 2030. Unless said, nothing is stored by the platform in a refusal.

### Consult the fleet

UT-009 to UT-015 are the scenarios of the loading, the list, the second page, the search, the two empty states and the 500. Added:

**S1. The search ignores the spaces around it, and a blank one brings the whole list**
- Given the seven motorcycles
- When the administrator searches ` abc `, and then a field with only spaces
- Then the API is asked for `abc`, and then for the list with no filter

**S2. A search with more than one page keeps the filter**
- Given a search `a` that finds 7 motorcycles, 5 in a page
- When the administrator presses "Next"
- Then page 2 of the same search is asked for, with "Page 2 of 2, 7 motorcycles" and "Clear the search"

**S3. Only the last thing asked for is shown**
- Given the list still loading
- When the administrator searches `abc`, and the first answer arrives after it
- Then only the result of `abc` is shown, and the first request was cancelled

**S4. The page asked for no longer exists**
- Given page 2 of 2, and motorcycles removed by somebody else until 5 are left
- When page 2 is read again, by "Next" or "Previous", and comes empty with a total of 5
- Then the last page that exists is read: "Page 1 of 1, 5 motorcycles", and never "Page 2 of 1"

**S5. The search has a character that the API refuses (FT-018)**
- Given an API that answers 400 with the sentence in the field `plate`
- When the administrator searches
- Then that sentence is shown, with the search as typed

**S6. Too many requests**
- Given the limit of requests was passed
- When the list is read
- Then "Too many requests. Try again in 20 seconds", the sentence of the API, is in the place of the one of UT-015, with "Try again"

**S7. The list gets no answer**
- Given a request with no answer in 30 s, or a lost connection
- When the list is read
- Then the screen is the one of UT-015, as section 6 of the UI cases says, and "Try again" reads again

### Register a motorcycle

UT-016 to UT-021 are the scenarios of the success, the form, the wait, the mistakes, the plate that exists and no answer. Added:

**S8. The rules of each field** (the ones of `CreateMotorcycleRequestValidator`)

| Field | Refused | Sentence | Accepted |
|---|---|---|---|
| Identifier | empty, only spaces | Identifier is required | 50 characters; one that another motorcycle has (FT-021) |
| Identifier | 51 characters | Identifier must not exceed 50 characters | |
| Year | empty, only spaces | Year is required | 1900, 2031 |
| Year | `20a4`, `2024.5` | Must be a whole number | ` 2024 ` |
| Year | 1899, 2032 | Year must be between 1900 and 2031 | |
| Model | empty, only spaces | Model is required | 100 characters |
| Model | 101 characters | Model must not exceed 100 characters | |
| Plate | empty, only spaces | Plate is required | `ABC1234`, `ABC1D23`, `abc1d23`, ` abc1d23 ` (FT-020) |
| Plate | `PQR-234`, `ABC12345`, `AB11234` | Plate must be in format ABC1234 or ABC1D23 | |

With a mistake, nothing is sent. Each field has only its first mistake. What is accepted is sent as typed, with the year as a number: the API puts the plate in capitals.

**S9. A mistake that only the API sees**
- Given a year that the clock of the browser accepts and the API does not
- When the administrator presses "Register" and the API answers 400 with the sentence in `year`
- Then that sentence is under the year, "Correct the field below. Nothing was registered" is on top, and what was typed stays

**S10. An unexpected error while registering (PA-102)**
- Given an API that answers 500 with "An error occurred while processing your request"
- When the administrator registers `MOTO-2024`, 2024, `Model A`, `PQR2S34`
- Then that sentence is shown, the four values stay, the fields and "Register" are open again, and no sentence says that nothing was registered, because after a 500 the platform may have done it
- And pressing "Register" again registers it once, or shows "Plate already exists" when the first one was stored

**S11. One registration for each press**
- Given the form filled
- When "Register" is pressed twice, or Enter is pressed while it runs
- Then one request is sent

**S12. The answer was lost after the motorcycle was stored**
- Given UT-021 on the screen, and `PQR2S34` stored
- When the administrator presses "Register" again
- Then "Plate already exists", and one motorcycle is stored; "Open the list" shows it

**S13. The administrator leaves while it registers**
- Given "Registering" on the screen
- When a link of the menu is pressed
- Then the other screen stays: the late answer moves nobody. The motorcycle may have been stored, and the list, read when it opens, shows it if so

**S14. The new motorcycle is on another page**
- Given 8 motorcycles after the registration, 5 in a page, `PQR2S34` the seventh
- When the list opens
- Then "Motorcycle PQR2S34 registered" is shown at once, page 1 and then page 2 are read, and its row is marked in page 2 of 2 (UT-016)
- And with 200 motorcycles, 5 in a page, at most 7 pages are read

**S15. The new motorcycle is not found**
- Given `PQR2S34` removed, or its plate changed, by somebody else right after the registration
- When the list looks for it
- Then the search ends: the page where it would be is shown, with no row marked, and the sentence stays, because it was registered

**S16. The list fails after the registration**
- Given the motorcycle registered, and a 500 or no answer in one of the reads
- When the list opens
- Then "Motorcycle PQR2S34 registered" stays, with the error of the list below it, and "Try again" looks for the page again. Nothing is registered again

**S17. The sentence is said once**
- Given "Motorcycle PQR2S34 registered" on the screen
- When the administrator searches, changes the page, leaves and comes back with Back, or reloads
- Then the list has no such sentence and no row marked

**S18. A driver opens the address of the form**
- Given a driver signed in
- When they open `/motorcycles/new`
- Then "Your account may not open this page" (UT-007), and nothing of the form

**S19. After a refusal, the keyboard is where the correction is**
- Given the fields closed while it registers, which takes the focus from the button
- When a refusal arrives
- Then the focus is on the first field with a mistake, or on the title when no field has one

### What happens in each failure

| Leans on | Failure | What the administrator receives | What is stored | Test |
|---|---|---|---|---|
| The limit of 30 s on the registration | It passes | UT-021. The request is cancelled in the browser; the API may finish it | Nothing, or the motorcycle once | 6, UT-021 |
| The same | The API answers a 500 after it | UT-021 too: also true | As above | 6 |
| The registration | Its answer is lost, or cannot be read (a 201 with a body that is not JSON) | UT-021 | The motorcycle | 3, UT-021, C6 |
| The same | It is repeated by the person | "Plate already exists" | One motorcycle and one event, by the unique index | S12, C6 |
| The same | Another administrator registers the same plate at the same moment | One gets UT-016 and the other UT-020 (FT-024) | One | UT-020 |
| The same | The API saves, loses the answer of its database and tries again by itself | "Plate already exists", as today. Not changed here; the list shows the motorcycle | One | – |
| The limit of requests | 429 at the registration | The sentence of the API on top, what was typed stays | Nothing | 23 |
| The renewal of the token (#32) | The token ended: 401, renewed, repeated | Nothing is noticed: "Registering" goes on | Once: what got a 401 stored nothing | interceptor tests, C8 |
| The same | The renewal is refused, or the provider does not answer | UT-006 or UT-005; what was typed is lost (PA-126) | Nothing | 24 |
| The same | The role was taken away: 403 | UT-007 | Nothing | 24 |
| The limit of 30 s on a read | It passes | UT-015 | – | 6, S7 |
| The search for the page of the new one | Motorcycles enter or leave while it looks | It ends all the same, because each read cuts the interval: S14 or S15 | – | S14, S15 |
| The same | The administrator searches or leaves meanwhile | The search for the page is cancelled | – | S3, S17 |
| The state of the navigation | Lost by a reload, which passes by the provider | The first page, with no sentence | – | S17 |

## Test plan (TDD)

Vitest and jsdom, no network and no browser. Behind a fake: the API (`HttpTestingController`), the provider (`FakeProvider`) and the clock (`vi.setSystemTime`; only `Date` is faked where a navigation is awaited). The screens are opened by their address with `provideApp` and `RouterTestingHarness`, and pressed as a person does.

The test of a case is named `it('UT-009 ...')`, with single quotes and not `it.each`: `check-ui-cases.mjs` looks for that form. The seven motorcycles and `PQR2S34` are typed once, in a fixture beside the specs.

| Order | File in `web/src/app` | Test |
|---|---|---|
| 1 | `api/refusal.spec.ts` | `reads the sentence and the fields of a refusal of the API` |
| 2 | | `says the sentence of an unexpected error when the answer is not of the API`: a 502 with a page, an empty body |
| 3 | | `tells an answer that never arrived`: status 0, the limit of time, a 201 that cannot be read |
| 4 | `api/api-client.spec.ts` | `asks for a page of the motorcycles, with the part of the plate only when there is one`; `a&b` is sent escaped |
| 5 | | `registers a motorcycle with what was typed` |
| 6 | | `gives up after 30 seconds and cancels the request`: the list and the registration; nothing at 29,999 ms |
| 7 | `motorcycles/motorcycle-rules.spec.ts` | S8, one row for each value of the table, with the day at 10 June 2030; and the last year moves with the clock |
| 8 | `auth/guards.spec.ts` | `/motorcycles/new` enters the addresses of the administrator: S18 |
| 9 | `area/area.spec.ts` | Moves to `/notifications`: `/motorcycles` is no stand-in any more |
| 10 to 16 | `motorcycles/motorcycle-list.spec.ts` | UT-009, UT-010, UT-011, UT-012, UT-013, UT-014, UT-015 |
| 17 | | S1, S2, S3, S4, S5, S6, S7, one test each |
| 18 to 22 | `motorcycles/motorcycle-form.spec.ts` | UT-017, UT-018, UT-019 (nothing is sent), UT-020, UT-021 (status 0, and the limit of time) |
| 23 | | S9; S10, `an unexpected error shows the sentence of the API and keeps what was typed (PA-102)`; the same with a 429; S11, S12, S13, S19 |
| 24 | | `a 401 or a 403 shows no error of the form: the page of each takes its place` |
| 25 | `motorcycles/motorcycle-list.spec.ts` | UT-016, from the form to the list, with S14 for 8 motorcycles; "See the notifications" leads to `/notifications` |
| 26 | | S14 with 200 motorcycles, for the first, the last and one in the middle: at most 7 reads; S15, S16, S17 |

UT-010 also reads the headings of the table and its order. UT-011 presses "Previous" too. UT-012 and UT-014 press "Clear the search" and see the whole list. UT-015 presses "Try again". UT-019 also checks `aria-invalid` and that each sentence is tied to its field.

A test that starts green is shown failing by changing the code on purpose. The red and green go to `evidence/unit-red-green.txt`.

### In a real browser, on a disposable copy of the stack

A new `evidence/browser.mjs`, run by hand against the copy `i28` of `docs/milestone-2/028-api-authorization/evidence/local-copy.sh` (`make`, then the script, then `remove`). The copy is made from the last commit, so commit first. It needs 4200, 8080, 8180, 8090 and 8091 free; if one is taken, tell the owner and stop nothing. No `.env` of this machine is read: the script writes random passwords in the one of the copy, as the script of #32 does.

**The part of that script that drives the browser moves to `docs/tools/local-browser.mjs`**, and both use it, so it is not written twice; #34 to #37 use it too. The script of #32 changes where it expects the stand-in at `/motorcycles` (the text of B1, and "Ask the API again", which becomes "Search" for the administrator), and is run once more, whole: it takes about ten minutes.

| # | Check | Expected |
|---|---|---|
| C1 | Sign in with no motorcycle stored; register `PQR2S34` | UT-013, UT-017, UT-016; one row in the database of the copy (criterion 1) |
| C2 | Register `pqr2s34` | "Plate already exists"; one row (criterion 2) |
| C3 | Send the mistakes of UT-019 by the screen, and the same body straight to the API | The screen sends nothing; the four sentences of both are the same, the year too (RK-72) |
| C4 | Store 25 by the API; "Next", "Previous", search `abc` and `zzz`, clear; register one of the second page | As UT-010 to UT-014; its row marked in page 2, with 2 reads |
| C5 | Stop the database of the copy; read the list and register; start it and register again | The sentence of the API in both, which also proves that the browser can read a 500 from the other origin; what was typed stays; then it is registered |
| C6 | Drop the answer of a registration in the browser, after the API answered; press "Register" again | UT-021; "Plate already exists"; "Open the list" has it; one row |
| C7 | Sign in as the driver and open `/motorcycles/new` | UT-007 |
| C8 | Lower the life of the token at the provider of the copy, wait for its end with the form filled, register | 401, one renewal, 201; what was typed was not lost |
| C9 | The console in every step | No violation of the policy but the ones of the antivirus of the machine; no error thrown |
| C10 | Screenshots of each state at 1100 and 390 pixels, beside the same state of the prototype; the form sent with the keyboard alone | Read by a person: same fields, order and sentences; nothing cut |
| C11 | Added while it was built, asked by the owner on 2026-12-30 (PA-119): let the token end with the provider of the copy stopped, press "Register"; start the provider and press "Try again" | The person is put out: "Sign-in is unavailable now. Try again later", "You were signed out" and the sentence of the session that may be open; nothing in the browser and nothing registered; then signed in anew |

The output goes to `evidence/browser.txt` and the pictures to `evidence/33-*.png`.

### Quality gate

In `web/`: `npm ci`, lint, tests, build under the 500 kB of `angular.json`, `npm audit --omit=dev`. The whole .NET suite once, unchanged (754 and 764). The smoke test, in the copy. Every checker of the pages.

| Criterion | Proved by |
|---|---|
| The administrator registers a motorcycle and sees it in the list | UT-016, S14, C1, C4 |
| A duplicate plate shows the API error | UT-020, C2 |
| Component tests run in CI | The job "Front end" already runs `npm test`; the run of the pull request |
| Verified on the local Compose stack | C1 to C10 |
| UT-009 to UT-021 | the tests with those numbers |
| A 500 keeps what was typed (PA-102) | S10, C5 |
| FT-012, FT-013, FT-014, FT-015, FT-018 | UT-010 and C4; UT-012; UT-013, UT-014 and S4; UT-011; S5 |
| FT-019, FT-020, FT-021 | UT-016 and C1; S8 and C2; S8 |
| FT-022, FT-023, FT-024 | UT-016 (nothing is said about a notification but the link); UT-019, S8 and C3; UT-020 and C2 |

This is the part of the screen. What the API answers and stores in these cases, and the tests still missing of it, stay with #323.

### Order of the work

1. Tests 1 to 9.
2. The parts of the style of the prototype, the classes of the shell, tests 10 to 24.
3. Tests 25 and 26.
4. `local-browser.mjs`, C1 to C10, and the script of #32 again.
5. **Last, with everything green: one pass with the skill `impeccable`** on the two screens and the shell. It changes `styles.css` and classes in the templates, and no sentence, field, order, address or test. The tests, the build, C9 and C10 are run again after it.
6. The pages and the checkers.

One commit for each red, green, refactor.

## Files the coder may touch

- `web/src/**`, except `auth/` (only `guards.spec.ts`), `config/` and `main.ts`. In `signin/`, `home/` and `not-found/`, only classes in the templates, because the new style reaches their buttons.
- `docs/tools/local-browser.mjs` (new); `docs/milestone-2/032-angular-login/evidence/browser.mjs`, as said above.
- `docs/milestone-2/088-ui-test-cases/evidence/deliberate-breaks.mjs`: its breaks (j), (l) and (v) use UT-009 and UT-012 as cases of an open issue; they move to a case of #34.
- The pages below and this folder.

**Not touched:** `MotorcycleRental/**`, `.github/`, `infra/`, `web/package.json`, `web/package-lock.json`, `web/angular.json`, `web/nginx.conf.template`, `docs/prototype/`. Nothing here needs them: the policy already allows the API, and no address ends with what a person typed. If a test asks for one of them, stop and say so.

## Pages of record

| Page | Change |
|---|---|
| `docs/roadmap.html`, `docs/roadmap.md` | 33 in `SNAPSHOT.closed`, and the date; a row in the timeline |
| `docs/milestone-2/roadmap-andamento.md` | The row of the task; PA-126 |
| `docs/milestones.md` | D248 to D250 |
| `docs/risk-analysis.md` | RK-72: "The screen refuses what the API accepts, or shows wrong what it answers, because the rules of the fields and the types of the answers are a copy". Product, 1 x 2, 2 Low, FR-32; kept by S8, S9 and C3. A line in section 6. Counts: RK 46, Low 19, Product 22, and the two "of 45" of section 7; version |
| `docs/threat-model.md` | "45 risks" becomes 46 |
| `docs/ui-test-cases.md` | UT-009 to UT-021 in the form ``component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` `` (UT-009 to UT-016) or `motorcycle-form.spec.ts` (UT-017 to UT-021), keeping "end to end (#38)"; "No case is automated yet"; the row of the 500 in section 6, done for `new`; version |
| `docs/functional-test-cases.md` | The row of #33 leaves section 9, because the script refuses a closed issue there; a row for RK-72 in section 10, with FT-012 and FT-019; version. **Nothing else:** #323 is changing this page, so merge `main` just before |
| `docs/system-use-cases.md` | Section 2: SUC-02 and SUC-03 "exists (#33)". The cards: "planned by the prototype (`fleet`) and built in `web/src/app/motorcycles` (#33)", and the same with `new`; the word "planned" stays for `check-prototype.mjs`. SUC-01, step 4: "The areas of #34 to #37"; version |
| `docs/architecture.md` | The row of the front end: the fleet exists, the others are planned (#34 to #37); version |
| `docs/collaborations.md` | Section 5: what the front end does since #33 with 400, 409, 429, 500 and no answer. In these screens it is the person who repeats, not the application; what is of a rental or a return stays planned (#36, #37); version |
| `docs/requirements-specification.md` | FR-32 from Planned to Partial (#34 is left), and any count of states; version |
| `docs/test-plan.md` | The row of the component tests; finding 1, looked at again (D248); version |
| `docs/guide/testing.md` | The number of tests; the row of the browser check, with the two scripts and `docs/tools/local-browser.mjs` |
| `README.md` | What the front end does: the fleet and the registration; the areas not built are of #34 to #37 |
| `CLAUDE.md` | State, the number of tests, RK 46. In the pattern of a new screen: an error of the API is read by `api/refusal.ts`; a screen shows no error of its own for 401 and 403; the rules of a form are a copy whose sentences the browser check compares |

Then `check-artifacts`, `check-references` (lines of `web/src` cited by pages may move), `check-roadmap`, `check-ui-cases`, `check-test-cases`, `check-use-cases`, `check-prototype`, `check-collaborations` and `check-architecture`, with their output in `evidence/checkers.txt`.

## Decisions for the owner

**PA-126. What was typed is lost when the session ends during a registration.** The token is renewed by itself, so this happens only when the session at the provider is over (30 minutes idle, 10 hours, signed out elsewhere) or the provider is down. The person then sees "Your session ended. Sign in again" or "Sign-in is unavailable now", as approved, signs in and comes back to an empty list or form. Nothing was stored. PA-102 decided to keep what was typed on a 500, and nobody was asked about this.

| | As it is, lost (recommended, and planned) | Kept |
|---|---|---|
| What the person does | Types four fields again | Presses "Register" again |
| Cost | None | The form goes to `sessionStorage` through the trip to the provider, in every form; the sign-up has personal documents, which D236 keeps out of there |

## Not confirmed

1. That PostgreSQL orders the plates as JavaScript compares them (digits before letters). The image is `postgres:16-alpine`, and a plate has only A to Z and 0 to 9. If another collation ordered them otherwise, S15 would be seen: the search ends, with no row marked. C4 looks at it here.
2. That a 500 reaches the browser with the CORS header when the database is down. The order in `Program.cs` says so, and tests exist for a 401 and a 429, not for a 500. Without it the browser gives status 0, and the screen would show UT-021 in the place of the error of the API. C5; if it fails, it is a defect of the API: stop and say so.
3. That `Router.currentNavigation()` still has the state when the list is created, in Angular 21.2. The signal and `trigger`, which tells Back from a registration, were read in its types and source, and not run. Test 25.
4. How long the API takes to answer 500 with the database stopped. If more than 30 s, C5 sees UT-021: then the limit is looked at again.
