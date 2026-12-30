# Plan of #87: executable prototype of the screens

Approach: verification

The deliverable is a page to look at and approve. It calculates nothing and calls nothing: every amount, date and answer is a fixed value, so there is no logic of its own to plan with TDD. What a script can check about it is in the verification list.

## Practice

**Executable prototype**, as the issue names: every screen and state runs in the browser with fake data, and the owner approves it running before #88 and the Angular screens are written from it.

It fits because navigation, fields and refusals are cheap to change here, and because two open points (PA-92, PA-93) are easier to answer by looking at both options.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Drawings (Figma, images) | They do not run: a flow with a refusal in the middle is not felt, and nothing can compare them with a list |
| Angular with a fake backend | "Out of scope", and it would be kept instead of judged |
| A page that applies the real rules to what is typed | It would be a second copy of the rules, with tests of its own. The states already show each result |
| One HTML file for each screen | 13 files that repeat the frame, and a list of states in none of them |
| ES modules | They do not load over `file:`, so a double click would show an empty page |

## Decisions of this plan

Taken by the recommended option, to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why |
|---|---|---|
| D199 | The prototype is in English, and shows a sentence of the API as the API writes it. Where that sentence speaks of the protocol (`Idempotency-Key`), or none exists yet, the screen has words of its own, marked `screen` in the README | The repository, the artifacts and the refusals are in English, and a refusal has no code to translate by. A screen in Portuguese would show English refusals or invented translations. The language of the real screens is PA-98 |
| D200 | One page, plain scripts, no dependency. Each state has a name and an address (`index.html#fleet-empty`). What is typed is not read: the main button leads to the success, and every other state is chosen in the bar of the prototype | It opens by double click, #88 can point to a state by its name, and there is no rule to keep equal to the API |
| D201 | PA-92 and PA-93 are shown with a switch between their options, and neither is settled. The other open choices show the simplest reading, marked "Not decided" with their issue. The panel of SUC-19 is not drawn | The owner answers while looking. SUC-19 belongs to the operator, and its panel is chosen in #41 and #43 |

## Decisions for the owner

They enter the [progress page](../roadmap-andamento.md) and are asked while he looks at the prototype, with PA-92 and PA-93. None stops the build.

- **PA-98. The language of the real screens.** The people who rent are Brazilian; the API answers in English and gives no code by which to translate.
  - Options: (a) English; (b) Portuguese, with a stable code in each refusal of the API, which is a new issue before #33; (c) Portuguese, translating by the text of the sentence, which breaks when a sentence changes.
  - Recommended: (a) for Milestone 2. It costs nothing, and (b) can come later.
- **PA-99. Two things the screens need and the API does not give.**
  - A rental answers only the id of its motorcycle, and a driver has no address that reads one: "My rentals" cannot show model and plate. Options: (a) the answer of a rental gains model and plate, in #36; (b) the screen shows no motorcycle. Recommended: (a). The prototype shows them, marked.
  - The photo is PNG or BMP only, and the camera of a phone usually saves JPEG or HEIC. Options: (a) #24 also accepts JPEG; (b) keep. Recommended: (a). The prototype shows the refusal of today.

## Files of the prototype

`docs/prototype/`, five files:

| File | Content |
|---|---|
| `index.html` | The frame: bar, menu, `<main>`, note area. Loads the two scripts with plain `<script src>` |
| `style.css` | The look |
| `states.js` | The fake data, and `STATES`: for each name, its screen, kind, role, day, `render()` and, when there is one, its "Not decided" note. The only place where a state exists |
| `app.js` | Reads the address, draws the state, fills the bar and the index, follows the buttons. No amount, rule or refusal here |
| `README.md` | How to open; walks; screens and states; flows not drawn; what is fake; what is not decided |

**It opens by double click** on `docs/prototype/index.html`: nothing is installed or started. A local HTTP server is needed only by the script that takes the evidence.

### How it works

- **No address:** the index, with two buttons ("Walk as administrator", "Walk as driver": both go to `signin-start`) and every screen with a link to each state.
- **Bar**, above the screen and plainly not part of it: "Prototype, fake data", the day of the scene, a link to the index, and two native lists, screen and state. Choosing one changes the address.
- **From the flow:** a button or link of the screen has `data-go="<state>"`, and `data-then="<state>"` when the next one comes by itself: a loading state after 1 second, a live change after 3. Opened by its address, a loading state stays.
- **By address:** `#<state>`. An unknown name says "This state does not exist" and links the index; the name is not written in the page.
- The state drawn is in `<main data-state="..." data-kind="...">`, and in the title of the page.
- **The wait of `data-then` is the only mechanism with time.** Any change of address cancels it, so who leaves during a loading is not brought back; a second click on the button does not start a second one; the result takes the place of the loading in the history, so Back returns to the form.
- Text enters by `textContent` or fixed markup of `states.js`; nothing from the address or from a field enters the page.

### The look

- Fonts of the system, one accent colour, white background, no logo, no image. Light theme only.
- Text contrast of 4.5:1 or more. An error is told by words and an icon in text, never by colour alone.
- Native elements: `button`, `a`, `input`, `select`, `table`, `label` for each field. The error of a field is under it and tied by `aria-describedby`. After each change of state the focus goes to the `h1`; an error has `role="alert"`, a loading or live change `role="status"`.
- Everything is reached by Tab, with an outline of 3 px in `:focus-visible`.
- Driver screens are drawn for 360 px first: one column, buttons of 44 px or more, lists as cards. Administrator screens use tables from 768 px and cards below. No sideways scrolling at 360 px in any state.
- A button that was pressed is disabled while its loading lasts.

Menu of the administrator: Motorcycles, Notifications, Sign out. Of the driver: Rent, My rentals, My registration, Sign out.

## Fake data

Taken from section 2 of the [functional test cases](../../functional-test-cases.md) where it exists. Nobody real.

- **Day of the scene:** 10 June 2030; in the screens `rental`, `return` and `payment`, 14 June 2030 (21 June in `return-no-penalty`). The bar says it.
- **Driver One:** `DRV-001`, 12.345.678/0001-95, born 1990-05-15, licence 12345678901, category A. The administrator is "Admin One".
- **Fleet**, in the order of the plates:

| Plate | Identifier | Year | Model | |
|---|---|---|---|---|
| ABC1D23 | MOTO-001 | 2030 | Model A | the one that is rented |
| BRA2E19 | MOTO-003 | 2029 | Model B | |
| DEF4G56 | MOTO-004 | 2028 | Model A | leaves the list in `available-changed` |
| GHI7J89 | MOTO-005 | 2029 | Model B | rented by someone else: not in `available-*` |
| JKL1234 | MOTO-006 | 2024 | Model C | has a notification |
| MNO5P67 | MOTO-007 | 2024 | Model C | has a notification, the newest |
| XYZ9K87 | MOTO-002 | 2030 | Model A | |
| PQR2S34 | MOTO-2024 | 2024 | Model A | the one registered in the walk: only in `fleet-registered` and `notifications-new` |

- **Pages** of 5, so that a second page exists; the API gives 20 by default. The available ones come by model and then plate: ABC1D23, DEF4G56, XYZ9K87, BRA2E19, JKL1234, and MNO5P67 on page 2.
- The fleet does not say which motorcycle is rented: the API does not answer it.
- **Plans** (days, a day, total, early return, extra day): 7, 30.00, 210.00, 20%; 15, 28.00, 420.00, 40%; 30, 22.00, 660.00, none; 45, 20.00, 900.00, none; 50, 18.00, 900.00, none; extra day 50.00 in all. Amounts are written `R$ 210.00`, as the API does.
- **Rental R1:** ABC1D23, 7 days, starts 11 June, expected end 18 June, 210.00. **R0**, completed: XYZ9K87, 7 days, 1 to 8 May 2030, returned 8 May, 210.00. **R2**, only in `return-no-penalty`: 30 days, 11 June to 11 July, 660.00.
- **Returns:**

| State | Return date | Days used | Base | Penalty | Extra | Final | Sentence of the API |
|---|---|---|---|---|---|---|---|
| `return-early` | 14 June | 3 | 90.00 | 24.00 | 0.00 | 114.00 | Early return detected. A penalty of R$ 24.00 will be applied. |
| `return-on-day` | 18 June | 7 | 210.00 | 0.00 | 0.00 | 210.00 | Return on expected date. No additional charges. |
| `return-late` | 20 June | 9 | 210.00 | 0.00 | 100.00 | 310.00 | Late return detected. An additional fee of R$ 100.00 will be applied. |
| `return-start-day` | 11 June | 1 | 30.00 | 36.00 | 0.00 | 66.00 | Early return detected. A penalty of R$ 36.00 will be applied. |
| `return-no-penalty` (R2) | 21 June | 10 | 220.00 | 0.00 | 0.00 | 220.00 | Early return detected. No penalty will be applied; the days used are charged. |

The script computes these rows and the plans again from `RentalPlanCatalog.cs`; the prototype only shows them.

## Screens and states

13 screens, 104 states. The kinds are `start`, `empty`, `loading`, `error`, `success`. "A" after a text means that the sentence is the API's and must exist in `MotorcycleRental/src`; the others are words of the screen, and the builder may improve them, in both places. The tables go to the README with these columns; there, "As ..." and "The row" are written out, with the sentences between double quotes. "nd" marks a note "Not decided" with its issue.

### `signin`: sign in (SUC-01), both roles

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `signin-start` | start | SUC-01 main | "Sign in", one button |
| `signin-provider` | start | SUC-01 main, A1 | A stand-in of the page of the identity provider, said so: "Continue as Admin One", "Continue as Driver One", "Create an account" (which gives the role driver) |
| `signin-refused` | error | SUC-01 E1 | The stand-in: "The provider did not accept what was typed" |
| `signin-loading` | loading | SUC-01 main | "Signing you in" |
| `signin-unavailable` | error | SUC-01 E5 | "Sign-in is unavailable now. Try again later". nd #28 |
| `signin-ended` | error | SUC-01 E2 | "Your session ended. Sign in again" |
| `signin-forbidden` | error | SUC-01 E3, E4 | "Your account may not open this page" |
| `signin-signed-out` | success | SUC-01 A2 | "You signed out" |

The administrator goes on to `fleet-list`, the driver to `signup-form`.

### `fleet`: motorcycles (SUC-02), administrator

Columns: plate, identifier, year, model. A search by part of the plate, a pager, "Register a motorcycle".

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `fleet-loading` | loading | SUC-02 main | "Loading the motorcycles" |
| `fleet-list` | success | SUC-02 main | Page 1 of 2, 7 motorcycles |
| `fleet-page-2` | success | SUC-02 A3 | The last two |
| `fleet-filtered` | success | SUC-02 A1 | Search `abc`: 1 motorcycle |
| `fleet-empty` | empty | SUC-02 A2 | "No motorcycle registered yet" |
| `fleet-no-match` | empty | SUC-02 A2 | "No plate has \"zzz\"", with "Clear the search" |
| `fleet-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" |
| `fleet-registered` | success | SUC-03 main | "Motorcycle PQR2S34 registered", page 2 of 8 motorcycles with its row marked, link to the notifications |

### `new`: register a motorcycle (SUC-03), administrator

Fields: identifier, year, model, plate, with the hint "ABC1234 or ABC1D23; kept in capitals". Success: `fleet-registered`.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `new-form` | start | SUC-03 main | Filled with MOTO-2024 |
| `new-loading` | loading | SUC-03 main | "Registering" |
| `new-fields` | error | SUC-03 E1 | By field (A): "Identifier is required", "Year must be between 1900 and 2031", "Model is required", "Plate must be in format ABC1234 or ABC1D23" |
| `new-plate-exists` | error | SUC-03 E2 | "Plate already exists" (A) |
| `new-no-answer` | error | section 3 | "No answer arrived. The motorcycle may have been registered: look for its plate before sending again", link to the list |

### `notifications` (SUC-04, SUC-18), administrator

Columns: stored at, plate, identifier, model, year. Newest first.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `notifications-loading` | loading | SUC-04 main | "Loading the notifications" |
| `notifications-list` | success | SUC-04 main | MOTO-007, MOTO-006 |
| `notifications-new` | success | SUC-04 A3, SUC-18 main, SUC-03 A3 | "1 new notification", MOTO-2024 on top, with no reload |
| `notifications-empty` | empty | SUC-04 A1 | "No notification yet. One is stored when a motorcycle of 2024 is registered" |
| `notifications-reconnecting` | error | SUC-18 A1 | The list stays, with "Live updates stopped. Reconnecting" |
| `notifications-error` | error | section 3 | As `fleet-error` |

### `signup`: sign up as a driver (SUC-08), driver

Fields: identifier (option A only), full name, company number (CNPJ), birth date, licence number (CNH), category (A, B, AB), with the hint "Only A or AB can rent". Success: `photo-form`. nd #29 on every state: what shows that the document belongs to who sends it.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `signup-form` | start | SUC-08 main, A2 | PA-92 option A: the driver types the identifier. Numbers with punctuation |
| `signup-form-b` | start | SUC-08 main | PA-92 option B: no such field |
| `signup-loading` | loading | SUC-08 main | "Signing you up" |
| `signup-fields` | error | SUC-08 E1 | By field (A): "Identifier is required", "Name is required", "CNPJ is not valid", "Driver must be at least 18 years old", "CNH must have 11 digits", "CNH type is required: A, B or AB" |
| `signup-cnpj-exists` | error | SUC-08 E2 | "CNPJ already exists" (A) |
| `signup-cnh-exists` | error | SUC-08 E3 | "CNH already exists" (A) |
| `signup-identifier-exists` | error | SUC-08 E4 | "Identifier already exists" (A). Exists in option A only, and says so |
| `signup-already` | error | SUC-08 E5 | "You are already registered as a driver", link to the registration. nd #29 |
| `signup-no-answer` | error | section 3 | "No answer arrived. You may be registered already: open My registration before sending again" |

### `photo`: licence photo (SUC-10), driver

Hint: "PNG or BMP, up to 5 MB". The photo is never shown back: nd #24.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `photo-form` | empty | SUC-08 main, SUC-10 main | "You are registered. Send the photo of your licence: without it you cannot rent". "Choose the photo" is a button that opens no file window |
| `photo-chosen` | start | SUC-10 main | `licence.png`, 1.2 MB, "Send" |
| `photo-loading` | loading | SUC-10 main | "Sending the photo" |
| `photo-done` | success | SUC-10 main | "Photo received", links to the registration and to rent |
| `photo-replace` | start | SUC-10 A1 | "We have a photo. A new one takes its place" |
| `photo-no-file` | error | SUC-10 E1 | "File is required" (A) |
| `photo-format` | error | SUC-10 E5 | `licence.jpg`: "Invalid image format. Only PNG and BMP are allowed" (A). nd PA-99 |
| `photo-too-large` | error | SUC-10 E3 | "The photo is larger than 5242880 bytes" (A) |
| `photo-error` | error | section 3 | "No answer arrived. Send the photo again: it takes the place of the one before" |

### `registration`: my registration (SUC-09), driver

Shows name, identifier (nd PA-92), company number, birth date, licence number and category, and whether the photo was received. nd #29: how the screen finds the registration from the sign-in.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `registration-loading` | loading | SUC-09 main | "Loading your registration" |
| `registration-view` | success | SUC-09 main | The data, "Licence photo: received" |
| `registration-no-photo` | empty | SUC-09 A2 | The data, "Licence photo: not sent", link to send it |
| `registration-none` | empty | SUC-09 E1 | "You are not registered as a driver yet", link to sign up |
| `registration-error` | error | section 3 | As `fleet-error` |

### `available`: rent, step 1 (SUC-11, SUC-18), driver

The five plans as a choice, 7 days already chosen, each with a day, total, early return and extra day. Below, the motorcycles as cards (model, year, plate), each with "Choose". nd #28: whether this can be seen with no sign-in.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `available-loading` | loading | SUC-11 main | "Loading motorcycles and plans" |
| `available-list` | success | SUC-11 main | Page 1 of 2, 6 motorcycles |
| `available-page-2` | success | SUC-11 A2 | MNO5P67 |
| `available-empty` | empty | SUC-11 A1 | "No motorcycle is free now", and the plans |
| `available-changed` | success | SUC-11 A3, SUC-18 main | "DEF4G56 was just rented and left the list", 5 motorcycles, with no reload |
| `available-reconnecting` | error | SUC-18 A1 | As `notifications-reconnecting` |
| `available-error` | error | section 3 | As `fleet-error` |

### `confirm`: rent, step 2 (SUC-12), driver

Shows motorcycle, plan, start, expected end, total. A refusal keeps the summary and says what to do next.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `confirm-form` | start | SUC-12 main, SUC-11 A4 | ABC1D23, 7 days, starts 11 June, expected end 18 June, R$ 210.00, "Confirm the rental". nd #36: where the dates come from before the rental exists |
| `confirm-loading` | loading | SUC-12 main | "Renting" |
| `confirm-done` | success | SUC-12 main | "Rented. It starts tomorrow, 11 June 2030", link to my rentals |
| `confirm-category-b` | error | SUC-12 E4 | "Driver cannot rent. Only drivers with CNH type A or AB are allowed" (A) |
| `confirm-has-rental` | error | SUC-12 E5 | "Driver already has an active rental" (A), link to my rentals |
| `confirm-motorcycle-gone` | error | SUC-12 E6 | "Motorcycle not found" (A), link to choose another |
| `confirm-motorcycle-taken` | error | SUC-12 E7 | "Motorcycle is not available" (A), link to choose another |
| `confirm-busy` | error | SUC-12 E8 | "The motorcycle was changed or deleted by another request. Read it again and repeat the operation" (A) |
| `confirm-no-photo` | error | SUC-12 E9 | "Send the photo of your licence before renting", link to send it. nd #57: the status and the sentence; that the photo is required is decided |
| `confirm-not-registered` | error | SUC-12 E13 | "Register as a driver before renting", link to sign up. nd #29 |
| `confirm-no-answer` | error | SUC-12 A1, A3 | "No answer arrived. Try again: you will not rent twice" |
| `confirm-still-running` | loading | SUC-12 E10, E12 | "Your first request is still being processed. Trying again in a moment" |

### `rentals`: my rentals (SUC-13), driver

Cards: motorcycle (nd PA-99), plan, start, expected end, status, and the amount charged when completed.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `rentals-loading` | loading | SUC-13 main | "Loading your rentals" |
| `rentals-list` | success | SUC-13 main | R1 active, R0 completed |
| `rentals-empty` | empty | SUC-13 A2 | "You have no rental yet", link to rent |
| `rentals-error` | error | section 3 | As `fleet-error` |

### `rental`: one rental (SUC-13), driver

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `rental-loading` | loading | SUC-13 A1 | "Loading the rental" |
| `rental-active` | success | SUC-13 A1 | R1: dates, a day, total of the plan, "Return this motorcycle" |
| `rental-completed` | success | SUC-13 A1 | R1 returned 14 June: penalty 24.00, extra 0.00, charged 114.00, "Payment confirmed". nd #68: where the payment is read |
| `rental-not-found` | error | SUC-13 E1 | "Rental not found" (A), link to my rentals |
| `rental-error` | error | section 3 | As `fleet-error` |

### `return`: return (SUC-14, SUC-15), driver

A date field and "See the amount" (nothing is stored), then the amount and "Return this motorcycle", then a confirmation. In the prototype the date is fixed by the state: the field is read-only, and a list "Try another day" beside it has the four days of R1 in the table of returns. Only `return-early` has the button "Return this motorcycle", because the confirmation is of 14 June; below the other results, outside the screen, a note says that the walk goes on from that day. A fixed line says: "A return is registered from today up to the expected end. A later day is only an estimate". nd #303 on every state: who confirms a return, and what one registered before its day charges.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `return-form` | start | SUC-14 main | R1, the date 14 June |
| `return-simulating` | loading | SUC-14 main | "Calculating" |
| `return-early` | success | SUC-14 main, A1 | The row of the table, with "Return this motorcycle" |
| `return-on-day` | success | SUC-14 A3 | The row |
| `return-late` | success | SUC-14 A4 | The row |
| `return-start-day` | success | SUC-14 A5 | The row |
| `return-no-penalty` | success | SUC-14 A2 | The row; the note says that it is another rental, R2. Reached from the bar and the index only |
| `return-no-date` | error | SUC-14 E1, SUC-15 E2 | "Return date is required" (A) |
| `return-before-start` | error | SUC-14 E4, SUC-15 E5 | 10 June: "Return date cannot be before the rental start date" (A) |
| `return-too-far` | error | SUC-14 E5 | 31 December 9999: "Return date is too far in the future" (A) |
| `return-error` | error | section 3 | As `fleet-error`; "Nothing was stored" |
| `return-confirm` | start | SUC-15 main | "Return on 14 June 2030 for R$ 114.00? It cannot be undone", confirm or go back |
| `return-loading` | loading | SUC-15 main | "Registering the return" |
| `return-done` | success | SUC-15 main, A1 | PA-93 option A: "Returned. R$ 114.00. The charge was asked for", goes on to the payment by itself |
| `return-done-b` | success | SUC-15 main | PA-93 option B: "Returned. R$ 114.00 to pay", with "Pay now" |
| `return-not-active` | error | SUC-14 E3, SUC-15 E4 | "Rental is not active" (A), link to the rental |
| `return-before-today` | error | SUC-15 E6 | 12 June: "Return date cannot be before today. Send today's date" (A) |
| `return-after-end` | error | SUC-15 E7 | 20 June: "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed" (A) |
| `return-no-answer` | error | SUC-15 A2, A4 | "No answer arrived. Try again: the motorcycle will not be returned twice" |
| `return-still-running` | loading | SUC-15 E8, E10 | As `confirm-still-running` |

### `payment` (SUC-16, SUC-18), driver

Says on every state "Simulated payment: no real money moves". All of it is planned (#66 to #70), and the words are of the screen.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `payment-waiting` | loading | SUC-16 main | "Waiting for payment", R$ 114.00 |
| `payment-confirmed` | success | SUC-16 main, SUC-18 main | "Payment confirmed", with no reload |
| `payment-reconnecting` | error | SUC-16 A1, SUC-18 A1 | "Live updates stopped. Reconnecting; the state will be read again" |
| `payment-late` | error | SUC-16 E1 | "The confirmation has not arrived. The rental stays waiting for payment". nd #66: what happens next |
| `payment-asking-b` | loading | SUC-16 main | PA-93 option B only: "Asking for the charge" |
| `payment-not-asked-b` | error | SUC-16 main | PA-93 option B only: "We do not know if the charge was asked for", "Try again" |

### Kinds a screen does not have

The README says it in one line for each: no `empty` in `signin`, `new`, `signup`, `confirm`, `rental`, `return`, `payment` (nothing is listed); no `success` in `new` and `signup` (it is `fleet-registered` and `photo-form`).

### Flows with no state

The README has them in a table, with the reason:

| Flow | Reason |
|---|---|
| SUC-01 A3, A4, E6; SUC-12 A2, A4; SUC-15 A3, A5 | The application solves it and the person sees nothing: it renews the token, repeats the request, always sends a key and takes a new one for a new attempt |
| SUC-02 A4, E1; SUC-09 A1 | The screen does not ask for one record that way |
| SUC-02 E2; SUC-10 E2, E4; SUC-12 E1, E2, E3, E11; SUC-13 E2; SUC-14 E2; SUC-15 E1, E3, E9; SUC-18 E1, E2 | Only a request that the screens do not make |
| SUC-03 A1, A2; SUC-08 A1 | Looks as the main flow. What category B cannot do is `confirm-category-b` |
| SUC-04 A2; SUC-13 A3 | The pager of `fleet-page-2` |
| SUC-10 E6 | The flow is known to be wrong (observation of #86 in the progress page) and is corrected with #24 |

The 429 of section 3 takes the place of the sentence of `fleet-error` in any screen, and is said there and not drawn. SUC-05, SUC-06, SUC-07 and SUC-17 have no screen; SUC-19 is of #43 (D201).

## The two open points

Below the screen, outside its frame, a box "Not decided: PA-92" or "PA-93" with the two options as buttons that change the state, the chosen one marked by `aria-pressed`, and a line on what each brings. The box does not say which one is recommended in PA-92, because no page recommends one.

| Point | Where | Option A | Option B |
|---|---|---|---|
| PA-92 | `signup-form`, `signup-form-b` | The driver types an identifier, as the API asks today. One more field, one more refusal (`signup-identifier-exists`) | The driver does not see it: the screen makes one, or the API stops asking for it. In the second case the API changes |
| PA-93 | `return-done`, `return-done-b` | The platform asks for the charge when it registers the return (recommended to #66). The amount never comes from the browser | The screen asks. If the driver closes the page first, the rental is returned and no charge exists; and the request can fail (`payment-not-asked-b`) |

## Walks

In the README, one row for each of the 14 use cases of the administrator and the driver, with the states in order. The script follows them by pressing what is on the screen, never the bar.

| Use case | States |
|---|---|
| SUC-01 | `signin-start` > `signin-provider` > `signin-loading` > `fleet-list`; and, as the driver, > `signup-form` |
| SUC-02 | `fleet-list` > `fleet-page-2` |
| SUC-03 | `fleet-list` > `new-form` > `new-loading` > `fleet-registered` |
| SUC-04, SUC-18 | `fleet-registered` > `notifications-list` > `notifications-new` |
| SUC-08 | `signup-form` > `signup-loading` > `photo-form`; and from `signup-form-b` |
| SUC-10 | `photo-form` > `photo-chosen` > `photo-loading` > `photo-done` |
| SUC-09 | `photo-done` > `registration-loading` > `registration-view` |
| SUC-11 | `registration-view` > `available-loading` > `available-list` |
| SUC-12 | `available-list` > `confirm-form` > `confirm-loading` > `confirm-done` |
| SUC-13 | `confirm-done` > `rentals-loading` > `rentals-list` > `rental-loading` > `rental-active` |
| SUC-14 | `rental-active` > `return-form` > `return-simulating` > `return-early` |
| SUC-15 | `return-early` > `return-confirm` > `return-loading` > `return-done` |
| SUC-16 | `return-done` > `payment-waiting` > `payment-confirmed`; and `return-done-b` > `payment-asking-b` > `payment-waiting` |

## The script

`docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs`: Node with no package. It serves `docs/prototype/` on a free local port, opens the installed Edge (or `--browser <path>`) with no window and a temporary profile, and drives it by the DevTools protocol over the `WebSocket` of Node. `--dir <folder>` checks a copy; `--screenshots` also writes the images. It prints its counts and a line for each difference, exits 1 on a difference, and ends by itself with exit 1 after 90 seconds. It always closes the browser and erases the profile. A reading that finds zero of anything is a difference.

If this Node has no `WebSocket`, the builder uses Playwright installed outside the repository, with the same checks, and says so in `result.md`.

| Compared | With |
|---|---|
| States, both ways: name, screen, kind | The tables of the README; `STATES`; the links of the index; what `<main>` says after each address is opened |
| The text of each state | The column "What it shows" of the README: each sentence between double quotes is in the text drawn. No two states draw the same `<main>`. An unknown address draws no state |
| Sentences marked "A" | The text of `MotorcycleRental/src`, where `{...}` stands for a value |
| Flows, both ways | Each main, `A` and `E` of the 14 cards of `docs/system-use-cases.md` is in a state or in the table of flows with no state, and not in both |
| Kinds | Each screen has the five, or a line that says why not (`start` is asked of no screen) |
| Plans and returns | Computed again from the rates of `RentalPlanCatalog.cs` |
| Walks | Pressed one by one, from the first state to the last |
| The wait | Leaving a loading for another state and waiting 2 seconds: the state chosen stays. Two clicks: one result, and Back returns to the form |
| "Not decided" | Each state marked nd shows its issue or point; the two switches go and come back |
| The look | In every state: contrast of each text against its background 4.5:1 or more; each field has a label; no sideways scrolling at 360 px |
| Quiet | No request except the files of the folder; no error in the console |
| Double click | The index and one walk opened by `file:` |

## What changes in each file

| File | Change |
|---|---|
| `docs/prototype/` | New: the five files |
| `docs/milestones.md` | D199 to D201. Under LCA, one row: the prototype, version 1.0, "approved running by the owner on <date> (#87)", written only after he answers |
| `docs/guide/pages.md` | Two rows in "Commands": open the prototype; run the script |
| `docs/roadmap.html` | 87 enters `SNAPSHOT.closed`, with the date |
| `docs/roadmap.md` | One entry in the timeline |
| `docs/milestone-2/roadmap-andamento.md` | Row T65 (T64 is left to #28); PA-98 and PA-99; what the owner said about PA-92 and PA-93, if he says it |
| `docs/milestone-2/087-screen-prototype/` | `plan.md`, `result.md`, `evidence/` |

Not touched: `MotorcycleRental/`, `CLAUDE.md`, `docs/system-use-cases.md`, `docs/functional-test-cases.md`, `docs/scope.md` (its state column is of 2026-12-22), `docs/risk-analysis.md`, `docs/tools/`, `.github/`, `.claude/`. RK-58 is not used, unless a defect is found. No `UT-` identifier: it belongs to #88. No issue is edited, except the link to this plan in the body of #87.

## Verification list

Run in Git Bash, from the root of the worktree. Outputs go to `evidence/`, with no path of the machine. `S=docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs`.

| # | Criterion | Command or check | Expected |
|---|---|---|---|
| V1 | Every system use case with a screen can be walked through | `node $S` | `walks: 14 use cases of 14`, `flows: all in a state or in the list of the ones with none`; exit 0. SUC-19 is told apart |
| V2 | The list of the README matches the prototype | The same run, saved as `01-check.txt` | `screens 13, states 104 in the README, 104 in the prototype, 104 drawn, 0 differences`, or the numbers of that day; exit 0, in about a minute |
| V3 | **Deliberate breaks:** the check can fail | On copies outside the repository, one change each, `node $S --dir <copy>`: (a) a row of the README removed; (b) a state removed from `states.js`; (c) a kind changed; (d) one word of a sentence marked "A" changed in both places; (e) 114.00 changed to 115.00; (f) a `data-go` of a walk removed; (g) a flow taken from the README; (h) a grey text of low contrast; (i) an image of another address; (j) the cancelling of the wait removed; (k) a "Not decided" note removed | Exit 1 eleven times, each naming what was changed; the untouched folder exits 0 after them |
| V4 | Screenshots of each screen | `node $S --screenshots`; each image is opened after it is saved | 15 images in `evidence/screens/`: one for each screen in its main state, and `signup-form-b` and `return-done-b`. Driver at 390 px, administrator at 1280 px. None blank |
| V5 | It opens by double click | `docs/prototype/index.html` opened from the Explorer, with the network of the browser off | The index; the walk of the driver to the end |
| V6 | Keyboard | The walk of the driver with Tab, Enter, Space and arrows only | It ends; the focus is always seen |
| V7 | The fields are the ones of the API | The reviewer reads each form and list against the request and response classes and the validators | No field missing or invented, except the ones marked "Not decided" |
| V8 | Nothing open was settled | The reviewer reads section 9 of the system use cases against the notes; `grep -n 'PA-92\|PA-93' docs/prototype/README.md` | Each choice that changes a screen has its note; the ones that change none are listed in the README; both options of both points are there |
| V9 | The other checkers | `node docs/tools/check-artifacts.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; the same with `docs/prototype/README.md`; `node docs/tools/check-roadmap.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/087-screen-prototype/plan.md` | 0 problems, 0 broken |
| V10 | Only the files of this plan, and clean text | `git diff --name-only origin/main...HEAD`; `iconv -f utf-8 -t utf-8` on each changed page; `grep -rn 'Users' docs/prototype docs/milestone-2/087-screen-prototype/evidence`; the reviewer looks for personal data and for the name of the company of the challenge; nothing of `.playwright-mcp/` is committed | Only the files above; nothing else printed |
| V11 | The owner approved the prototype running | He opens it and answers. `grep -n 'prototype/README.md' docs/milestones.md` | The row with his answer and its date. Before he answers there is no such row and no merge |
| V12 | The whole suite | The six required checks of the pull request | Green; no code changed |

In the table, `\|` is how Markdown writes `|`; in the terminal it is a plain `|`.

## Order of work

1. `states.js` with `signin` and `fleet`, `app.js`, `index.html`, `style.css`; the script with the states and the walks. Then the other screens, one at a time, each with its rows of the README.
2. V1 to V6.
3. The review: V7, V8 and the diff against this plan. Corrections, and V1 to V4 again.
4. `result.md` and the records, without the row of the approval. `main` merged. Pull request with `Closes #87`, saying that it waits for the owner; V9, V10, V12.
5. **The owner sees it running**: the path to double click, the two walks, and four questions: does he approve; PA-92; PA-93; PA-98 and PA-99.
6. If he asks for a change: it is made, V1 to V4 run again, and he sees it again. If he does not answer, the pull request stays open.
7. His answer enters `docs/milestones.md` (V11), the checks run again, and it is merged. The joint approval of #84 to #88 is not asked here.

`result.md` has: each criterion with its proof; what changed from this plan; what the owner said, point by point; what was learned about the practice, which is used for the first time; and that no request of the API can show this change, so nothing was checked on the Compose stack.

## Not confirmed

- That the Node of this machine has a global `WebSocket`, and that Edge accepts to be driven with no window. Edge is installed; no command was run.
- That the script ends in about a minute with 104 states.
- That phones save JPEG or HEIC by default (PA-99): general knowledge, not read in a source.
- The texts of #24, #28, #29, #31 to #37, #57, #66 to #70 and #303 were not read: what is said of them comes from the system use cases and the progress page. If one of them sets the language of the screens, it wins over D199 and PA-98.
