# Plan of #36: Driver screen: available motorcycles, plan choice and start rental

Approach: bdd+tdd

Issue: [#36](https://github.com/Algorithimo/moto-rental-platform/issues/36). Written on 2027-01-01 against `996212f`. Code paths are given from the root, or from `web/src/app/` and from the projects of `MotorcycleRental/src/` when they are short.

## Practice

BDD and TDD, specification by example: the cases are the approved ones (FT-030, FT-049 to FT-058, FT-060, FT-062 to FT-068, FT-070 to FT-073; UT-051 to UT-054, UT-057 to UT-075, UT-077, UT-078), and the scenarios below add what they do not say: above all, the answer that is lost after the API stored the rental. No other practice fits better: the behaviour has many cases and the prototype is already approved.

**There are C# changes, five and small, with no migration, no new endpoint and no change of who may do what.** They are in slice 1. If the coder finds that another one is needed, that is a stop: tell the caller first.

### How it is today

- **The API** rents (`RentalService.CreateAsync`), with `Idempotency-Key` ([ADR 0009](../../adr/0009-idempotency-key.md)): an answer below 500 is kept for 24 hours and given again, **refusals included**; a 500 frees the key; while the first request runs, a repeat gets 409 with `Retry-After: 1`, and a claim whose process died is freed after 60 seconds; the same key with another body is 422. A client that leaves does not stop the operation.
- **No answer brings the day a rental would start.** The plans have prices only, and the day is the one of the business (`BusinessClock`), not of the browser. The rule (starts on the next day, ends after the days of the plan) is inside the private constructor of `Rental`.
- **The answer of a rental has the id of the motorcycle only.** The list of the rentals of a driver does not read the motorcycle; the reading by id reads it and does not tell it.
- **A motorcycle with any rental cannot be removed**, so a rental always has its motorcycle. Its plate can change after the return.
- **The page cannot read** `Retry-After`, `Idempotency-Replayed` or `Location`: CORS exposes no header.
- **The order of the refusals**: not registered, category, active rental, photo, motorcycle not found, motorcycle taken. All are 409 but "Motorcycle not found", 404.
- **The front end** shows "This screen is not built yet" (`area/area.ts`) at `/rent` and `/rentals`, and that component asks the API for a status (`ApiClient.statusOf`), which its comment says that #36 removes. The interceptor renews a token once and repeats the same request, its headers included.
- The block of a failed read with "Try again" is written in five places, the one of "You are not registered as a driver yet" in two, and the move of the focus in three.

### How it will be

| Address | What it shows |
|---|---|
| `/rent` | The day of the start, the plans, the free motorcycles by page |
| `/rent/confirm` | The choice, the confirmation, and every answer to it, in the same address. With nothing chosen it goes to `/rent` and leaves no entry in the history |
| `/rentals` | The rentals of the driver, by page |
| `/rentals/:id` | One rental |
| `/rentals/:id/return` | "This screen is not built yet", until #37 |

The menu does not change: "Rent" and "My rentals" stay marked inside their addresses.

**C#, each in one line:**

1. `Domain/ValueObjects/RentalPeriod.cs`: a factory `RentalPeriod.Of(plan, createdOn)` has the rule of the two dates, and the constructor of `Rental` calls it.
2. `Domain/Entities/Rental.cs`: `Create` sets `Motorcycle` as it sets `Driver`.
3. `Application/DTOs/Rental/RentalPlanResponse.cs` and `RentalService.GetPlansAsync`: each plan gains `startDate` and `expectedEndDate`, for a rental made today by the clock of the business.
4. `Application/DTOs/Rental/RentalResponse.cs` and `Mappings/RentalMappingExtensions.cs`: `motorcycleModel` and `motorcyclePlate`, after `motorcycleId`.
5. `Infrastructure/Repositories/RentalRepository.cs`: the list of a driver includes the motorcycle, a join in the statement that already exists.

With them go the XML comments of these types and of `RentalsController.GetPlans`, which are the text of the document of the API.

### Decisions taken in this plan

Taken by the recommended option, under the standing instruction. They enter `docs/milestones.md`. D286 was skipped on purpose.

| # | Decision | Why, and what was not chosen |
|---|---|---|
| D287 | The day of the start and of the expected end come from `GET /api/rentals/plans`; the total comes from there too, as today. No amount and no date is calculated in the page | FT-053. The browser does not know the zone of the business, and a second copy of the rule could disagree with what is stored. Not chosen: a calculation in the page; a new endpoint of preview (one more trip, endpoint and row of the matrix for two dates); a field with "today" (the page would still add the days). The plans stay public; a date is not a secret. Cost: a cache of this answer (#39) has to end at the midnight of the business |
| D288 | The model and the plate of a rental are the ones the motorcycle has now | They are read, not copied, so there is no column and no migration. The plate changes only after the return, and the rental then shows the new one. Not chosen: a copy in the rental, which no case asks for |
| D289 | The page keeps one key for each choice whose end it does not know, and uses it again only for that same choice. Any answer that tells the end (201, 400, 404, 409 but "still running", 422) ends that key, and the next press makes a new one | A new key after a lost answer would lose the replay; the old key after a refusal would give the same refusal for 24 hours, also after the photo was sent or the motorcycle was freed. Not chosen: a key for each screen opened; a key for each press |
| D290 | The choice and the keys live in the memory of the page, in one service, and in no storage | As the tokens. They go with a reload or a new sign-in; what remains is the rule of the API, one active rental for each driver, so a second rental is still impossible |
| D291 | While the end of a request is not known (a request turned away by the limit of requests, 429, did not run and leaves no doubt by itself), `/rent` and the confirmation say "We do not know how your last request to rent ended. You may have a rental already." with a link to My rentals, and a 500 never says that nothing was stored (the warning is `rental/unsure.ts`, shown by both screens) | A screen that says something false about what was stored is what the review of #33 and #35 found (RK-83). The sentence is not in the prototype: it is added to a case the prototype does not draw, and takes the place of none |
| D292 | "First request still running" is asked again by the page each 3 seconds, for up to 90 seconds, with the same key; then the state of no answer, with "Try again" | UT-069. `Retry-After: 1` cannot be read by the page, and one a second would spend 60 of the 100 requests a minute of the address. 90 is more than the 60 seconds of a claim, so FT-070 ends inside it. Not chosen: exposing the header in CORS |
| D293 | 404 is known by its status. "Already has a rental", "not available", "changed by another request" and "still running" are known by their sentence, in one file; category, photo and registration by reading `GET /api/drivers/me` after any other 409 | UT-066 asks it for the photo. The sentences are compared with the running API in the browser check, as D270 did. If one changes, the person still reads the new sentence, with "Change plan or motorcycle". Not chosen: a code in the problem details, which changes the contract of every refusal; a read of `/me` before each confirmation, which costs a request to who is fine |
| D294 | "Rented. It starts tomorrow, ..." after the first press; "Rented. It starts on ..." when the answer came by a repeat | A repeated answer may have been made before midnight, and "tomorrow" would then be false. UT-069 asks for the state `confirm-done`, which it is |
| D295 | "Return this motorcycle" is a link to `/rentals/:id/return`, served until #37 by the component of the screens not built, now with no request to the API | The button is in the approved prototype (UT-075). Not chosen: hiding it, or a button that does nothing |
| D296 | A rental already returned, opened by its address, shows "Completed", the plan, the dates, "Charged" and "Back to my rentals", with no button to return. "Open this rental" is on the card of an active rental only, as drawn | The rest (day of the return, penalty, extra days, and the way to it from the list) is UT-076, of #37 |
| D297 | Three things are taken out to one place, because this issue would write them for the third time or more: the failed read with "Try again", "You are not registered as a driver yet", the move of the focus. The busy message stays as it is, one line of HTML | The register of #35 asked it of the third form. The errors by field are not taken out: no field is typed here |
| D298 | The width of the screens stays as it is (PA-139, decided by the owner), wider than the prototype on a computer | Recorded, not changed |

## Alternatives considered

| Alternative | Why not |
|---|---|
| `verification` with the prototype as the reference | The screen has branches that a picture does not prove: repeats, keys, races |
| `tdd` only | The cases are the language of the business and are already approved |
| The dates calculated in the page, and no C# for FT-053 | D287 |
| Confirmation in a dialog over the list | The prototype draws a screen; a dialog has its own keyboard rules |
| The choice in the address (`/rent/confirm?plan=...`) | A reload would open a confirmation with dates and a motorcycle that may be old, and Back after the rental would open it again |
| Asking `/me` and the rentals first, and hiding "Confirm" from who cannot rent | Three reads for a hint that can be old a second later; the API decides, and UT-061 to UT-067 draw its answers |
| A library of retries or of state | Nothing here needs more than rxjs and signals, which are there |

## Behaviour (BDD)

D1 has category A and the photo received; D2 has category B; today is 10 June 2030 in the zone of the business. M1 is `ABC1D23`, Model A. Sentences in quotation marks are the ones of the prototype or of the API.

### Choose

- **UT-051.** When D1 opens Rent, then "Loading motorcycles and plans".
- **UT-052, FT-049, FT-053. Plans and motorcycles.** Then "The rental starts tomorrow, 11 June 2030", the five plans with total, price a day, extra day and early return ("no penalty" when it is zero), 7 days chosen, the motorcycles with plate, model and year, each with "Choose", whose name for a screen reader has the model and the plate, and "Page 1 of 2, 6 motorcycles".
- **The day is of the business.** Given 21:30 of 24 December in Brasilia, when the plans are asked for, then they start on 25 December; with the zone of Tokyo, on 26.
- **The day of the page is the one of the API.** Given a browser in another time zone, then the same dates are shown.
- **The start shown is the one stored.** Given the dates of the plan of 7 days, when D1 rents at once, then the rental has those two dates.
- **UT-053, FT-051. Second page.** When "Next" is pressed, then its motorcycles, and the plan chosen stays.
- **A page that is gone.** Given page 2 with one motorcycle that someone rented, when it is read again, then the last page that exists is shown.
- **UT-054, FT-050. None free.** Then "No motorcycle is free now", "Look again" and the plans; "Look again" reads again and keeps the plan.
- **UT-057. The read fails** (either of the two). Then the sentence of the API, or "No answer arrived" in the form the lists use, with "Try again", which reads both.

### Confirm

- **UT-058.** When M1 is chosen with 7 days, then the motorcycle, "7 days", 11 June, 18 June, "R$ 30.00", "R$ 210.00", "Confirm the rental" and "Change plan or motorcycle". The latter goes back with the same plan chosen. No request leaves before the confirmation.
- **Opened with nothing chosen** (a reload, an address typed). Then `/rent`, and Back does not return to an empty confirmation.
- **UT-059.** When it is pressed, then "Renting" and the button closed; a second press sends nothing.
- **UT-060, FT-054. Rented.** Then "Rented. It starts tomorrow, 11 June 2030", the rental with model and plate, and "See my rentals". D1 has one active rental. M1 is no longer in `/rent` (criterion 1). Back does not show the confirmation again.
- **Midnight passed between the list and the confirmation.** Then the dates of the answer are shown, 12 and 19 June, and not the ones shown before. What is shown is what is stored.

### Refusals

Each shows the sentence of the API and the way out. **Nothing is stored**, and the next press has a new key.

| Case | When | The way out |
|---|---|---|
| UT-061, FT-030, FT-062 | D2 confirms | "Your licence is of category B.", "See my registration" |
| UT-062, FT-063 | There is an active rental | "Return that motorcycle before renting another.", "See my rentals" |
| UT-063, FT-064 | 404, the motorcycle was removed | "Choose another motorcycle", which reads the list again |
| UT-064, FT-065 | The motorcycle was rented by another | "Someone rented it first. Nothing was charged.", "Choose another motorcycle". The first sentence is left out while D291 applies: the "someone" may be the person |
| UT-065, FT-066 | Another request holds the motorcycle for more than 3 seconds | "Try again", with a new key, and "Choose another motorcycle" |
| UT-066, FT-067 | No photo | "Send the photo". After sending it, the same choice is accepted, because the key is new |
| UT-067, FT-071 | Not registered | "Sign up" |
| FT-060, 422, or a 409 nobody foresaw | The page cannot cause them | Its sentence, and "Change plan or motorcycle" |
| The read of `/me` after the refusal fails | 429, 500, no answer | The sentence of the refusal stays, with "Change plan or motorcycle". The failure of the read is not shown |

### My rentals and one rental

- **UT-070, UT-071, FT-072.** "Loading your rentals"; then a card for each, newest first: plate and model, "Active" or "Completed", plan, start and expected end; in the completed one, the day of the return and "Charged". Pages as in the other lists.
- **UT-072.** With none, "You have no rental yet" and "Choose a motorcycle".
- **Not registered.** "You are not registered as a driver yet" and "Sign up".
- **UT-073, UT-078.** A failure of any read, `/me` included: its sentence and "Try again".
- **UT-074, UT-075, FT-073.** "Loading the rental"; then plate and model, "Active", plan, dates, "R$ 30.00" a day, "R$ 210.00" and "Return this motorcycle", which opens the address of #37.
- **A returned one**, by its address: D296.
- **UT-077.** An unknown id, the one of another driver, or a text that is not an id (404, 404 and 400): "Rental not found" and "See my rentals".
- No identifier is shown in any of these screens.

### What happens in each failure

"The state of no answer" is UT-068: "No answer arrived. Try again: you will not rent twice" and "Try again". While it lasts the choice stays in the screen, also on a 500.

| Failure | What the person is told | What is stored |
|---|---|---|
| **No answer** in 30 seconds, and the request never arrived | The state of no answer. "Try again" sends the same key and is the first request for the API: rented | One rental |
| **The answer is lost after the rental was stored** (FT-055), then "Try again" | The same key, the first answer again: "Rented. It starts on 11 June 2030" | One rental |
| Lost after it was stored, then **another motorcycle or plan** is chosen | D291 in both screens; the confirmation uses another key, and the answer is "Driver already has an active rental", "See my rentals" | The first rental |
| Lost and **never stored**, then another choice | D291, then rented. The other key is forgotten | The second choice only |
| Two different requests of the same person arrive together for the **same motorcycle** (the first choice still runs, the second has another plan) | The second gets "Driver already has an active rental" or "Motorcycle is not available"; in the second case, with D291 and without "Someone rented it first" | One rental |
| Lost, and back to the **same choice** by the list | The same key as before: as "Try again" | One rental |
| **They leave while it runs**, then return | The page cancels; the API ends its work and keeps its answer. `/rent` shows D291; My rentals tells | Zero or one |
| **500**, nothing stored (UT-068, FT-057, PA-102) | The sentence of the API, the choice, "Try again", with the same key: rented | One rental, after the repeat |
| **500 after the rental was stored** | The same. The key was freed, so the repeat runs: "Driver already has an active rental", "See my rentals" | One rental |
| **Still running** (UT-069, FT-068) | "Your first request is still being processed. Trying again in a moment", button closed, a repeat each 3 seconds; then "Rented. It starts on ..." | One rental |
| The process died between the rental and its answer (**FT-070**) | The same for up to 60 seconds; then the claim is free, the request runs, and "Driver already has an active rental" | One rental |
| Still running for more than 90 seconds | The state of no answer, same key | Zero or one |
| A repeat of "still running" gets no answer, a 500 or a 429 | That failure, as in its own row, and no other repeat by itself | Zero or one |
| They leave during the repeats | No other repeat leaves | Zero or one |
| **429** (the API ran nothing) | Its sentence, the choice, "Try again" with the same key. D291 applies only when an earlier send has no known end; a 429 to the first send leaves no doubt | What it was before |
| The first request was **refused** and its answer lost | The same key gives the same refusal, as in its row of "Refusals"; the next press has a new key | Nothing |
| **The token ended before the confirmation** | The interceptor renews once and repeats with the same key: rented at the first press | One rental: a 401 stored nothing |
| The renewal is refused or not answered | The sign-in, with its sentence (PA-119). The choice is lost (D290) | What it was before. If a request had stored a rental, My rentals has it, and a new one is refused |
| The role was taken away (403) | "Your account may not open this page" | Nothing |
| **Two tabs**, two motorcycles, same moment | One is rented; the other gets "Driver already has an active rental" | One rental |
| Two tabs, the **same motorcycle**, same moment | One is rented; the other gets "Driver already has an active rental" or "Motorcycle is not available" with "Someone rented it first": the other tab has its own memory and does not know. Known limit; what is stored is right | One rental |
| The same key repeated **after 24 hours** in a page left open | It runs again: "Driver already has an active rental", or rented if nothing was stored | One rental |
| The motorcycle is rented **between the list and the confirmation** | UT-064 | The rental of the other |
| The plate is corrected between the two | Rented; the answer shows the new plate | One rental |
| The read of the rentals fails right after the rental | UT-073; the rental is not put in doubt | One rental |

## Test plan (TDD)

One test at a time: red, green, refactor; a commit for each cycle or small group of them, with the build always green, and a message that starts with a word. After each test that starts green, break the rule on purpose once, see it red, and list it in `result.md`.

Names of the cases are written `it('UT-0xx ...')`, single quotes, not in `it.each`: `check-ui-cases.mjs` looks for that. Fixtures are real answers of the API, envelope included, copied from the running API after slice 1. Screens are opened by their real routes (`openedAt`, `openedAsDriver`) with `HttpTestingController`; waits use fake timers.

**The issue is of label L: give the slices one at a time, in this order.**

### Slice 1: the API says the dates, the model and the plate

Commits:

1. `RentalPeriod.Of` (unit, a new `Domain/RentalPeriodTests.cs`): each plan; the time of day does not count; the change of month, of year and 29 February. Then `Rental` uses it; the tests of today stay green. Files: `RentalPeriod.cs`, `Rental.cs`.
2. The dates of the plans. Unit, `Application/BusinessDayTests.cs`: 21:30 in Brasilia and the zone of Tokyo. Integration, `BusinessDayTests.cs`: the same through the API, with two zones; `AvailableAndPlansTests.cs`: the five plans have both dates, and a rental made at once has the dates of its plan; `ApiDocumentTests.cs`: the shape of a plan. Files: `RentalPlanResponse.cs`, `RentalService.cs`, `RentalsController.cs` (text).
3. The model and the plate. Unit, `Domain/RentalCreationTests.cs`: a rental made has its motorcycle. Integration, `RentalFlowTests.cs`: in the answer of the creation, of the reading by id and of the return; after the return and a correction of the plate, the new one. `ListPagesTests.cs`: each rental of the list has its own motorcycle, and **the trips stay three**. `RentalCreationTripsTests.cs` is not changed and stays green. `ApiDocumentTests.cs`: the shape of a rental. Files: `Rental.cs`, `RentalResponse.cs`, `RentalMappingExtensions.cs`, `RentalRepository.cs`.
4. `MotorcycleRental/docs/Guia_API.md` and the README (the line of the endpoints), with `bash docs/milestone-1/281-pages-match-code/run-guide.sh`; how its comparison treats the new dates is read there first. The characterization of #4 is not run in this issue.

An answer kept under a key before the update has no model or plate for up to 24 hours; only a local database can have one.

### Slice 2: the list and the choice

1. Refactor first, tests green before and after: the failed read and "not registered" become components in `web/src/app/tell/` (`failed-read.ts`, `not-registered.ts`) and the focus a function there (`focus.ts`), used by the screens that have them now.
2. `api/api-client.spec.ts`: `plans()`, `availableMotorcycles(page)` give what is in the envelope.
3. `rental/available.spec.ts`: UT-051 to UT-054, UT-057 (each of the two reads), "no penalty", the browser in another time zone, the plan kept by paging and by "Look again", the page that is gone, leaving while it reads.
4. Styles that these screens use, from `docs/prototype/style.css` to `web/src/styles.css`, with no `style` attribute. A plan is an `<input type="radio">` in a `<fieldset>` with its `<legend>`.

Files: `rental/available.ts`, `rental/renting.ts` (only the choice), `rental/testing.ts`, their specs, `api/api-client.ts`, `app.routes.ts`, `app.spec.ts`, `area/areas.ts`, `auth/guards.spec.ts`, `styles.css`, `tell/*`, `list/*`, `motorcycles/*`, `notifications/*`, `registration/*` (only for the refactor).

### Slice 3: the confirmation

1. `rental/renting.spec.ts`, with no screen: the same choice with an unknown end gives the same key; another choice, another key; each answer of D289 ends or keeps it (a table: 201, 400, 404, 409, "still running", 422, 429, 500, status 0, time over); "already has a rental" and 201 forget all; an unsubscription keeps it; the choice is gone after 201.
2. `api/api-client.spec.ts`: `rent(choice, key)` posts the id of the motorcycle and the plan, with the header and no date. With the interceptor: 401, one renewal, the repeat has **the same** key.
3. `rental/confirm.spec.ts`, main path: UT-058, UT-059 with the second press, UT-060, nothing chosen, "Change plan or motorcycle", midnight.
4. The same file, refusals: UT-061 to UT-067, a 409 nobody foresaw, the failed read of `/me`, a new key after each of busy and no photo.
5. The same file, unknown ends: UT-068 with no answer and then the answer; UT-068 with 500 (PA-102: the error, the choice, no "nothing was stored"); 500 and then "already has a rental"; 429; UT-069 ending in E10 and in E12; the time between repeats; the end after 90 seconds; leaving in the middle of the request and of the repeats; another choice with D291; the same choice again; "taken" with and without D291.

Files: `rental/confirm.ts`, `rental/renting.ts`, `rental/rental-refusals.ts` (the four sentences of D293), their specs, `api/api-client.ts`, `app.routes.ts`, `app.spec.ts`, `auth/guards.spec.ts`, `styles.css`.

The screen has one signal for its state, a union (`form`, `sending`, `running`, `done`, `refused`, `unknown`), and not several booleans. `crypto.randomUUID()` makes the key.

### Slice 4: My rentals and one rental

1. `api/api-client.spec.ts`: `rentalsOf(driver, page)`, `rental(id)`.
2. `rental/rentals.spec.ts`: UT-070 to UT-073, not registered, pages, the failure of each of the two reads, "Open this rental" on the active card only.
3. `rental/rental.spec.ts`: UT-074, UT-075, UT-077 for 404 and for 400, UT-078, a returned one (D296), no identifier in the page, dates in another time zone.
4. `area/area.ts` loses `reads` and its request, `ApiClient.statusOf` goes, and `area.spec.ts` is written again: at `/rentals/:id/return`, "This screen is not built yet", and no request leaves. `shell.spec.ts`: UT-106 stays, with the answers of the new screens; the menu stays marked at `/rent/confirm` and `/rentals/:id`.

Files: `rental/rentals.ts`, `rental/rental.ts`, their specs, `api/*`, `app.routes.ts`, `app.spec.ts`, `area/*`, `auth/guards.spec.ts`, `shell/shell.spec.ts`, `styles.css`.

**Estimate:** about 70 new tests in `web/` (304 now), about 15 new cases in C# (889 and 897 now) and about 6 existing ones extended.

### Slice 5: look, browser and records

`impeccable` may be used by the coder on these screens; the sentences, their order and what is shown do not change with it, nor does the width (D298). Then the check below, the pages of record and the checkers.

### In a real browser, on a disposable copy of the stack

`evidence/browser.mjs`, on `docs/tools/local-browser.mjs`, from the one of #35 (`hold`, `cut`, pictures, keyboard); output in `evidence/browser.txt`, with no password, token or path of the machine. Commit first: the copy is made from git. Raise `RateLimit__PermitsPerMinute` in the copy, and only there.

```
folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
node docs/milestone-2/036-driver-rental/evidence/browser.mjs "$(cygpath -m "$folder")" docs/milestone-2/036-driver-rental/evidence
bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
```

| # | Check | Expected |
|---|---|---|
| B1 | The driver rents by the screens | "Rented"; one active row in `Rentals`; its dates and total are the ones shown before; the motorcycle is not in `/rent` (criterion 1) |
| B2 | Seven motorcycles or more than one page, "Next", a choice of page 2 | The plan stays; the right motorcycle in the confirmation |
| B3 | Each refusal, caused for real: category B, active rental, motorcycle removed, rented by another driver, held by a transaction open in the database, no photo, not registered | The sentence in the screen is the one the API gives to the script for the same case; the way out works; no new row (criterion 2, RK-72) |
| B4 | No photo: "Send the photo", send it, choose the same again | Rented: the refusal was not repeated |
| B5 | Busy, the transaction ended, "Try again" | Rented, with another key |
| B6 | The answer is cut after the API did the work, then "Try again" | UT-068, then "Rented. It starts on ..."; one row; both requests with the same key |
| B7 | The same, then another motorcycle | D291, then "Driver already has an active rental"; one row |
| B8 | Leave while the request is held, then return | D291; My rentals has the rental |
| B9 | The first request held in the database and its answer cut, "Try again" | UT-069, repeats with 3 seconds between them, then rented when it is let go; one row |
| B10 | A claim left in the table of the keys with no answer, as a process that died leaves it, and the rental stored | UT-069 for the 60 seconds, then "Driver already has an active rental" (FT-070) |
| B11 | The database stopped, then the confirmation; started again, "Try again" | The 500 with its sentence and the choice; then one row (PA-102) |
| B12 | A token that has ended, then the confirmation | 401, one renewal, 201; one row |
| B13 | My rentals, one rental, a returned one, an unknown id, the id of another driver, a text that is not an id | As in the scenarios; model and plate in each |
| B14 | "Return this motorcycle" | The screen that is not built, and no request |
| B15 | The whole path with the keyboard only | It is completed; the arrows change the plan; the focus is visible and goes to the title or the message of each state |
| B16 | Contrast of the texts and borders of the new styles, calculated from the computed colours | 4.5 for text, 3 for the borders of controls and the focus |
| B17 | Each screen at 1100, 550, 390 and 320 pixels, pictures at 1100 and 390 beside the prototype | No horizontal scroll; what is pressed has 44 pixels |
| B18 | The console of every tab | No refusal of the policy, no error but the statuses caused on purpose |

Run again the scripts of #32 and #35: they pass by the menu and by "Rent". If a step compares a text of the screen not built, it takes the new text. Look at the pictures: a check of the width does not see a broken screen.

### Quality gate

| Command | Expected |
|---|---|
| In `web/`: `npm run lint`, `npm test`, `npm run build` | Exit 0; the initial files under the warning of 500 kB |
| `dotnet build MotorcycleRental/MotorcycleRental.sln --no-incremental -warnaserror` and `dotnet format MotorcycleRental/MotorcycleRental.sln --verify-no-changes` | Exit 0 |
| `dotnet test MotorcycleRental/MotorcycleRental.sln` | All green, the trips of the creation unchanged |
| `bash docs/milestone-1/281-pages-match-code/run-guide.sh` | No difference |
| The checkers named in the [pages guide](../../guide/pages.md), into `evidence/checkers.txt` | 0 problems |
| The seven checks of the pull request | Green |

### Criterion and proof

| Criterion | Proof |
|---|---|
| A rental is started and the motorcycle leaves the list | UT-060, B1 |
| Each rejection has a clear message | UT-061 to UT-067, B3 |
| On the local stack | B1 to B18 |
| The functional cases | FT-030, FT-062: UT-061, B3. FT-049 to FT-051: slice 1 and UT-052 to UT-054, B2. FT-052: the next reading, B1; changing by itself is #69 and #70. FT-053: slice 1, UT-058, B1. FT-054: B1. FT-055: UT-068, B6. FT-056: the new key after a refusal, B4; the 24 hours, by the tests of the API. FT-057: B11. FT-058: the page always sends a key, so by the tests of the API. FT-060: by the tests of the API, the page cannot send it. FT-063 to FT-067: B3. FT-068: B9. FT-070: B10. FT-071: B3. FT-072, FT-073: slices 1 and 4, B13 |
| The UI cases | The tests with their names |
| PA-102 | The second half of UT-068, B11 |
| PA-99, model and plate | Slice 1, B13 |

### Files the coder may touch

The ones of each slice, `docs/milestone-2/036-driver-rental/**`, the two scripts `docs/milestone-2/032-angular-login/evidence/browser.mjs` and `docs/milestone-2/035-driver-sign-up/evidence/browser.mjs` if a step of them goes out of date, and the pages below.

**Not touched:** `.github/**`, `infra/**`, `.claude/**`, migrations, `web/package.json` and its lock, `web/angular.json`, `web/nginx.conf.template`, `docs/threat-model.md` (nobody gains or loses access). `docs/process.md` changes only in the line numbers it cites. **Out of this issue:** the return (#37), the end to end tests (#38), the list that changes by itself and the payment (#69, #70), the cache (#39), and the observation of #33 about the sentence of `motorcycle-form.ts`, which stays in the register.

### Pages of record

Adding lines to C# files moves the references to them: run `check-references.mjs` and read its lines.

| Page | What goes stale |
|---|---|
| `CLAUDE.md` | The state (the screens of the rental exist; #37 remains), the counts of tests, and two patterns: the key of a screen (D289, D291) and the dates of the plans (D287) |
| `README.md` | Line 13 and the line of the endpoints |
| `docs/guide/testing.md` | Counts; a row for the browser check; any hurdle |
| `docs/architecture.md` | The front end, the answers of the plans and of a rental, version |
| `docs/system-use-cases.md` | SUC-11 to SUC-13: what is planned or decided in #36, A4 of SUC-11, the screens in the form the built ones use, keeping the word "planned" that `check-prototype.mjs` looks for; the row of section 9 |
| `docs/collaborations.md` | Section 5, what the front end does with each error of a rental; version |
| `docs/requirements-specification.md` | FR-15, FR-16, and FR-33, which stays Partial (#37); version |
| `docs/business-use-cases.md` | UC-08 and UC-09, the screen |
| `docs/functional-test-cases.md` | FT-053 and FT-072 automated, their rows in section 8, counts, version. PA-140 gives FT-030 to the row of #36 in section 9; as the same pull request closes #36, that row leaves the section, as the ones of #33 to #35 did, and FT-030 goes with the cases of #36 |
| `docs/ui-test-cases.md` | The file of each case of #36, UT-052 and its "not decided", UT-106, PA-102 done for `confirm`, version |
| `docs/test-plan.md` | Line 31 |
| `docs/prototype/README.md` and `states.js` | Only the notes "not decided" and "planned" of #36, which become "decided", the same in both files. The drawing does not change |
| `docs/risk-analysis.md` | RK-72 covers the sentences of a rental; the new RK-83, "a screen says something false about what was stored after a request with no answer", takes the occurrences of #33 and #35 that were noted under another risk; 52 risks; history |
| `docs/milestones.md` | D287 to D298 |
| `docs/roadmap.html`, `docs/roadmap.md` | 36 in `SNAPSHOT.closed` and the date; the history |
| `docs/milestone-2/roadmap-andamento.md` | T88; PA-139 and PA-140 decided; the observations that D297 answers |
| `MotorcycleRental/docs/Guia_API.md` | The plans and every answer with a rental |

`docs/milestone-2/087-screen-prototype/evidence/deliberate-breaks.mjs` uses the open point of #36 as an example and goes out of date. It is evidence and is not corrected.

Free numbers after this plan: D299, PA-149, RK-84, T89.

## Not confirmed

1. Which of the two unique indexes PostgreSQL checks first when both are broken. The design does not depend on it: both answers are in the table.
2. That EF Core keeps the page and the included motorcycle in one statement. The exact count of trips in `ListPagesTests` proves it.
3. How the router of Angular treats Back after a move that replaces the entry of the history, when the choice is only in memory. Tests of slice 3 and B1 prove it.
4. How jsdom treats the arrows in a group of radio buttons. The tests click; B15 proves the keyboard.
5. `crypto.randomUUID()` exists only in a secure context: `localhost` is one, a public address in plain HTTP is not. To look at in the migration to the cloud (Milestone 5).
6. Firefox and Safari: the check runs in Edge.
