# Plan of #35: Driver screen: sign-up with CNH upload

Approach: bdd+tdd

Issue: [#35](https://github.com/Algorithimo/moto-rental-platform/issues/35). Written on 2027-01-01 against `main` at `580d103`.

## Practice

Specification by example, as the issue names it: the scenarios come from the approved cases (UT-029 to UT-033, UT-035 to UT-050, and the FT the issue lists) plus the failures of the two calls. Each becomes a component test named after it, one at a time, red, green, refactor. It is the practice of #33 and #34, so it is not a first use. Component tests agree with a wrong type (RK-72), so the browser check against the running API is part of the plan and not an extra.

**No C# changes.** The API has everything the screens need. If the coder finds otherwise, that is a stop: tell the caller before changing the API.

### How it is today

Paths of the API are under `MotorcycleRental/src/`.

| What the screen needs | What the API does | Where |
|---|---|---|
| "Am I registered?" | `GET /api/drivers/me`: 200 with the driver, or 404 "Driver not found" | `MotorcycleRental.Api/Controllers/Driver/DriversController.cs:30` |
| Sign up | `POST /api/drivers`: 201, 400 with `errors` by field, 409 with `detail`. Body: `name`, `cnpj`, `birthDate` (`yyyy-MM-dd`), `cnhNumber`, `cnhType` (`A`, `B`, `AB`); the same names come back in `errors` | `DriversController.cs:85` |
| Repeat a sign-up | The action has no `[Idempotent]`, so an `Idempotency-Key` would be ignored. The person is looked for first: a repeat answers 409 "You are already registered as a driver" and one driver is stored | `MotorcycleRental.Application/Services/DriverService.cs:58` |
| Other refusals of the sign-up | 409 "CNPJ already exists", "CNH already exists" | `DriverService.cs:66`, `DriverService.cs:72` |
| Send the photo | `POST /api/drivers/{id}/cnh-image`, a form with the field `file`; 200 with the driver | `DriversController.cs:109` |
| Refusals of the photo | 400 in `file`: "File is required", "Invalid image format. Only PNG, BMP and JPEG are allowed" (name and first bytes); 413 "The photo is larger than 5 MB", and "The request body is too large" before the body is read; 404 "Driver not found"; 409 "The driver was changed or deleted by another request. Read it again and repeat the operation" | `DriversController.cs:121`, `MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs:27`, `MotorcycleRental.Api/Limits/RequestSizeMiddleware.cs:36`, `DriverService.cs:151` |
| Repeat a photo | Each one takes the place of the one before, which is removed after the save. Repeating is safe | `DriverService.cs:142` |
| Limits | JSON 64 KB; photo 5 MB (5 x 1024 x 1024 bytes) plus 16 KB of envelope; 100 requests a minute for each address, then 429 | `MotorcycleRental.Api/Limits/LimitSettings.cs:25` |
| Was the photo received? | `cnhImageReceived` in the driver. `birthDate` comes as `1990-05-15T00:00:00`, with no zone; `cnpj` as 14 digits | `MotorcycleRental.Application/DTOs/Driver/DriverResponse.cs` |

The rules of each field, in the order the API asks them (only the first mistake of a field is told; `MotorcycleRental.Application/Validators/CreateDriverRequestValidator.cs:19`):

| Field | Sentences |
|---|---|
| `name` | "Name is required" (empty or blank), "Name must have at least 3 characters", "Name must not exceed 200 characters" |
| `cnpj` | "CNPJ is required", "CNPJ must have 14 digits", "CNPJ is not valid". Only 14 equal digits are "not valid": the check digits are not verified |
| `birthDate` | "Birth date is required", "Driver must be at least 18 years old", "Birth date cannot be more than 100 years ago" |
| `cnhNumber` | "CNH number is required", "CNH must have 11 digits" |
| `cnhType` | "CNH type is required: A, B or AB" |

Digits are what is left after removing everything that is not `0` to `9` (`MotorcycleRental.Domain/ValueObjects/DocumentDigits.cs:9`).

What `web/src/app` has and this issue reuses:

| Reuse | For |
|---|---|
| `api/api-client.ts:41` `LIMIT`, `:44` `Success<T>`, `:84` `registerMotorcycle` | The three new operations |
| `api/refusal.ts:22` `refusalOf`, `:32` `sentenceOf` | Every error; "answered" or not |
| `motorcycles/motorcycle-form.ts:43` and `:99` | The form: label, hint, error, `aria-*`, the guard of the second press, the focus after a refusal |
| `motorcycles/motorcycle-rules.ts:13` `check(typed, today)` | The shape of the rules |
| `motorcycles/motorcycle-list.ts:108` `registeredBy(currentNavigation())` | Something said once by the navigation, ignored on Back |
| `notifications/notification-list.ts` | Loading, error and "Try again" |
| `motorcycles/testing.ts`, `auth/testing.ts` (`DRIVER`, `FakeProvider`) | The tests |
| `auth/auth.interceptor.ts` | 401 and 403: the screens do not treat them |

`/registration` today is the area that asks `GET /api/drivers/me` and says "This screen is not built yet" (`web/src/app/area/areas.ts:17`). `area/` stays for `/rent` and `/rentals` (#36), and so does `statusOf`.

### How it will be

Three routes inside the shell, role `driver`, folder `web/src/app/registration/`:

| Address | Screen of the prototype | File |
|---|---|---|
| `/registration` | `registration` | `registration.ts` |
| `/registration/sign-up` | `signup` | `sign-up-form.ts`, with `driver-rules.ts` |
| `/registration/photo` | `photo` | `licence-photo.ts` |

1. Each of the three reads `GET /api/drivers/me` when it opens; none keeps the driver for the others.
2. After the sign-in a new driver lands on the form, and after the sign-up on the photo.
3. The photo is checked by name and size when it is chosen. "Send" reads `/me` again, which renews a token that ended (D273), and then sends the photo with its progress.
4. The menu "My registration" stays marked on the three (`web/src/app/shell/shell.ts:19` matches the beginning of the address).

### Decisions taken in this plan

The coder adds them to `docs/milestones.md`.

| # | Decision | Reason, and what was not chosen |
|---|---|---|
| D266 | `signin/callback.ts` navigates with the state `{ signedIn: true }`. `/registration` that reads 404 in that navigation goes to the form with `replaceUrl`; opened any other way it says "You are not registered as a driver yet". The state is read in the constructor from `currentNavigation() ?? lastSuccessfulNavigation()`, and ignored when the trigger is `popstate` | The callback is outside the shell, so the screen is created after that navigation ended and `currentNavigation()` is null by then. The order matters: with the shell already there, `lastSuccessfulNavigation()` is the navigation before, and `currentNavigation()` is not null. UT-002 and UT-029 ask for the form after the sign-in, UT-049 for the other state from the menu. `firstScreen()` and its tests do not change. Not chosen: the form as first screen, which would greet every registered driver with "You are already registered"; a mark in the address |
| D267 | The time limit of the upload is 30 seconds **with no progress**, not for the whole upload | 5 MB on a slow connection takes longer than 30 seconds while it works. Not chosen: `LIMIT` for the whole; no limit, which waits as long as the browser does |
| D268 | The name (ending in `.png`, `.bmp`, `.jpg` or `.jpeg`, any case) and the size (over 5 x 1024 x 1024 bytes) are refused when the file is chosen, with the sentences of the API. The first bytes are left to the API, whose refusal is shown in the same place | The criterion asks for the type before the upload. `accept` only helps: a person can pick "all files". Not chosen: reading the first bytes in the page, a second copy of a rule |
| D269 | 400 and 413 of the photo are of the file: the screen offers "Choose another". Anything else (no answer, 404, 409, 429, 500) keeps the file and offers "Send again" | PA-102, and repeating the same refused file cannot help. "File is required" (UT-042) is drawn with the box to choose; here it has the same layout as the other refusals |
| D270 | The screen knows "already registered" by comparing the 409 with that one sentence, which it also writes itself when `/me` answers 200 | One constant. If the API changes it, the person still reads the sentence of the API over the form, and check B3 fails. Not chosen: one more read after each 409, with failures of its own |
| D271 | A driver of category B is not told "You can rent now" and is not offered "Choose a motorcycle"; they read "Only A or AB can rent" | The prototype draws category A only. To tell B that they can rent is false (FR-17) |
| D272 | No preview of the photo | The policy of the page is `img-src 'self'`, and the prototype draws none |
| D273 | `sendLicencePhoto(file)` reads `/me` first and sends the photo to the id it answers; "Send again" does both again | A 401 to a large body may reach the browser as a broken connection: Kestrel answers, drains the body for 5 seconds at most and closes. The interceptor renews only on a 401 it sees (`web/src/app/auth/auth.interceptor.ts:34`), so with an ended token "Send again" would fail for ever. The read has no body, so its 401 arrives and the token is renewed. It costs one small request, and the screen passes no id. Not chosen: renewing before every upload, or reading the end of the token in the page, which need a new way into `Session`; treating "no answer" as 401 in the interceptor, which would renew on every fall of the network |

## Alternatives considered

| Alternative | Why not |
|---|---|
| `tdd` or `verification` | A person perceives the behaviour, with many cases |
| End-to-end tests in the pipeline | They are #38. The browser check here is run by hand, as in #33 and #34 |
| `@angular/forms` | Not installed; the native form of #33 does the same |
| `Idempotency-Key` on the sign-up | The API would have to change; the 409 already keeps one driver |
| One screen with steps in place of three addresses | The photo is also reached from My registration (UT-041), and a reload in the middle would lose the step |
| A shared service with the driver read once | One more state to keep right after each write, to save a small read |
| `fetch` with a stream for the upload | Needs HTTP/2 and has no progress of what was sent; `HttpClient` has it |
| Drag and drop | Nobody asked; the button works with the keyboard |

## Behaviour (BDD)

D1 is the driver of the functional cases. "Stored" is what the API keeps. Unless it says otherwise, a sentence between quotes is of the API or of the prototype.

### Land on the right screen

- **UT-029, UT-002. A new driver signs in.** Given a driver who is not registered, when the sign-in ends, then the sign-up form is shown with its five fields, "Only A or AB can rent" and no identifier, and Back does not return to an empty registration.
- **A registered driver signs in.** Given D1, when the sign-in ends, then My registration is shown.
- **UT-049. Not registered, by the menu.** When the driver presses "My registration", then "You are not registered as a driver yet" and "Sign up", and no move by itself.
- **Another role.** Given an administrator, when they open any of the three addresses, then "Your account may not open this page".

### Sign up

- **UT-030. Slow.** When D1 sends the form, then "Signing you up", fields and button closed.
- **The right data.** When the API answers 201, then the photo screen opens, and Back does not show the form again. D1 is stored.
- **FT-031. Punctuation.** When the numbers are typed as `12.345.678/0001-95` and `123.456.789-01`, then the screen accepts them and sends them as typed.
- **UT-031. Five mistakes.** When the name and the category are empty, the company number is `11.111.111/1111-11`, the age is under 18 and the licence has 6 digits, then the five sentences are under their fields, "Correct the 5 fields below. Nothing was stored" is on top, the focus is on the first wrong field, and no request leaves.
- **Boundaries of the age.** Born on the day they complete 18: accepted. The day after: refused. Exactly 100 years: accepted. One day more: "Birth date cannot be more than 100 years ago".
- **The API disagrees.** Given data that the screen accepts, when the API answers 400, then its sentences are under its fields. Nothing is stored.
- **UT-032, UT-033. Number of another driver.** When the API answers 409, then its sentence, and the form as typed. Nothing is stored.
- **UT-035. Already registered, on opening.** Then "You are already registered as a driver" and "Open my registration", with no form.
- **UT-035. Already registered, on sending** (another tab, or an answer that was lost). The same as above. One driver is stored.
- **PA-102. Error 500.** Then the sentence of the API, everything typed stays, and "Nothing was stored" is not said.

### Send the photo

- **UT-037. After the sign-up.** Then "You are registered. Send the photo of your licence: without it you cannot rent", "Choose the photo" and "PNG, BMP or JPEG, up to 5 MB".
- **UT-041. There is a photo.** Then "We have a photo. A new one takes its place", and no photo shown.
- **Not registered.** When `/registration/photo` is opened by who is not registered, then "You are not registered as a driver yet" and "Sign up".
- **UT-038. Chosen.** Then name, size ("1.2 MB"), "Send" and "Choose another". Nothing is sent yet.
- **UT-043. Another type.** When `cnh.gif`, or a file with no extension, is chosen, then "Invalid image format. Only PNG, BMP and JPEG are allowed" and "Choose another", and no request leaves. `CNH.JPEG` is accepted.
- **UT-044. Too large.** When the file has one byte over 5 MB, then "The photo is larger than 5 MB" and "Choose another", and no request leaves. Exactly 5 MB is accepted. If the API answers 413, its sentence is shown in the same place.
- **The content is not of the name.** When a text named `cnh.png` is sent, then the 400 of the API is shown as in UT-043. Nothing is stored and the photo of before stays.
- **UT-042. "File is required"** from the API is shown, with "Choose another".
- **UT-039. Slow.** Then "Sending the photo" with the part already sent, the file, and the button closed.
- **UT-040. Received.** Then "Photo received", "You can rent now.", "Choose a motorcycle", "See my registration". With category B, as in D271.

### See my registration

- **UT-046, UT-047.** "Loading your registration"; then name, `12.345.678/0001-95`, "15 May 1990" in any time zone of the browser, licence number and category, "Licence photo: received", "Choose a motorcycle", "Send another photo", and no identifier.
- **UT-048.** With no photo: "Licence photo: not sent" and "Send the photo".
- **UT-050.** On a 500: its sentence and "Try again", which reads again. The same on the two other screens when their read fails: with no answer about who is registered, neither the form nor the box of the photo is shown.

### What happens in each failure

| Failure | What the person sees | What is stored |
|---|---|---|
| **Sign-up**, the answer never comes | After 30 seconds: "No answer arrived. You may be registered already: open My registration before sending again." with the link (UT-036); the form as typed | Zero or one driver |
| The answer is lost after the save, and they send again | 409, and the state of UT-035 | One driver |
| The database is out | 500: its sentence, the form as typed | Nothing |
| Pressed twice | One request | One driver |
| Two tabs at the same moment | One goes on to the photo; the other, UT-035 | One driver |
| They leave while it is sent | The request is cancelled and the next screen is not disturbed; My registration says what happened | Zero or one driver |
| 429 | Its sentence, the form as typed | Nothing |
| 413 (a name of more than 64 KB cannot pass the screen) | Its sentence | Nothing |
| **Photo**, no progress for 30 seconds | "No answer arrived. Send the photo again: it takes the place of the one before", the file and "Send again" (UT-045) | The photo of before or the new one, never two |
| The upload moves slowly for more than 30 seconds | It goes on, with its progress | The new one at the end |
| All was sent and the API takes more than 30 seconds (each step of the storage may take about 11) | As with no answer. The API may still finish | As above |
| The answer is lost after the save, and they send again | "Photo received" | The last one only |
| The connection falls in the middle | As with no answer | The photo of before |
| The storage is out | 500: its sentence, the file and "Send again" (PA-102) | The photo of before. If the failure came after the save, the new one; the next photo cleans what is left |
| 409, the driver was changed by another request | Its sentence, the file and "Send again" | What the other request left |
| 413 whose answer arrives as a broken connection | As with no answer. Only for a file that the screen let pass | The photo of before |
| Pressed twice | One request | One photo |
| They leave while it is sent | The request is cancelled. If all had arrived, it may be stored; the screen, opened again, says what there is | The photo of before or the new one |
| The read before the photo gets no answer in 30 seconds, or a 429 or 500 | As the same failure of the photo: no answer or its sentence, the file and "Send again". The photo does not leave | The photo of before |
| The read before the photo answers 404 | "Driver not found", the file and "Send again" | Nothing |
| **Token** ended before the sign-up | The interceptor renews once and repeats the request | One driver: a request refused with 401 stored nothing |
| Token ended before "Send" | The read gets the 401, the interceptor renews once, and the photo leaves once with the new token. "Sending the photo" is shown from the press | One photo |
| Token ends between the read and the photo | If the 401 arrives: renewal, and the whole photo again, the progress from the start. If it arrives as a broken connection: as with no answer, and "Send again" works, because its read renews | The photo of before, and then the new one |
| Token ends while the photo is being sent | Nothing changes: the API checks it when the request begins | The new one |
| The renewal is refused or not answered | The sign-in, with its sentence (PA-119). What was typed or chosen is lost, accepted in PA-126 | Nothing |
| The role was taken away (403) | "Your account may not open this page" | Nothing |

## Test plan (TDD)

Component tests with Vitest, in `web/`, through the real routes (`openedAt`) and `HttpTestingController`. Fixtures are real answers of the API with the envelope: copy them from the running API in slice 1, with the invented data of D1. Names of cases are written `it('UT-0xx ...')`, with single quotes and not in `it.each`, because `check-ui-cases.mjs` looks for that.

Each slice ends with `npm run lint`, `npm test` and `npm run build` green, and is one or more commits. **The issue is larger than one task of a coder (label L): give the four slices one at a time, in this order.**

### Slice 1: read, routes and My registration

1. `api/api-client.spec.ts`: `myRegistration()` asks `GET /api/drivers/me` and gives the driver out of the envelope.
2. `registration/registration.spec.ts`: UT-046, UT-047, UT-048, UT-050 with "Try again", UT-049.
3. The same file: the birth date is the same day with the browser in another time zone (`DatePipe` reads it as local, so the text is not cut); category B has no "Choose a motorcycle".
4. After the sign-in with 404: lands on `/registration/sign-up`, and the history has no `/registration`. The test goes through `/signin/callback` with the shell not there yet; one that starts inside the shell passes with the wrong code. A second test: after that landing, "My registration" in the menu says "You are not registered as a driver yet" and does not move. In this slice the address has a screen with its title only; no text about being built.
5. `auth/guards.spec.ts` (`OF_DRIVER`) and `app.spec.ts` (`INSIDE`) gain the routes of each slice. `signin/callback.spec.ts`: no change expected.
6. `shell.spec.ts` UT-106: stays green with no change; the harness has no answer for `/me`, which is the loading state.

### Slice 2: the sign-up

1. `registration/driver-rules.spec.ts`: each sentence of the table above, the order, the boundaries (2, 3, 200 and 201 characters; 13, 14 and 15 digits; 10, 11 and 12; 18 and 100 years by day), punctuation, digits of another script, 29 February. Compare the dates as `yyyy-MM-dd` text, with no library.
2. `registration/sign-up-form.spec.ts`: UT-029, UT-030, UT-031, 201 leads to the photo, category B is sent as chosen, 400 of the API, UT-032, UT-033, UT-035 twice, UT-036 with fake timers, PA-102, second press, leaving, failed read.

### Slice 3: the photo

1. `api/api-client.spec.ts`: `sendLicencePhoto(file)` reads `/me` and then posts to the id of the answer a `FormData` with `file`, with no `Content-Type` set; gives the percentage, also when the event has no `total`, and then the driver; fails after 30 seconds with no event; goes on past 30 seconds while events come; is cancelled by the unsubscription, during the read too. When the read fails, no photo leaves. With the interceptor: the read answers 401, one renewal, and one photo leaves, with the new token. The photo ends with status 0 and it is called again: it reads `/me` again.
2. `registration/licence-photo.spec.ts`: UT-037 to UT-045, sizes of exactly 5 MB and one byte more, extension in capitals, 413 and 400 of the API, PA-102 with the same file sent again, 409, second press, leaving, not registered, failed read, category B, a failed read before the photo (the file stays), the same file chosen twice in a row (the value of the input is emptied after each choice). jsdom has no `DataTransfer`: put the file with `Object.defineProperty(input, 'files', { value: [file], configurable: true })` and a `change` event. That property is not emptied by `value = ''`, so the test of the same file looks at the assignment of `value`, and B5 proves it in the browser.

Design that the tests ask for, and no more:

- `sendLicencePhoto` is an `Observable<number | Driver>`: `reportProgress: true, observe: 'events'`, `timeout(LIMIT)` **before** any filter of the events, so that each event starts the count again. The read is `myRegistration()` with its own limit, joined by `switchMap`; the limit of the upload is on the `post`, not on both.
- The percentage is `loaded` over `file.size`, 100 at most: `total` may be missing, and `loaded` counts the envelope too.
- The progress is the element `<progress>`, with a name for who does not see it. No `style` attribute: the policy refuses it.
- "Choose the photo" and "Choose another" are buttons that open a hidden `<input type="file" accept=".png,.bmp,.jpg,.jpeg">`.
- From `docs/prototype/style.css` to `web/src/styles.css`, only what is used: `.field select`, `dl` and `dd`, `.facts`, `.drop`, `.file`, and the progress.

After each new test that starts green, break the rule on purpose once and see it red; list these in `result.md`.

### Slice 4: browser, look and records

The `impeccable` skill may be used here by the coder on the three screens, its executable included; the sentences and the order of the prototype do not change with it. Then the check below, the pages of record and the checkers.

### In a real browser, on a disposable copy of the stack

`evidence/browser.mjs`, built on `docs/tools/local-browser.mjs` as the one of #34; its output goes to `evidence/browser.txt` with no password, token or path of the machine. Commit first, because the copy is made from git; the ports of the local stack must be free.

```
folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
node docs/milestone-2/035-driver-sign-up/evidence/browser.mjs "$(cygpath -m "$folder")" docs/milestone-2/035-driver-sign-up/evidence
bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
```

Files are chosen with `DOM.setFileInputFiles`; the photos are made by the script (a valid start of PNG and zeros to the size), none is committed. To be a new driver again, the script removes the rows of `Drivers` in the copy, or makes another person at the provider.

| # | Check | Expected |
|---|---|---|
| B1 | The driver signs in, never registered | The form, at `/registration/sign-up` |
| B2 | Sign-up with punctuation, then a PNG | 201, photo screen, "Photo received"; the row has 14 and 11 digits |
| B3 | Each mistake typed in the screen, and the same body sent to the API by the script | The sentences of both are equal, field by field; so are "You are already registered as a driver", the format and the size (RK-72) |
| B4 | **The blob.** List the container `licence-photos` of the emulator, as `docs/milestone-1/024-licence-photo-storage/evidence/storage-check.mjs` does | One blob `cnh/<driver id>/<name>.png`, the name in `"Drivers"."CNHImageUrl"`, with the bytes that were sent |
| B5 | "Send another photo", a JPEG; before "Send", "Choose another" and the same file again | The file is shown both times; one blob, the new one |
| B6 | `cnh.gif` and a file over 5 MB | The sentence, and no request to `cnh-image` |
| B7 | A text named `cnh.png` | The 400 of the API in the screen; the blob of before stays |
| B8 | Exactly 5 MB with the network slowed by the browser so that it takes more than 30 seconds | The progress grows and it ends in "Photo received" |
| B9 | A token that has ended (20 seconds of life and the wait, as the script of #32 does), then a photo close to 5 MB, twice: at full speed, and with the network slowed so that the upload takes more than 5 seconds (15 or so) | Both times: the read 401, one renewal, the read 200, one `cnh-image` 200; one blob. As a control, on the slow network the script sends the same photo from the page with no valid token and writes down what the browser receives, a 401 or a broken connection: it is a record and fails nothing |
| B10 | The database stopped, then the sign-up | 500 with its sentence; everything typed stays; started again, sending works |
| B11 | The storage stopped, then a photo | 500 with its sentence, the file stays; started again, "Send again" works |
| B12 | The answer of the sign-up, and then of a photo, is cut after the API did the work; sent again | UT-036 and then UT-035, one row; UT-045 and then "Photo received", one blob |
| B13 | Leave during the slow upload | The other screen is not disturbed; the photo of before, or the new one, and never two |
| B14 | The whole path with the keyboard only | It is completed; the focus is visible |
| B15 | Console of every tab | No refusal of the policy, no error but the statuses caused on purpose |
| B16 | Pictures at 1100 and 390 pixels, beside the prototype | No horizontal scroll at 390 |

**The script of #32 breaks with this issue** and is corrected in slice 4: `docs/milestone-2/032-angular-login/evidence/browser.mjs:25` waits for "The API answered" after the sign-in of the driver, and line 92 compares the text of the area. Both become the form of B1; check also the step at line 144. Run it whole again (about ten minutes).

### Quality gate

| Command | Expected |
|---|---|
| In `web/`: `npm run lint`, `npm test`, `npm run build` | Exit 0; 244 tests before this issue, more after; the initial files under the warning of 500 kB |
| `dotnet test MotorcycleRental/MotorcycleRental.sln` | 878 unit and 881 integration, as before |
| The checkers named in the [pages guide](../../guide/pages.md), into `evidence/checkers.txt` | 0 problems |
| `node docs/tools/check-plan.mjs docs/milestone-2/035-driver-sign-up/plan.md` | 0 problems |
| The seven checks of the pull request | Green |

### Criterion and proof

| Criterion | Proof |
|---|---|
| Sign-up and upload on the local stack, and the blob exists | B2, B4 |
| An unsupported type is refused before the upload | UT-043, B6 |
| Component tests run in CI | The job "Front end" |
| The functional cases | FT-029: B2. FT-030: a test of slice 2 sends category B, and D271. FT-031: slice 2, B2. FT-032: UT-031, B3. FT-033, FT-034: UT-032, UT-033. FT-035: UT-029, no identifier is asked or sent. FT-036: UT-035, B12. FT-037: UT-047. FT-039: UT-048. FT-041: UT-040, B2. FT-042: UT-041, B5. FT-043: UT-042. FT-045: UT-044, B6. FT-047: UT-043, B7. FT-048: the 409 of slice 3 |
| The UI cases | The tests with their names |
| PA-102 | The two tests of slices 2 and 3, B10, B11 |

## Files the coder may touch

**Code and tests, all under `web/src/`:** the new folder `app/registration/` (`registration.ts`, `sign-up-form.ts`, `driver-rules.ts`, `licence-photo.ts`, `registration-read.ts` (the read of `/me` of the three screens), their `.spec.ts`, and a `testing.ts` only if the fixtures are shared); `app/api/api-client.ts` and its spec (the comment of `statusOf` then names #36 only); `app/app.routes.ts`, `app/app.spec.ts`; `app/area/areas.ts` and, for its comment, `app/area/area.ts`; `app/auth/guards.spec.ts`; `app/signin/callback.ts` and its spec; `styles.css`.

**Evidence:** `docs/milestone-2/035-driver-sign-up/evidence/**` and `result.md`; `docs/milestone-2/032-angular-login/evidence/browser.mjs`.

**Not touched:** `MotorcycleRental/**`, `docs/prototype/**`, `.github/**`, `infra/**`, `web/package.json`, `web/package-lock.json`, `web/angular.json`, `web/nginx.conf.template`. `docs/process.md` does not change: no drawn step changes.

### Pages of record

| Page | What goes stale |
|---|---|
| `CLAUDE.md` | Line 19, "the other screens are still to come (#35 to #37)"; the line of the front end, "244 tests". A pattern only if one was settled: the candidates are the time limit by silence of an upload (D267) and the read before a large body (D273) |
| `README.md` | Line 13, "As outras áreas ... (#35 a #37)": the sign-up, the photo and the registration exist; #36 and #37 remain |
| `docs/guide/testing.md` | Line 12, 244 tests; a row for the browser check; any hurdle found |
| `docs/architecture.md` | Line 73 and the version in line 3, "#35 to #37" |
| `docs/system-use-cases.md` | Lines 30 to 32 "planned (#35)", line 78 "#35 to #37", and the "Screen: planned (#35)" of lines 162, 186 and 205, in the form the built screens use. Keep the word "planned" that `check-prototype.mjs` looks for |
| `docs/requirements-specification.md` | FR-33, Planned to Partial (`web/src/app/registration`; #36 and #37 left); the counts by state; the version |
| `docs/test-plan.md` | Line 31, "#35 to #37", and the version |
| `docs/ui-test-cases.md` | Version; the rows of UT-029 to UT-033 and UT-035 to UT-050 name their file, and keep "end to end (#38)"; UT-044 says that the size is refused when the file is chosen; UT-106, whose screens are of #35 and #36; the row of PA-102, done for `signup` and `photo`; the issues with no case left, line 306 |
| `docs/functional-test-cases.md` | Version; the row of #35 leaves section 9, as #33 and #34 did, and what that changes in "Cases that no screen issue receives" is what the checker asks; RK-72 gains FT-029 and FT-032, with B3 |
| `docs/risk-analysis.md` | RK-72 covers the rules of the driver too (FR-33, B3); a line in the history; the version. No new risk: RK-78 stays free |
| `docs/collaborations.md` | Section 5, what the front end does with the errors of these screens, and the version |
| `docs/business-use-cases.md` | Only if a sentence says that the screen of the driver is not built |
| `docs/milestones.md` | D266 to D273 |
| `docs/roadmap.html` | 35 in `SNAPSHOT.closed`, line 85, and the date |
| `docs/roadmap.md` | The row of the phase and a line of the history |
| `docs/milestone-2/roadmap-andamento.md` | The row T83 |

Totals of `check-artifacts.mjs` do not change: no identifier is created. Free numbers after this plan: D274, PA-138, RK-78, T84. PA-137 was left unused by #344 (`docs/milestone-2/344-csharp-lint/plan.md:85`).

`docs/milestone-2/088-ui-test-cases/evidence/deliberate-breaks.mjs` takes cases of #34 as examples of an open issue (UT-022) and is out of date since #34 closed, not by this issue. It is evidence of #88 and is not corrected here.

## Not confirmed

A researcher read, in the sources of the locked versions and running nothing, how the libraries behave (the upload progress of `HttpClient`, `timeout`, the router, jsdom, `DatePipe`, the end of a request in Kestrel), and the plan follows it. What is left:

1. Whether a 401, 413 or 429 answered before a large body was read survives the end of the connection on a slow network. The design does not depend on it: a 413 or 429 that is lost is told as "no answer". The control of B9 writes down what Chromium does.
2. The same, and the progress, in Firefox and Safari: the browser check runs in Edge.
3. Some phones convert a HEIC photo to JPEG when `accept` names only these types. If one does not, the person reads the refusal of the format.
