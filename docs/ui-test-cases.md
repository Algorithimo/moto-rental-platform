# UI test cases

Version 1.15, 2027-01-02 (1.15 says that the live channel of the API exists and the screen does not listen to it yet, #69; 1.14 names the tests of step 1 of #70, which asks again every 5 s with no live channel; 1.13 names the file of the end-to-end test and says what one run does not show, #38; 1.12 names the component tests of the screen of the return and says that it shows the days used, #37; 1.11 names the component tests of the screens of the rental, #36; 1.10 says why SUC-19 has no screen, #43; 1.9 names the component tests of the screens of the driver and says when the size of a photo is refused, in UT-044, #35; 1.8 names the component tests of the screen of the notifications, #34; 1.7 says where the state of a payment is read, in UT-076, #68; 1.6 names the component tests of the screens of the fleet and says what UT-005 adds for who was put out, #33; 1.0 of #88; 1.1 takes the sentences of the API that #29 built; 1.2, the ones of the photo that #24 built; 1.3, the sentence of the API for a rental with no photo, in UT-066, #57; 1.4, no open point left on the screen of the return, #303; 1.5 says where the tests of the sign-in and of the menu are, #32). Written under the standing instruction; approved by the owner on 2026-12-30. Steps 24 and 25 of the method ([scope.md](scope.md)). Derived from the [prototype of the screens](prototype/README.md) and its [states](prototype/states.js), the [system use cases](system-use-cases.md), the [functional test cases](functional-test-cases.md) and the [test plan](test-plan.md); planned in [#88](milestone-2/088-ui-test-cases/plan.md). The component cases of #32 to #37 are automated, each row naming its file. The ones of #70 have their tests since step 1, in `payment.spec.ts`, `available.spec.ts`, `rental.spec.ts`, `return.spec.ts` and `notification-list.spec.ts` of `web/src/app`; their rows name no file while the issue is open. The end-to-end path is in `web/e2e` (#38, and #70 for the payment). The live channel does not exist (#69): where a case says that it drops, step 1 proves it with a question that has no answer.

## 1. How to read this page

There is one case for each of the 104 states of the prototype, and one for the menu of each role. A case says what a person does and what they see. What the API answers and stores is in the [functional test cases](functional-test-cases.md), named in the column "Data" and not repeated.

- **State:** its name in the prototype; `index.html#name` opens it.
- **Flow:** the label of the prototype's README, as in "SUC-12 E3". "section 3" is what any request can receive; the use case of the screen follows it.
- **Data:** what the test arranges. "FT-024" means: make the API answer as in that case. "(rule: FT-012)" means: the values are the ones said before it, of the prototype; the functional case proves the rule with other values. "no answer", "500" and "slow" mean a request that receives nothing, an error nobody expected, and one still running.
- **Steps:** what the person does. A state named in backticks is where they are before.
- **The person sees:** a sentence between double quotes is on the screen as drawn. Where the product will differ from the drawing, the row says how.
- **Test:**
  - `component (#n)`: the issue writes a component test of the screen, with the API replaced by the data of the row. When the issue is done, the file of the test comes after it, and the name of the test starts with the number of the case.
  - `end to end (#n)`: the state is on the path that runs in a browser against the whole stack (section 5). When the issue is done, the file of the test comes after it, and a comment of the step has the number of the case.
  - `not automated: …`: no test of the real screens, for the reason given.
- What is not decided says "decided in" and takes no side.

**The sign-in is said once, here.** Every case of a screen other than `signin` starts with a person signed in with the role of the screen.

## 2. Data the cases share

- The motorcycles, the drivers, rental R1 and the day, 10 June 2030: section 2 of the [functional test cases](functional-test-cases.md).
- `PQR2S34` is the motorcycle that the prototype registers: `MOTO-2024`, 2024, `Model A`. It is of the cutoff year, so a notification is stored for it.
- What the lists and the amounts show (the seven motorcycles, the two notifications, rental R0 and rental R2, the five plans): [states.js](prototype/states.js). A component test answers with those values; the rules behind them are proved by the functional cases.
- The lists of the prototype have 5 in a page, so that a second page exists. A component test answers with that size.
- The day is 14 June 2030 in `rental`, `return` and `payment`, and 21 June in `return-no-penalty`.

## 3. Cases by screen

### `signin`: sign in

`signin-provider` and `signin-refused` are pages of the identity provider, which the application does not draw.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-001 | `signin-start` | SUC-01 main | no session | open the application with no session | what the application is for, and one button, "Sign in" | component (#32), in `web/src/app/signin/sign-in.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-002 | `signin-provider` | SUC-01 main, A1 | FT-001, FT-002 | from `signin-start`, press "Sign in" | the page of the provider, where the account and its password are typed or an account is created; after it, the administrator is on the motorcycles and a new driver on the sign-up | end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-003 | `signin-refused` | SUC-01 E1 | FT-006 | in `signin-provider`, type a wrong password | the page of the provider says that it did not accept what was typed; the person stays there | not automated: the page is of the identity provider. FT-006 covers it only in part: no test types a wrong password in that page |
| UT-004 | `signin-loading` | SUC-01 main | slow | from `signin-provider`, finish the sign-in | "Signing you in", and the button cannot be pressed | component (#32), in `web/src/app/signin/sign-in.spec.ts` |
| UT-005 | `signin-unavailable` | SUC-01 E5 | FT-010 | from `signin-start`, press "Sign in" with the provider stopped | "Sign-in is unavailable now. Try again later" and "Try again". A request that reaches the API with no key read is answered 500 (#28, D202, FT-010). Who was put out of the page because the renewal of an expired token got no answer also reads that they were signed out and that the session at the provider may still be open (PA-119, #33) | component (#32), in `web/src/app/signin/sign-in.spec.ts` |
| UT-006 | `signin-ended` | SUC-01 E2 | FT-007 | with a session that cannot be renewed, do anything that asks the API | "Your session ended. Sign in again" and "Sign in" | component (#32), in `web/src/app/signin/sign-in.spec.ts` |
| UT-007 | `signin-forbidden` | SUC-01 E3, E4 | FT-008, FT-009 | open a page of the other role; and, as an administrator whose role was taken away, register a motorcycle more than 30 seconds after the token ends (#28, FT-009) | "Your account may not open this page" and "Sign in with another account"; nothing of that page | component (#32), in `web/src/app/signin/sign-in.spec.ts` |
| UT-008 | `signin-signed-out` | SUC-01 A2 | FT-003 | press "Sign out" in any screen | "You signed out" and "Sign in again"; nothing of the role | component (#32), in `web/src/app/signin/sign-in.spec.ts` |

### `fleet`: motorcycles, administrator

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-009 | `fleet-loading` | SUC-02 main | slow | open the motorcycles | "Loading the motorcycles" | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-010 | `fleet-list` | SUC-02 main | the seven motorcycles of the prototype (rule: FT-012) | from `signin-loading`, wait for the list | plate, identifier, year and model, in the order of the plates; "Page 1 of 2, 7 motorcycles"; "Register a motorcycle" | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-011 | `fleet-page-2` | SUC-02 A3 | the second page of the prototype (rule: FT-015) | from `fleet-list`, press "Next" | the last two, "Page 2 of 2, 7 motorcycles"; "Previous" goes back and "Next" cannot be pressed | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-012 | `fleet-filtered` | SUC-02 A1 | only `ABC1D23` has `abc` (rule: FT-013) | search `abc` | only `ABC1D23`, "1 motorcycle" and "Clear the search" | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-013 | `fleet-empty` | SUC-02 A2 | no motorcycle stored: an empty list (rule: FT-014) | open the motorcycles | "No motorcycle registered yet" | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-014 | `fleet-no-match` | SUC-02 A2 | no plate has it: an empty list (rule: FT-014) | search `zzz` | "No plate has “zzz”" and "Clear the search", which brings the whole list | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-015 | `fleet-error` | section 3, SUC-02 | 500 | open the motorcycles | "An error occurred while processing your request" and "Try again", which reads the list again | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts` |
| UT-016 | `fleet-registered` | SUC-03 main | `PQR2S34`, of the cutoff year, is registered (rule: FT-022) | from `new-loading`, wait for the answer | "Motorcycle PQR2S34 registered", its row marked in the list, "Page 2 of 2, 8 motorcycles", and "See the notifications" | component (#33), in `web/src/app/motorcycles/motorcycle-list.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |

### `new`: register a motorcycle, administrator

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-017 | `new-form` | SUC-03 main | none | from `fleet-list`, press "Register a motorcycle" | identifier, year, model and plate, "ABC1234 or ABC1D23; kept in capitals", "Register" and "Cancel", which goes back to the list | component (#33), in `web/src/app/motorcycles/motorcycle-form.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-018 | `new-loading` | SUC-03 main | slow | from `new-form`, fill the form and press "Register" | "Registering"; the fields and the button are closed | component (#33), in `web/src/app/motorcycles/motorcycle-form.spec.ts` |
| UT-019 | `new-fields` | SUC-03 E1 | the four mistakes (rule: FT-023) | send the form with no identifier, year 2032, no model and plate `PQR-234` | under each field: "Identifier is required", "Year must be between 1900 and 2031", "Model is required", "Plate must be in format ABC1234 or ABC1D23"; "Nothing was registered"; what was typed stays | component (#33), in `web/src/app/motorcycles/motorcycle-form.spec.ts` |
| UT-020 | `new-plate-exists` | SUC-03 E2 | FT-024 | register a plate that exists | "Plate already exists", with the form as typed | component (#33), in `web/src/app/motorcycles/motorcycle-form.spec.ts` |
| UT-021 | `new-no-answer` | section 3, SUC-03 | no answer | press "Register" and receive nothing | "No answer arrived. The motorcycle may have been registered: look for its plate before sending again." and "Open the list" | component (#33), in `web/src/app/motorcycles/motorcycle-form.spec.ts` |

### `notifications`: notifications, administrator

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-022 | `notifications-loading` | SUC-04 main | slow | open the notifications | "Loading the notifications" | component (#34), in `web/src/app/notifications/notification-list.spec.ts` |
| UT-023 | `notifications-list` | SUC-04 main | the two notifications of the prototype (rule: FT-025) | from `fleet-registered`, press "See the notifications" | when it was stored, plate, identifier, model and year, newest first. On the end-to-end path, the row of the motorcycle registered before: it is stored later (FT-022), so in #38 the list is read again until it is there, as #34 asks it to appear after a refresh | component (#34), in `web/src/app/notifications/notification-list.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-024 | `notifications-new` | SUC-04 A3, SUC-18 main, SUC-03 A3 | the notification of `PQR2S34` arrives (rule: FT-028, FT-115) | stay on `notifications-list` while the notification of `MOTO-2024` is stored | "1 new notification" and the new row on top, with no reload | component (#70) |
| UT-025 | `notifications-empty` | SUC-04 A1 | FT-026 | open the notifications | "No notification yet. One is stored when a motorcycle of 2024 is registered" and "Register a motorcycle" | component (#34), in `web/src/app/notifications/notification-list.spec.ts` |
| UT-026 | `notifications-reconnecting` | SUC-18 A1 | the live channel drops; no functional case is of this list (rule of reading again: FT-116) | stay on the notifications | the list stays, with "Live updates stopped. Reconnecting"; after it connects, the list is read again | component (#70) |
| UT-027 | `notifications-error` | section 3, SUC-04 | 500 | open the notifications | "An error occurred while processing your request" and "Try again" | component (#34), in `web/src/app/notifications/notification-list.spec.ts` |

### `signup`: sign up as a driver, driver

Decided: PA-92, option B. The driver neither types nor sees an identifier; the platform makes the code itself (#29). Only `signup-form-b` was drawn without it: in the other states the expected screen is the one of `signup-form-b` with what the row says.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-028 | `signup-form` | SUC-08 main, A2 | none | open the sign-up | the form with a field "Identifier". PA-92, option A, not chosen: the real screen has no such field | not automated: drawn for the option that was not chosen; UT-029 is the form |
| UT-029 | `signup-form-b` | SUC-08 main | none; punctuation: FT-031 | from `signin-loading`, as a new driver, wait | "Full name", "Company number (CNPJ)", "Birth date", "Licence number (CNH)", "Licence category", "Only A or AB can rent", "Sign up", and no identifier; a number typed with punctuation is accepted (FT-031) | component (#35), in `web/src/app/registration/sign-up-form.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-030 | `signup-loading` | SUC-08 main | slow; PA-92 | from `signup-form-b`, fill the form and press "Sign up" | "Signing you up"; the form and the button are closed | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |
| UT-031 | `signup-fields` | SUC-08 E1 | the five mistakes (rule: FT-032); PA-92 | send an empty name and category, a company number that is not valid, an age under 18 and a licence of 6 digits | under each of the five fields: "Name is required", "CNPJ is not valid", "Driver must be at least 18 years old", "CNH must have 11 digits", "CNH type is required: A, B or AB"; "Nothing was stored" | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |
| UT-032 | `signup-cnpj-exists` | SUC-08 E2 | FT-033; PA-92 | sign up with a company number that is registered | "CNPJ already exists", with the form as typed | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |
| UT-033 | `signup-cnh-exists` | SUC-08 E3 | FT-034; PA-92 | sign up with a licence number that is registered | "CNH already exists", with the form as typed | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |
| UT-034 | `signup-identifier-exists` | SUC-08 E4 | FT-035; PA-92 | none on the real screen | "Identifier already exists". It exists only if the driver types the identifier | not automated: a refusal of the option that was not chosen; the API ignores an identifier that is sent (FT-035) |
| UT-035 | `signup-already` | SUC-08 E5 | FT-036 | open the sign-up, being registered | "You are already registered as a driver" and "Open my registration" | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |
| UT-036 | `signup-no-answer` | section 3, SUC-08 | no answer; PA-92 | from `signup-form-b`, press "Sign up" and receive nothing | "No answer arrived. You may be registered already: open My registration before sending again." and "My registration" | component (#35), in `web/src/app/registration/sign-up-form.spec.ts` |

### `photo`: licence photo, driver

The photo is a PNG, a BMP or a JPEG (PA-99, #24).

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-037 | `photo-form` | SUC-08 main, SUC-10 main | FT-029 | from `signup-loading`, wait for the answer | "You are registered. Send the photo of your licence: without it you cannot rent", "Choose the photo" and the formats with the size of 5 MB | component (#35), in `web/src/app/registration/licence-photo.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-038 | `photo-chosen` | SUC-10 main | a PNG of 1.2 MB | from `photo-form`, press "Choose the photo" and pick the file | its name and size, "Send" and "Choose another" | component (#35), in `web/src/app/registration/licence-photo.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-039 | `photo-loading` | SUC-10 main | slow | from `photo-chosen`, press "Send" | "Sending the photo", with its progress (#35 asks it, the drawing has none); the button is closed | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |
| UT-040 | `photo-done` | SUC-10 main | FT-041 | from `photo-loading`, wait for the answer | "Photo received", "Choose a motorcycle" and "See my registration" | component (#35), in `web/src/app/registration/licence-photo.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-041 | `photo-replace` | SUC-10 A1 | FT-042 | from `registration-view`, press "Send another photo" | "We have a photo. A new one takes its place" and "Choose the photo"; no photo is shown back | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |
| UT-042 | `photo-no-file` | SUC-10 E1 | the answer of FT-043 | from `photo-chosen`, press "Send" with the API answering as in FT-043 | "File is required". The screen does not allow a send with no file, because "Send" is there only with a file chosen, as in `photo-chosen`: the case proves only that the refusal of the API is shown if it comes | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |
| UT-043 | `photo-format` | SUC-10 E5 | FT-047 | choose a file that is not PNG, BMP or JPEG | "Invalid image format. Only PNG, BMP and JPEG are allowed", before anything is sent (#35), and "Choose another" | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |
| UT-044 | `photo-too-large` | SUC-10 E3 | FT-045 | choose a photo of more than 5 MB and send it | "The photo is larger than 5 MB", told when the file is chosen and before anything is sent (#35, D268), and "Choose another" | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |
| UT-045 | `photo-error` | section 3, SUC-10 | no answer | press "Send" and receive nothing | "No answer arrived. Send the photo again: it takes the place of the one before" and "Send again", with the same file | component (#35), in `web/src/app/registration/licence-photo.spec.ts` |

### `registration`: my registration, driver

Decided: PA-92, option B: no line of an identifier, which the drawing still has.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-046 | `registration-loading` | SUC-09 main | slow | from `photo-done`, press "See my registration" | "Loading your registration" | component (#35), in `web/src/app/registration/registration.spec.ts` |
| UT-047 | `registration-view` | SUC-09 main | FT-037; PA-92 | from `registration-loading`, wait | name, company number, birth date, licence number and category, "Licence photo: received", "Choose a motorcycle", "Send another photo"; no identifier | component (#35), in `web/src/app/registration/registration.spec.ts` |
| UT-048 | `registration-no-photo` | SUC-09 A2 | FT-039; PA-92 | open My registration with no photo sent | the data, "Licence photo: not sent" and "Send the photo"; no identifier | component (#35), in `web/src/app/registration/registration.spec.ts` |
| UT-049 | `registration-none` | SUC-09 E1 | FT-040 | open My registration, not registered | "You are not registered as a driver yet" and "Sign up" | component (#35), in `web/src/app/registration/registration.spec.ts` |
| UT-050 | `registration-error` | section 3, SUC-09 | 500 | open My registration | "An error occurred while processing your request" and "Try again" | component (#35), in `web/src/app/registration/registration.spec.ts` |

### `available`: rent, step 1, driver

Decided: #28 (D198). The plans are public and the motorcycles ask for a sign-in.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-051 | `available-loading` | SUC-11 main | slow | from `registration-view`, press "Choose a motorcycle" | "Loading motorcycles and plans" | component (#36), in `web/src/app/rental/available.spec.ts` |
| UT-052 | `available-list` | SUC-11 main | the free motorcycles of the prototype (rule: FT-049, FT-053); decided: #36 | from `available-loading`, wait | "The rental starts tomorrow, 11 June 2030", the five plans with their prices and 7 days chosen, the free motorcycles with "Choose", "Page 1 of 2, 6 motorcycles". Where the start comes from is decided in #36 | component (#36), in `web/src/app/rental/available.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-053 | `available-page-2` | SUC-11 A2 | the second page of the prototype (rule: FT-051); decided: #36 | from `available-list`, press "Next" | `MNO5P67`, "Page 2 of 2, 6 motorcycles" | component (#36), in `web/src/app/rental/available.spec.ts` |
| UT-054 | `available-empty` | SUC-11 A1 | FT-050; decided: #36 | open Rent with no free motorcycle | "No motorcycle is free now", "Look again", and the plans | component (#36), in `web/src/app/rental/available.spec.ts` |
| UT-055 | `available-changed` | SUC-11 A3, SUC-18 main | `DEF4G56` is rented (rule: FT-052, FT-115); decided: #36 | stay on `available-list` while another driver rents `DEF4G56` | "DEF4G56 was just rented and left the list" and "Page 1 of 1, 5 motorcycles", with no reload | component (#70) |
| UT-056 | `available-reconnecting` | SUC-18 A1 | the live channel drops (rule: FT-116); decided: #36 | stay on the list | the list stays, with "Live updates stopped. Reconnecting"; after it connects, the list is read again | component (#70) |
| UT-057 | `available-error` | section 3, SUC-11 | 500 | open Rent | "An error occurred while processing your request" and "Try again" | component (#36), in `web/src/app/rental/available.spec.ts` |

### `confirm`: rent, step 2, driver

A refusal keeps the motorcycle, the plan, the dates and the total on the screen.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-058 | `confirm-form` | SUC-12 main, SUC-11 A4 | FT-053; decided: #36 | from `available-list`, choose `ABC1D23` with 7 days | the motorcycle, the plan, 11 to 18 June 2030, "R$ 30.00" a day, "R$ 210.00", "Confirm the rental", "Change plan or motorcycle" | component (#36), in `web/src/app/rental/confirm.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-059 | `confirm-loading` | SUC-12 main | slow | from `confirm-form`, press "Confirm the rental" | "Renting"; the button is closed | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-060 | `confirm-done` | SUC-12 main | FT-054 | from `confirm-loading`, wait for the answer | "Rented. It starts tomorrow, 11 June 2030", the rental and "See my rentals" | component (#36), in `web/src/app/rental/confirm.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-061 | `confirm-category-b` | SUC-12 E4 | FT-062 | confirm with a licence of category B | "Driver cannot rent. Only drivers with CNH type A or AB are allowed" and "See my registration" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-062 | `confirm-has-rental` | SUC-12 E5 | FT-063 | confirm with an active rental | "Driver already has an active rental" and "See my rentals" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-063 | `confirm-motorcycle-gone` | SUC-12 E6 | FT-064 | confirm a motorcycle that was removed | "Motorcycle not found" and "Choose another motorcycle" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-064 | `confirm-motorcycle-taken` | SUC-12 E7 | FT-065 | confirm a motorcycle that was just rented | "Motorcycle is not available", "Nothing was charged" and "Choose another motorcycle" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-065 | `confirm-busy` | SUC-12 E8 | FT-066 | confirm while another request holds the motorcycle | "The motorcycle was changed or deleted by another request. Read it again and repeat the operation", "Try again" and "Choose another motorcycle" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-066 | `confirm-no-photo` | SUC-12 E9 | FT-067; decided: #57 | confirm with no photo sent | "The photo of your driving licence was not received. Send it before renting" and "Send the photo". The screen knows this refusal by `cnhImageReceived` of the registration, not by comparing sentences | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-067 | `confirm-not-registered` | SUC-12 E13 | FT-071 | confirm, not registered | "Register as a driver before renting" and "Sign up" | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-068 | `confirm-no-answer` | SUC-12 A1, A3 | no answer, then FT-055; with a 500, FT-057 | from `confirm-form`, press "Confirm the rental", receive nothing, press "Try again" | when nothing arrived: "No answer arrived. Try again: you will not rent twice", and after trying again, one rental. On a 500, the error of the API is shown and what was chosen stays (PA-102; not drawn in the prototype); that trying again after it does not rent twice is in FT-057 | component (#36), in `web/src/app/rental/confirm.spec.ts` |
| UT-069 | `confirm-still-running` | SUC-12 E10, E12 | FT-068, FT-070 | try again while the first request runs | "Your first request is still being processed. Trying again in a moment", and then with nothing pressed: in E10, the answer of the first request, as `confirm-done`; in E12, after 60 seconds, the refusal "Driver already has an active rental", as `confirm-has-rental` (FT-070) | component (#36), in `web/src/app/rental/confirm.spec.ts` |

### `rentals`: my rentals, driver

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-070 | `rentals-loading` | SUC-13 main | slow | from `confirm-done`, press "See my rentals" | "Loading your rentals" | component (#36), in `web/src/app/rental/rentals.spec.ts` |
| UT-071 | `rentals-list` | SUC-13 main | R0 and R1 of the prototype (rule: FT-072); decided: #36 | from `rentals-loading`, wait | a card for R1, "Active", and one for R0, "Completed" with "R$ 210.00" charged; model and plate on each (PA-99, #36); "Open this rental" | component (#36), in `web/src/app/rental/rentals.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-072 | `rentals-empty` | SUC-13 A2 | FT-074 | open My rentals with none | "You have no rental yet" and "Choose a motorcycle" | component (#36), in `web/src/app/rental/rentals.spec.ts` |
| UT-073 | `rentals-error` | section 3, SUC-13 | 500 | open My rentals | "An error occurred while processing your request" and "Try again" | component (#36), in `web/src/app/rental/rentals.spec.ts` |

### `rental`: one rental, driver

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-074 | `rental-loading` | SUC-13 A1 | slow | from `rentals-list`, press "Open this rental" | "Loading the rental" | component (#36), in `web/src/app/rental/rental.spec.ts` |
| UT-075 | `rental-active` | SUC-13 A1 | R1, active (rule: FT-073); decided: #36 | from `rental-loading`, wait | model and plate, "Active", plan, start and expected end, "R$ 30.00" a day, "R$ 210.00", "Return this motorcycle" | component (#36), in `web/src/app/rental/rental.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-076 | `rental-completed` | SUC-13 A1 | the answer for a return on 14 June, paid (rule: FT-073, FT-105); decided: #36, D255 | open R1 after it was returned and paid | since #37: "Completed", the day of the return, penalty "R$ 24.00", extra days "R$ 0.00", charged "R$ 114.00". #70 adds "Payment confirmed", read in `paymentStatus` of the rental | component (#37), in `web/src/app/rental/rental.spec.ts`; component (#70) |
| UT-077 | `rental-not-found` | SUC-13 E1 | FT-076 | open the address of a rental that does not exist | "Rental not found" and "See my rentals" | component (#36), in `web/src/app/rental/rental.spec.ts` |
| UT-078 | `rental-error` | section 3, SUC-13 | 500 | open a rental | "An error occurred while processing your request" and "Try again" | component (#36), in `web/src/app/rental/rental.spec.ts` |

### `return`: return, driver

The screen says from which days a return can be made: "You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate".

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-079 | `return-form` | SUC-14 main | R1, today 14 June | from `rental-active`, press "Return this motorcycle" | R1, a date and "See the amount" | component (#37), in `web/src/app/rental/return.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-080 | `return-simulating` | SUC-14 main | slow | from `return-form`, press "See the amount" | "Calculating" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-081 | `return-early` | SUC-14 main, A1 | the answer for 14 June (rule: FT-079) | from `return-simulating`, wait | 3 days used, "R$ 90.00", penalty "R$ 24.00", extra "R$ 0.00", final "R$ 114.00", "Early return detected. A penalty of R$ 24.00 will be applied.", "Return this motorcycle" | component (#37), in `web/src/app/rental/return.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-082 | `return-on-day` | SUC-14 A3 | FT-081 | ask the amount for 18 June | 7 days used, "R$ 210.00", penalty and extra "R$ 0.00", "Return on expected date. No additional charges." | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-083 | `return-late` | SUC-14 A4 | FT-082 | ask the amount for 20 June | 9 days used, "R$ 210.00", extra "R$ 100.00", final "R$ 310.00", "Late return detected. An additional fee of R$ 100.00 will be applied." | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-084 | `return-start-day` | SUC-14 A5 | the answer for 11 June (rule: FT-083) | ask the amount for 11 June | 1 day used, "R$ 30.00", penalty "R$ 36.00", final "R$ 66.00", "Early return detected. A penalty of R$ 36.00 will be applied." | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-085 | `return-no-penalty` | SUC-14 A2 | R2, of 30 days (rule: FT-080) | ask the amount of R2 for 21 June | 10 days used, "R$ 220.00", penalty "R$ 0.00", "Early return detected. No penalty will be applied; the days used are charged." | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-086 | `return-no-date` | SUC-14 E1, SUC-15 E2 | FT-084, FT-096 | press "See the amount" with no date | "Return date is required" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-087 | `return-before-start` | SUC-14 E4, SUC-15 E5 | FT-087, FT-099 | ask for 10 June | "Return date cannot be before the rental start date" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-088 | `return-too-far` | SUC-14 E5 | a date too far ahead is refused (rule: FT-088) | ask for 31 December 9999 | "Return date is too far in the future" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-089 | `return-error` | section 3, SUC-14 | 500 | from `return-form`, press "See the amount" | "An error occurred while processing your request", "Nothing was stored" and "Try again" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-090 | `return-confirm` | SUC-15 main | none | from `return-early`, press "Return this motorcycle" | "Return on 14 June 2030 for R$ 114.00? It cannot be undone", "Confirm the return" and "Go back", which returns to the amount with nothing stored | component (#37), in `web/src/app/rental/return.spec.ts`; end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-091 | `return-loading` | SUC-15 main | slow | from `return-confirm`, press "Confirm the return" | "Registering the return"; the button is closed | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-092 | `return-done` | SUC-15 main, A1 | the answer for 14 June (rule: FT-089); PA-93; not decided: PA-99 | from `return-loading`, wait for the answer | since #37: "Returned. R$ 114.00" and the amounts, with the days used of the simulation (D300). #70 adds, with #320 built, "The charge was asked for" and going on to the payment by itself | component (#37), in `web/src/app/rental/return.spec.ts`; component (#70); end to end (#38), in `web/e2e/happy-path.spec.ts` |
| UT-093 | `return-done-b` | SUC-15 main | PA-93; not decided: PA-99 | none on the real screen | "Returned. R$ 114.00 to pay" and "Pay now". The platform asks for the charge, not the screen | not automated: drawn for the option that was not chosen; UT-092 is the screen |
| UT-094 | `return-not-active` | SUC-14 E3, SUC-15 E4 | FT-086, FT-098 | return a rental that is completed | "Rental is not active", "It was already returned." and "See the rental" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-095 | `return-before-today` | SUC-15 E6 | a date before today is refused (rule: FT-100) | confirm a date before today | "Return date cannot be before today. Send today's date" and "Choose the date again" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-096 | `return-after-end` | SUC-15 E7 | a date after the expected end is refused (rule: FT-101) | confirm a date after the expected end | "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed" and "Choose the date again" | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-097 | `return-no-answer` | SUC-15 A2, A4 | no answer, then FT-091; with a 500, FT-093 | press "Confirm the return", receive nothing, press "Try again" | when nothing arrived: "No answer arrived. Try again: the motorcycle will not be returned twice", and after trying again, the return is done once. On a 500, the error of the API is shown and what was typed stays (PA-102; not drawn in the prototype); that trying again after it does not return twice is in FT-093 | component (#37), in `web/src/app/rental/return.spec.ts` |
| UT-098 | `return-still-running` | SUC-15 E8, E10 | FT-102, FT-104 | try again while the first request runs | "Your first request is still being processed. Trying again in a moment", and then with nothing pressed: in E8, the answer of the first request, as `return-done`; in E10, after 60 seconds, the refusal "Rental is not active", as `return-not-active` (FT-104) | component (#37), in `web/src/app/rental/return.spec.ts` |

### `payment`: payment, driver

The screen exists since step 1 of #70 and reads the rental again every 5 s; it does not listen to the live channel yet (step 2). The charge (#320), its confirmation (#68) and the live channel of the API (#69) are built, as [ADR 0012](adr/0012-payment-events-and-live-updates.md) decides. Each state that stays says "Simulated payment: no real money moves".

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-099 | `payment-waiting` | SUC-16 main | R1 waits for payment, of the amount of 14 June (rule: FT-105) | from `return-done`, wait | "Waiting for payment", "R$ 114.00", "Simulated payment: no real money moves" | component (#70); end to end (#70) |
| UT-100 | `payment-confirmed` | SUC-16 main, SUC-18 main | the provider confirms (rule: FT-105, FT-108) | stay on `payment-waiting` until the provider confirms | "Payment confirmed" with no reload, and "See the rental" | component (#70); end to end (#70) |
| UT-101 | `payment-reconnecting` | SUC-16 A1, SUC-18 A1 | FT-106 | the live channel drops while waiting | "Live updates stopped. Reconnecting; the state will be read again"; after it connects, the state of now | component (#70) |
| UT-102 | `payment-late` | SUC-16 E1 | FT-107; decided: #66 | wait with no confirmation | "The confirmation has not arrived. The rental stays waiting for payment"; the rental stays waiting, and the charge is asked for again each hour | component (#70) |
| UT-103 | `payment-asking-b` | SUC-16 main | PA-93 | none on the real screen | "Asking for the charge". The platform asks, not the screen | not automated: drawn for the option that was not chosen |
| UT-104 | `payment-not-asked-b` | SUC-16 main | PA-93 | none on the real screen | "We do not know if the charge was asked for" and "Try again" | not automated: drawn for the option that was not chosen |

## 4. The menu

The links that no state leads to.

| Case | State | Flow | Data | Steps | The person sees | Test |
|---|---|---|---|---|---|---|
| UT-105 | menu, administrator | SUC-01 main | FT-001 | sign in as administrator and press each link | "Admin One", "Motorcycles" and "Notifications", each to the address of its screen (the screens are of #33 and #34), the open one marked, "Sign out"; no link of the driver | component (#32), in `web/src/app/shell/shell.spec.ts` |
| UT-106 | menu, driver | SUC-01 main | an account of a driver (role: FT-002) | sign in as driver and press each link | "Driver One", "Rent", "My rentals", "My registration", each to the address of its screen (the screen of the registration exists since #35; the others since #36), the open one marked, "Sign out"; no link of the administrator | component (#32), in `web/src/app/shell/shell.spec.ts` |

## 5. The end-to-end path

One browser engine (D204), against the local Compose stack. The cases, in the order of the path:

| Step | Issue | Cases |
|---|---|---|
| The administrator signs in and registers a motorcycle | #38 | UT-001, UT-002, UT-010, UT-017, UT-016 |
| The administrator sees the notification | #38 | UT-023 |
| A new driver signs up and sends the photo | #38 | UT-001, UT-002, UT-029, UT-037, UT-038, UT-040 |
| The driver rents | #38 | UT-052, UT-058, UT-060 |
| The driver returns | #38 | UT-071, UT-075, UT-079, UT-081, UT-090, UT-092 |
| The payment is confirmed with no reload | #70 | UT-099, UT-100 |

Since #38 the pipeline runs the path (`web/e2e/happy-path.spec.ts`), with the data that one run makes and not with the ones written in each case; what that leaves to the tests of a lower level is in the [plan of #38](milestone-2/038-end-to-end-test/plan.md) (PA-160). The loading states pass on the way and are not asserted here. A rental starts on the next day, so the path cannot return with the date of today (FT-099): it returns with the start date or a later one, and that return charges the amount of the declared day (D245).

## 6. What is not covered

| Gap | Reason |
|---|---|
| Accessibility | No case asks for it. The script of the prototype checks contrast, labels, keyboard and focus of the drawing, not of the real screens |
| Other browsers and screen sizes | The end-to-end test runs in one engine (D204); no case is repeated on a phone or a tablet |
| Visual regression | Out of #38. No case compares images |
| Too many requests (429) | It can happen in any screen and is not drawn: its sentence takes the place of the one of an `error` state |
| An error nobody expected (500) on what writes | `new`, `signup`, `photo` and `confirm` and the confirmation of a return draw no such state; only "no answer". What is seen is decided: the error of the API, and what was typed stays (PA-102, by the owner on 2026-12-30). UT-068 and UT-097 ask it; done for `new`, in `web/src/app/motorcycles/motorcycle-form.spec.ts` (#33), for `signup` and `photo`, in `web/src/app/registration` (#35), and for `confirm`, in `web/src/app/rental/confirm.spec.ts` (#36); and for the return, in `web/src/app/rental/return.spec.ts` (#37) |
| A reading that gets no answer | The states of a list or of one record that could not be read are of the 500 |
| A late return that was registered, and the return button on a day other than 14 June | Not drawn: the README of the prototype says that a late one looks as `return-done`, with the extra days |
| The pages of the notifications (SUC-04 A2) and of the rentals (SUC-13 A3) | The person sees them, and no state draws them: the README of the prototype says that the pager is the one of `fleet-page-2`. #34 asks paging |
| SUC-10 E6, the photo refused because the driver changed meanwhile | The person would see it, with the sentence of the API, when two photos of one driver are saved at the same moment (#24). It is not drawn |
| The second refusal of SUC-10 E3, "The request body is too large" | Only the sentence of the photo is drawn (UT-044) |
| The wrong password in the page of the identity provider | The page is not of the application, and FT-006 sends the password from a script (UT-003) |
| SUC-03 A1, A2 and SUC-08 A1 | They look as the main flow, and have no case of their own |
| SUC-01 A3, A4, E6; SUC-12 A2, A4; SUC-15 A3, A5; SUC-02 A4, E1; SUC-09 A1 and the flows of requests the screens do not make | The person sees nothing, or the screen never asks: the table "Flows with no state" of the README of the prototype |
| SUC-05, SUC-06, SUC-07 and SUC-17 | No screen in Milestone 2 |
| SUC-19, follow a request across the parts | The dashboard of #41 is not a screen of the application, and what follows a rental is that dashboard and a script (#43, D279) |
| Time on the screens | No requirement states one |
| Portuguese | The screens of Milestone 2 are in English (PA-98) |

The text of #32 asks tests of the guards and of the interceptor, that of #34 of the list and the empty state, and no issue names the list of rentals: the cases above asked for more than the issues did. Since 2026-12-30 each of these issues names its cases (PA-101).

## 7. Traceability

| Screen of the prototype | Cases |
|---|---|
| `signin` | UT-001 to UT-008 |
| `fleet` | UT-009 to UT-016 |
| `new` | UT-017 to UT-021 |
| `notifications` | UT-022 to UT-027 |
| `signup` | UT-028 to UT-036 |
| `photo` | UT-037 to UT-045 |
| `registration` | UT-046 to UT-050 |
| `available` | UT-051 to UT-057 |
| `confirm` | UT-058 to UT-069 |
| `rentals` | UT-070 to UT-073 |
| `rental` | UT-074 to UT-078 |
| `return` | UT-079 to UT-098 |
| `payment` | UT-099 to UT-104 |
| the menu | UT-105, UT-106 |

| System use case | Cases |
|---|---|
| SUC-01 | UT-001 to UT-008, UT-105, UT-106 |
| SUC-02 | UT-009 to UT-015 |
| SUC-03 | UT-016 to UT-021, UT-024 |
| SUC-04 | UT-022 to UT-025, UT-027 |
| SUC-08 | UT-028 to UT-037 |
| SUC-09 | UT-046 to UT-050 |
| SUC-10 | UT-037 to UT-045 |
| SUC-11 | UT-051 to UT-055, UT-057, UT-058 |
| SUC-12 | UT-058 to UT-069 |
| SUC-13 | UT-070 to UT-078 |
| SUC-14 | UT-079 to UT-089, UT-094 |
| SUC-15 | UT-086, UT-087, UT-090 to UT-098 |
| SUC-16 | UT-099 to UT-104 |
| SUC-18 | UT-024, UT-026, UT-055, UT-056, UT-100, UT-101 |

| Issue | Component tests | End to end |
|---|---|---|
| #32 | UT-001, UT-004 to UT-008, UT-105, UT-106 | none |
| #33 | UT-009 to UT-021 | none |
| #34 | UT-022, UT-023, UT-025, UT-027 | none |
| #35 | UT-029 to UT-033, UT-035 to UT-050 | none |
| #36 | UT-051 to UT-054, UT-057 to UT-075, UT-077, UT-078 | none |
| #37 | UT-076, UT-079 to UT-092, UT-094 to UT-098 | none |
| #38 | none | UT-001, UT-002, UT-010, UT-016, UT-017, UT-023, UT-029, UT-037, UT-038, UT-040, UT-052, UT-058, UT-060, UT-071, UT-075, UT-079, UT-081, UT-090, UT-092 |
| #70 | UT-024, UT-026, UT-055, UT-056, UT-076, UT-092, UT-099 to UT-102 | UT-099, UT-100 |
| not automated | UT-003, UT-028, UT-034, UT-093, UT-103, UT-104 | |

Counts by identifier: UT 106

Counts: cases: 106; screens: 13; states: 104; menu: 2; component: 99; end to end: 21; not automated: 6.
