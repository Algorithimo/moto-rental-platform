# Prototype of the screens

The screens of the administrator and of the driver, running in the browser with fake data, for the UI test cases (#88) and the Angular screens (#32 to #37, #70) to be written from them. Version 1.0, approved by the owner on 2026-12-29. Derived from the [system use cases](../system-use-cases.md) and from section 2 of the [functional test cases](../functional-test-cases.md); planned in [#87](../milestone-2/087-screen-prototype/plan.md).

## How to open it

Double click `docs/prototype/index.html`. Nothing is installed or started, and no network is needed.

- The first page lists every screen and state. "Walk as administrator" and "Walk as driver" start at the sign-in; from there, press the main button of each screen.
- The grey bar at the top is not part of the product. It says the day of the scene and has two lists, screen and state, that open any state.
- Each state has an address: `index.html#fleet-empty`.
- Below the white screen, outside it, are the notes: what the owner decided, what is planned and the API does not do yet, what is not decided, and what is only of the prototype.
- When a screen would wait for the platform, the walk waits 1 second. What arrives by itself (a notification, a payment) takes 3. A loading state opened by its address stays.

## What is fake

- **All of it.** The people, the motorcycles, the rentals and the amounts are written in [states.js](states.js). Nothing is calculated, stored or sent, and what is typed is not read: the main button always leads to the success, and every other result is chosen in the bar.
- The page of the identity provider is a stand-in, and says so. "Choose the photo" opens no window. No payment exists.
- The day of the scene is 10 June 2030; in `rental`, `return` and `payment` it is 14 June 2030, and 21 June in `return-no-penalty`.
- The lists have 5 in a page, so that a second page exists. The API gives 20 by default.
- The list of rentals is one fixed picture: after the return it still shows R1 as active.
- The list of motorcycles does not say which one is rented, because the API does not answer it.

## Words

The prototype is in English (D199); the real screens of Milestone 2 are in English too, and Portuguese may come later (PA-98). In the tables, a sentence between double quotes is on the screen as written:

- **(A)**: it is the sentence of the API, and exists in the code.
- **(screen)**: it is of the screen, because the API has no sentence for it yet, or speaks there of the protocol (`Idempotency-Key`).

## Walks

Each use case, with the states in the order in which the buttons lead to them.

| Use case | States |
|---|---|
| SUC-01 | `signin-start` > `signin-provider` > `signin-loading` > `fleet-list`; `signin-start` > `signin-provider` > `signin-loading` > `signup-form-b` |
| SUC-02 | `fleet-list` > `fleet-page-2` |
| SUC-03 | `fleet-list` > `new-form` > `new-loading` > `fleet-registered` |
| SUC-04 | `fleet-registered` > `notifications-list` > `notifications-new` |
| SUC-08 | `signup-form-b` > `signup-loading` > `photo-form`; `signup-form` > `signup-loading` > `photo-form` |
| SUC-09 | `photo-done` > `registration-loading` > `registration-view` |
| SUC-10 | `photo-form` > `photo-chosen` > `photo-loading` > `photo-done` |
| SUC-11 | `registration-view` > `available-loading` > `available-list` |
| SUC-12 | `available-list` > `confirm-form` > `confirm-loading` > `confirm-done` |
| SUC-13 | `confirm-done` > `rentals-loading` > `rentals-list` > `rental-loading` > `rental-active` |
| SUC-14 | `rental-active` > `return-form` > `return-simulating` > `return-early` |
| SUC-15 | `return-early` > `return-confirm` > `return-loading` > `return-done` |
| SUC-16 | `return-done` > `payment-waiting` > `payment-confirmed`; `return-done-b` > `payment-asking-b` > `payment-waiting` > `payment-confirmed` |
| SUC-18 | `fleet-registered` > `notifications-list` > `notifications-new`; `return-done` > `payment-waiting` > `payment-confirmed` |

## Screens and states

13 screens, 104 states. The kinds are `start`, `empty`, `loading`, `error` and `success`. The flow is the label in the system use cases; section 3 of that page is what any request can receive.

### `signin`: sign in, administrator and driver

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `signin-start` | start | SUC-01 main | What the application is for, and one button: "Sign in" (screen) |
| `signin-provider` | start | SUC-01 main, A1 | A stand-in of the page of the identity provider: "Continue as Admin One" (screen), "Continue as Driver One" (screen), "Create an account" (screen), which gives the role driver |
| `signin-refused` | error | SUC-01 E1 | In the stand-in: "The provider did not accept what was typed" (screen) |
| `signin-loading` | loading | SUC-01 main | "Signing you in" (screen) |
| `signin-unavailable` | error | SUC-01 E5 | "Sign-in is unavailable now. Try again later" (screen). Decided: #28 |
| `signin-ended` | error | SUC-01 E2 | "Your session ended. Sign in again" (screen) |
| `signin-forbidden` | error | SUC-01 E3, E4 | "Your account may not open this page" (screen) |
| `signin-signed-out` | success | SUC-01 A2 | "You signed out" (screen) |

The administrator goes on to `fleet-list` and the driver to `signup-form`.

### `fleet`: motorcycles, administrator

Plate, identifier, year and model, in the order of the plates; a search by part of the plate, the pages, and the button that registers one.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `fleet-loading` | loading | SUC-02 main | "Loading the motorcycles" (screen) |
| `fleet-list` | success | SUC-02 main | "Page 1 of 2, 7 motorcycles" (screen) |
| `fleet-page-2` | success | SUC-02 A3 | The last two: "Page 2 of 2, 7 motorcycles" (screen) |
| `fleet-filtered` | success | SUC-02 A1 | The search `abc`: "1 motorcycle" (screen) |
| `fleet-empty` | empty | SUC-02 A2 | "No motorcycle registered yet" (screen) |
| `fleet-no-match` | empty | SUC-02 A2 | "No plate has “zzz”" (screen), "Clear the search" (screen) |
| `fleet-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen) |
| `fleet-registered` | success | SUC-03 main | "Motorcycle PQR2S34 registered" (screen), its row marked in "Page 2 of 2, 8 motorcycles" (screen), and a link to the notifications |

### `new`: register a motorcycle, administrator

Identifier, year, model and plate, with the hint of the format of the plate. The success is `fleet-registered`.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `new-form` | start | SUC-03 main | The form, filled with MOTO-2024. "ABC1234 or ABC1D23; kept in capitals" (screen) |
| `new-loading` | loading | SUC-03 main | "Registering" (screen), the form closed |
| `new-fields` | error | SUC-03 E1 | By field: "Identifier is required" (A), "Year must be between 1900 and 2031" (A), "Model is required" (A), "Plate must be in format ABC1234 or ABC1D23" (A) |
| `new-plate-exists` | error | SUC-03 E2 | "Plate already exists" (A) |
| `new-no-answer` | error | section 3 | "No answer arrived. The motorcycle may have been registered: look for its plate before sending again" (screen), and a link to the list |

### `notifications`: notifications, administrator

When it was stored, plate, identifier, model and year, newest first.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `notifications-loading` | loading | SUC-04 main | "Loading the notifications" (screen) |
| `notifications-list` | success | SUC-04 main | MOTO-007 and MOTO-006 |
| `notifications-new` | success | SUC-04 A3, SUC-18 main, SUC-03 A3 | "1 new notification" (screen), MOTO-2024 on top, with no reload |
| `notifications-empty` | empty | SUC-04 A1 | "No notification yet. One is stored when a motorcycle of 2024 is registered" (screen) |
| `notifications-reconnecting` | error | SUC-18 A1 | The list stays, with "Live updates stopped. Reconnecting" (screen) |
| `notifications-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen) |

### `signup`: sign up as a driver, driver

Full name, company number (CNPJ), birth date, licence number (CNH) and category, with the hint "Only A or AB can rent" (screen). The success is `photo-form`. The driver does not see an identifier (PA-92); the platform makes the code itself (#29). The states other than `signup-form-b` were drawn with it, as the API asked before #29.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `signup-form` | start | SUC-08 main, A2 | Option A: the driver types the identifier. The numbers have punctuation. "Two steps: your data, and then a photo of your licence." (screen). Decided: PA-92, option B |
| `signup-form-b` | start | SUC-08 main | Option B: the same form with no identifier. Decided: PA-92, option B |
| `signup-loading` | loading | SUC-08 main | "Signing you up" (screen), the form closed. Decided: PA-92, option B |
| `signup-fields` | error | SUC-08 E1 | By field: "Identifier is required" (A), "Name is required" (A), "CNPJ is not valid" (A), "Driver must be at least 18 years old" (A), "CNH must have 11 digits" (A), "CNH type is required: A, B or AB" (A). Decided: PA-92, option B |
| `signup-cnpj-exists` | error | SUC-08 E2 | "CNPJ already exists" (A). Decided: PA-92, option B |
| `signup-cnh-exists` | error | SUC-08 E3 | "CNH already exists" (A). Decided: PA-92, option B |
| `signup-identifier-exists` | error | SUC-08 E4 | "Identifier already exists" (A). It exists in option A only. Decided: PA-92, option B |
| `signup-already` | error | SUC-08 E5 | "You are already registered as a driver" (A), and a button to the registration |
| `signup-no-answer` | error | section 3 | "No answer arrived. You may be registered already: open My registration before sending again" (screen). Decided: PA-92, option B |

### `photo`: licence photo, driver

The API answers the photo since #24, and no state shows it back.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `photo-form` | empty | SUC-08 main, SUC-10 main | "You are registered. Send the photo of your licence: without it you cannot rent" (screen), "Choose the photo" (screen), "PNG, BMP or JPEG, up to 5 MB" (screen) |
| `photo-chosen` | start | SUC-10 main | `licence.png`, 1.2 MB, "Send" (screen) |
| `photo-loading` | loading | SUC-10 main | "Sending the photo" (screen) |
| `photo-done` | success | SUC-10 main | "Photo received" (screen), and buttons to rent and to the registration |
| `photo-replace` | start | SUC-10 A1 | "We have a photo. A new one takes its place" (screen) |
| `photo-no-file` | error | SUC-10 E1 | "File is required" (A) |
| `photo-format` | error | SUC-10 E5 | `licence.pdf`: "Invalid image format. Only PNG, BMP and JPEG are allowed" (A) |
| `photo-too-large` | error | SUC-10 E3 | "The photo is larger than 5 MB" (A) |
| `photo-error` | error | section 3 | "No answer arrived. Send the photo again: it takes the place of the one before" (screen) |

### `registration`: my registration, driver

Name, identifier, company number, birth date, licence number and category, and whether the photo was received.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `registration-loading` | loading | SUC-09 main | "Loading your registration" (screen) |
| `registration-view` | success | SUC-09 main | The data, "Licence photo: received" (screen). Decided: PA-92, option B |
| `registration-no-photo` | empty | SUC-09 A2 | The data, "Licence photo: not sent" (screen), "Send the photo" (screen). Decided: PA-92, option B |
| `registration-none` | empty | SUC-09 E1 | "You are not registered as a driver yet" (screen), "Sign up" (screen) |
| `registration-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen) |

### `available`: rent, step 1, driver

The five plans as a choice, 7 days already chosen, each with a day, the total, the early return and the extra day. Below, the motorcycles in the order of the models and then of the plates, each with "Choose" (screen).

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `available-loading` | loading | SUC-11 main | "Loading motorcycles and plans" (screen). Decided: #28 |
| `available-list` | success | SUC-11 main | "Page 1 of 2, 6 motorcycles" (screen). Decided: #28. Not decided: #36 |
| `available-page-2` | success | SUC-11 A2 | MNO5P67: "Page 2 of 2, 6 motorcycles" (screen). Decided: #28. Not decided: #36 |
| `available-empty` | empty | SUC-11 A1 | "No motorcycle is free now" (screen), and the plans. Decided: #28. Not decided: #36 |
| `available-changed` | success | SUC-11 A3, SUC-18 main | "DEF4G56 was just rented and left the list" (screen), "Page 1 of 1, 5 motorcycles" (screen), with no reload. Decided: #28. Not decided: #36 |
| `available-reconnecting` | error | SUC-18 A1 | The list stays, with "Live updates stopped. Reconnecting" (screen). Decided: #28. Not decided: #36 |
| `available-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen). Decided: #28 |

### `confirm`: rent, step 2, driver

The motorcycle, the plan, the start, the expected end and the total. A refusal keeps them and says what to do next.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `confirm-form` | start | SUC-12 main, SUC-11 A4 | ABC1D23, 7 days, 11 to 18 June, "R$ 210.00" (screen), "Confirm the rental" (screen). Not decided: #36 |
| `confirm-loading` | loading | SUC-12 main | "Renting" (screen) |
| `confirm-done` | success | SUC-12 main | "Rented. It starts tomorrow, 11 June 2030" (screen), "See my rentals" (screen) |
| `confirm-category-b` | error | SUC-12 E4 | "Driver cannot rent. Only drivers with CNH type A or AB are allowed" (A) |
| `confirm-has-rental` | error | SUC-12 E5 | "Driver already has an active rental" (A), "See my rentals" (screen) |
| `confirm-motorcycle-gone` | error | SUC-12 E6 | "Motorcycle not found" (A), "Choose another motorcycle" (screen) |
| `confirm-motorcycle-taken` | error | SUC-12 E7 | "Motorcycle is not available" (A), "Choose another motorcycle" (screen) |
| `confirm-busy` | error | SUC-12 E8 | "The motorcycle was changed or deleted by another request. Read it again and repeat the operation" (A), "Try again" (screen) |
| `confirm-no-photo` | error | SUC-12 E9 | "The photo of your driving licence was not received. Send it before renting" (A), "Send the photo" (screen). Decided: #57 |
| `confirm-not-registered` | error | SUC-12 E13 | "Register as a driver before renting" (A), "Sign up" (screen) |
| `confirm-no-answer` | error | SUC-12 A1, A3 | "No answer arrived. Try again: you will not rent twice" (screen) |
| `confirm-still-running` | loading | SUC-12 E10, E12 | "Your first request is still being processed. Trying again in a moment" (screen) |

### `rentals`: my rentals, driver

A card for each: motorcycle, status, plan, start and expected end, and what was charged when completed.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `rentals-loading` | loading | SUC-13 main | "Loading your rentals" (screen) |
| `rentals-list` | success | SUC-13 main | R1 "Active" (screen), R0 "Completed" (screen). Planned: #36 |
| `rentals-empty` | empty | SUC-13 A2 | "You have no rental yet" (screen), "Choose a motorcycle" (screen) |
| `rentals-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen) |

### `rental`: one rental, driver

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `rental-loading` | loading | SUC-13 A1 | "Loading the rental" (screen) |
| `rental-active` | success | SUC-13 A1 | R1: the dates, a day, the total of the plan, "Return this motorcycle" (screen). Planned: #36 |
| `rental-completed` | success | SUC-13 A1 | R1 returned on 14 June: penalty 24.00, extra days 0.00, charged "R$ 114.00" (screen), "Payment confirmed" (screen). Planned: #36. Decided: D255 |
| `rental-not-found` | error | SUC-13 E1 | "Rental not found" (A), "See my rentals" (screen) |
| `rental-error` | error | section 3 | "An error occurred while processing your request" (A), "Try again" (screen) |

### `return`: return, driver

A date and "See the amount" (screen), with nothing stored; then the amount and the button that returns; then a confirmation. In the prototype the date is fixed by the state, and the list "Try another day" (screen) has the four days of R1. Only `return-early` has the button that returns, because the confirmation is of 14 June. Where the date is, a line says "You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate" (screen). A late return that was registered looks as `return-done`, with the extra days in the amount, and is not drawn.

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `return-form` | start | SUC-14 main | R1, the date 14 June, "See the amount" (screen) |
| `return-simulating` | loading | SUC-14 main | "Calculating" (screen) |
| `return-early` | success | SUC-14 main, A1 | 14 June: 3 days used, base 90.00, penalty 24.00, extra 0.00, final 114.00. "Early return detected. A penalty of R$ 24.00 will be applied." (A), "Return this motorcycle" (screen) |
| `return-on-day` | success | SUC-14 A3 | 18 June: 7 days used, base 210.00, penalty 0.00, extra 0.00, final 210.00. "Return on expected date. No additional charges." (A) |
| `return-late` | success | SUC-14 A4 | 20 June: 9 days used, base 210.00, penalty 0.00, extra 100.00, final 310.00. "Late return detected. An additional fee of R$ 100.00 will be applied." (A) |
| `return-start-day` | success | SUC-14 A5 | 11 June: 1 day used, base 30.00, penalty 36.00, extra 0.00, final 66.00. "Early return detected. A penalty of R$ 36.00 will be applied." (A) |
| `return-no-penalty` | success | SUC-14 A2 | Another rental, R2, of 30 days. 21 June: 10 days used, base 220.00, penalty 0.00, extra 0.00, final 220.00. "Early return detected. No penalty will be applied; the days used are charged." (A) |
| `return-no-date` | error | SUC-14 E1, SUC-15 E2 | "Return date is required" (A) |
| `return-before-start` | error | SUC-14 E4, SUC-15 E5 | 10 June: "Return date cannot be before the rental start date" (A) |
| `return-too-far` | error | SUC-14 E5 | 31 December 9999: "Return date is too far in the future" (A) |
| `return-error` | error | section 3 | "An error occurred while processing your request" (A), "Nothing was stored" (screen), "Try again" (screen) |
| `return-confirm` | start | SUC-15 main | "Return on 14 June 2030 for R$ 114.00? It cannot be undone" (screen), "Confirm the return" (screen), "Go back" (screen) |
| `return-loading` | loading | SUC-15 main | "Registering the return" (screen) |
| `return-done` | success | SUC-15 main, A1 | Option A: "Returned. R$ 114.00. The charge was asked for" (screen); it goes on to the payment by itself. Decided: PA-93, option A. Not decided: PA-99 |
| `return-done-b` | success | SUC-15 main | Option B: "Returned. R$ 114.00 to pay" (screen), "Pay now" (screen). Decided: PA-93, option A. Not decided: PA-99 |
| `return-not-active` | error | SUC-14 E3, SUC-15 E4 | "Rental is not active" (A), "See the rental" (screen) |
| `return-before-today` | error | SUC-15 E6 | 12 June: "Return date cannot be before today. Send today's date" (A) |
| `return-after-end` | error | SUC-15 E7 | 20 June: "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed" (A) |
| `return-no-answer` | error | SUC-15 A2, A4 | "No answer arrived. Try again: the motorcycle will not be returned twice" (screen) |
| `return-still-running` | loading | SUC-15 E8, E10 | "Your first request is still being processed. Trying again in a moment" (screen) |

### `payment`: payment, driver

All of it is planned (#69 and #70), but for what the platform does, which asks for the charge since #320 and receives its confirmation since #68, as [ADR 0012](../adr/0012-payment-events-and-live-updates.md) decides, and every state says "Simulated payment: no real money moves" (screen).

| State | Kind | Flow | What it shows |
|---|---|---|---|
| `payment-waiting` | loading | SUC-16 main | "Waiting for payment" (screen), "R$ 114.00" (screen) |
| `payment-confirmed` | success | SUC-16 main, SUC-18 main | "Payment confirmed" (screen), with no reload |
| `payment-reconnecting` | error | SUC-16 A1, SUC-18 A1 | "Live updates stopped. Reconnecting; the state will be read again" (screen) |
| `payment-late` | error | SUC-16 E1 | "The confirmation has not arrived. The rental stays waiting for payment" (screen). Decided: #66 |
| `payment-asking-b` | loading | SUC-16 main | Option B only: "Asking for the charge" (screen). Decided: PA-93, option A |
| `payment-not-asked-b` | error | SUC-16 main | Option B only: "We do not know if the charge was asked for" (screen), "Try again" (screen). Decided: PA-93, option A |

### Kinds a screen does not have

- No `empty` in `signin`, `new`, `signup`, `confirm`, `rental`, `return`, `payment`: nothing is listed there.
- No `success` in `new`, `signup`: it is `fleet-registered` and `photo-form`.

## Flows with no state

| Flow | Reason |
|---|---|
| SUC-01 A3, A4, E6; SUC-12 A2, A4; SUC-15 A3, A5 | The application solves it and the person sees nothing: it renews the token, repeats the request, always sends a key and takes a new one for a new attempt |
| SUC-02 A4, E1; SUC-09 A1 | The screen does not ask for one record that way |
| SUC-02 E2; SUC-10 E2, E4; SUC-12 E1, E2, E3, E11; SUC-13 E2; SUC-14 E2; SUC-15 E1, E3, E9; SUC-18 E1, E2 | Only a request that the screens do not make |
| SUC-03 A1, A2; SUC-08 A1 | Looks as the main flow. What category B cannot do is `confirm-category-b` |
| SUC-04 A2; SUC-13 A3 | The pager of `fleet-page-2` |
| SUC-09 A3 | The API answers the photo (#24), and no screen shows it back |
| SUC-16 E2 | The provider refuses the charge for good (#320). What the screen says of a refused payment is chosen in #70 |
| SUC-10 E6 | Two photos of one driver saved at the same moment. The sentence of the API says to repeat (#24) |

- Too many requests (429, section 3) can happen in any screen. Its sentence takes the place of the one of `fleet-error`, and it is not drawn.
- SUC-05, SUC-06, SUC-07 and SUC-17 have no screen in Milestone 2.
- SUC-19 (follow a request across the parts) is left out: it belongs to the operator, and what follows a rental is the dashboard of #41 with a script (#43, D279), which is no screen of the application.

## What was decided, and what is not

Two points have both options drawn, with a switch below the screen that says which one the owner chose on 2026-12-29. The walk follows the chosen one, and the other stays to be compared.

| Point | Chosen | Option A | Option B |
|---|---|---|---|
| PA-92, the identifier of the sign-up | B | `signup-form`, `signup-identifier-exists`: the driver types it, as the API asked before #29 | `signup-form-b`: the driver does not see it |
| PA-93, who asks for the charge | A | `return-done`: the platform, after it registers the return, built in #320 | `return-done-b`, `payment-asking-b`, `payment-not-asked-b`: the screen |

Decided on the same day: the real screens of Milestone 2 are in English (PA-98), the answer of a rental gains the model and the plate (planned in #36), and a photo in JPEG is accepted too (#24), both of PA-99. The days used of a registered return, the third item of PA-99, are open. Each point is in the [progress page](../milestone-2/roadmap-andamento.md).

What is not decided shows the simplest reading, and a note below the screen says where it is decided.

Where the browser keeps the tokens changes nothing on these screens: in the memory of the page, and in no storage (D236, #32). One sentence of the product is not drawn here: after a sign-out that the provider did not hear, the page also says that the session there may still be open. And who has an expired access while the provider does not answer is put out of the page: `signin-unavailable` then adds "You were signed out" and the same sentence (PA-119, #33).

## How it is checked

`node docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs` opens every state in a browser with no window and compares it with this page, with the system use cases and with the code. A state is changed in `states.js` and in its row here, together.
