# System use cases

Version 1.19, 2027-01-02 (1.19 says that the live channel of the API exists and the screens do not connect to it yet, SUC-16 to SUC-18, #69; 1.18 says that the screens of SUC-16 and SUC-18 exist and ask again every 5 s, with no live channel, #70; 1.17 says that the screen of the return exists, SUC-14 and SUC-15, #37; 1.16 says that the screens of the rental exist, SUC-11 to SUC-13, and how the dates are known before renting, #36; 1.15 says how SUC-19 is done, #43; 1.14 says what of SUC-19 exists since #42; 1.13 says that the screens of the sign-up, of the photo and of the registration exist, SUC-08 to SUC-10, #35; 1.12 says what of SUC-19 exists since #41; 1.11 says that the screen of the notifications exists, SUC-04, #34; 1.10 says that the confirmation of a payment is received and that a rental tells its payment, in SUC-16 and SUC-17, with an event of another amount as SUC-17 E4, #68; 1.9 says that the screens of the fleet exist, SUC-02 and SUC-03, #33; 1.8 says that the platform asks for the charge after a return, in SUC-15 to SUC-17, with the refusal for good as SUC-16 E2, #320; 1.7 says that the front end signs people in, SUC-01, #32; 1.1 says what the API asks of who calls, #28; 1.2, that a driver reaches only what is theirs, #29; 1.3, that the screens of SUC-18 also read the state from time to time, #66, and that the payment simulator exists, #67; 1.4, that the photo is checked by its content, takes the place of the one before and is read back, #24; 1.5, that the licence photo is asked before a rental, in SUC-09 and SUC-12, #57; 1.6, that the driver confirms their own return, in SUC-15, #303), checked against the code at commit `85f9852` (#85) and, for the sign-in and what belongs to a driver, with #28 and #29, with the local identity provider of #27. Written under the standing instruction; approved by the owner on 2026-12-30. Steps 18 and 19 of the method ([scope.md](scope.md)). Derived from the [business use cases](business-use-cases.md), the [requirements](requirements-specification.md), the [business rules](process.md), the [architecture overview](architecture.md), the [decision records](adr/README.md) and the code.

## 1. How to read this page

A use case here says how the platform, **as Milestone 2 leaves it**, answers each step of an actor.

- A step or an answer that the code does not have yet says "planned (#n)", with the issue that builds it. Everything else exists today.
- A step that depends on a choice nobody made yet says "decided in #n" and takes no side. These are gathered in section 9.
- In a card, `A1`, `A2`... are the alternative flows and `E1`, `E2`... the exceptions, so that a test case can point to one of them, as in "SUC-12 E3".
- A sentence between double quotes in a flow or in an exception is what the API answers today. "…" stands for a value.
- What any request can receive is in section 3 and is not repeated in the cards.
- The endpoints are described in [architecture.md](architecture.md) and the rules (BR-) in [process.md](process.md). They are only named here.
- No field, button or position of a screen is described: that is the prototype (#87).

## 2. Overview

15 are detailed: the ones that the screens of Milestone 2, the payment and the live updates need. The other 4 are in section 8 with the reason.

| # | Name | Actor | Business use case | Screen | Detailed |
|---|---|---|---|---|---|
| SUC-01 | Sign in | Administrator, Driver | UC-13 | exists (#32) | yes |
| SUC-02 | Consult the fleet | Administrator | UC-02 | exists (#33) | yes |
| SUC-03 | Register a motorcycle | Administrator | UC-01 | exists (#33) | yes |
| SUC-04 | Consult the notifications | Administrator | UC-05 | exists (#34) | yes |
| SUC-05 | Correct a plate | Administrator | UC-03 | none | no |
| SUC-06 | Remove a motorcycle | Administrator | UC-04 | none | no |
| SUC-07 | Store a notification | Notification consumer | UC-15 | none | no |
| SUC-08 | Sign up as a driver | Driver | UC-06 | exists (#35) | yes |
| SUC-09 | See one's own registration | Driver | UC-06 | exists (#35) | yes |
| SUC-10 | Send the licence photo | Driver | UC-07 | exists (#35) | yes |
| SUC-11 | See available motorcycles and plans | Driver | UC-08 | exists (#36) | yes |
| SUC-12 | Rent a motorcycle | Driver | UC-09 | exists (#36) | yes |
| SUC-13 | See one's own rentals | Driver | UC-09, UC-11 | exists (#36, #37) | yes |
| SUC-14 | Simulate a return | Driver | UC-10 | exists (#37) | yes |
| SUC-15 | Return a motorcycle | Driver | UC-11 | exists (#37) | yes |
| SUC-16 | Follow the payment of a rental | Driver | UC-12 | exists (#70, step 1); live channel planned (#70) | yes |
| SUC-17 | Receive the confirmation of a payment | Payment provider | UC-12 | none | yes |
| SUC-18 | See changes without refreshing | Administrator, Driver | UC-05, UC-08, UC-12 | exists (#70, step 1: the screens ask again); live channel planned (#70) | yes |
| SUC-19 | Follow a request across the parts | Operator | UC-14 | none: the dashboard of traces (#43) | no |

## 3. What any request can receive

A refusal is problem details, with `errors` by field or a `detail` ([ADR 0007](adr/0007-error-shape-and-status-codes.md)). The answers from 400 to 429 in this table store nothing. After a 500, or with no answer, the operation may have been done.

| Status | Sentence | When |
|---|---|---|
| 400 | by field, in `errors`, all together | A field missing or in the wrong format, an id that is not an id, a page or a page size out of range (20 in a page by default, 100 at most) |
| 401 | "Sign in to do this. If you had signed in, sign in again: your session may have ended." | No token, or one that is not accepted, also because it does not say who the person is. Public, so never answered so: `GET /health`, `GET /health/ready`, the plans, and the document of the API where it is turned on (D198). An address that does not exist also answers this to who did not sign in |
| 403 | "Your account is not allowed to do this. Use an account with the right role." | Signed in with another role |
| 400 | "The request has no body: send a JSON object with the fields", "The body is not valid JSON: send a JSON object with the fields", "The body must be a JSON object, with the fields between { and }" or "The request could not be read", in `detail` | A body that cannot be read at all; for a form, SUC-10 E2 |
| 404 | "There is nothing at this address" | No endpoint has the address |
| 405 | "This address does not accept this method" | The address exists and not for this method |
| 404 | the sentence of the use case | The record does not exist. The same answer for the record of another driver (D150) |
| 413 | "The request body is too large" | Body over the limit of size |
| 415 | "This type of content is not accepted: …" | Another type of content |
| 429 | "Too many requests. Try again in … seconds" | Over the limit of requests |
| 500 | "An error occurred while processing your request" | Nobody expected it; the keys of the identity provider could not be read, so a token could not be checked (D202) |
| no answer | none | The connection was lost, and the operation may have been done. On a read, ask again. On a rental or a return, repeat with the same `Idempotency-Key` (SUC-12, SUC-15). Repeating the registration of a motorcycle that was stored is refused with "Plate already exists" (SUC-03 E2), and repeating a sign-up that was stored with "You are already registered as a driver" (SUC-08 E5). A photo sent again is accepted and takes the place of the one before (SUC-10 A1) |

**With the sign-in.** Only a signed-in person registers as a driver, once and for themself (D181). Who creates an account gets the role driver by itself, and nobody becomes administrator by signing up (D183). Who the driver is comes from the token: a driver reads and changes only what is theirs, and an id of somebody else answers as one that does not exist. The administrator reads the record and the rentals of any driver and changes none; who has both roles reads any and changes only their own (D214).

## 4. Access

### SUC-01 Sign in

- **Actor:** Administrator, Driver.
- **Business use case:** UC-13.
- **Requirements:** FR-30, FR-31.
- **Screen:** planned by the prototype (`signin`) and built in `web/src/app/signin` (#32).
- **Precondition:** the person has an account at the identity provider. Today it runs on the local stack only (the published one is planned (#30)) and starts with a test administrator and a test driver.
- **Endpoint:** none of the API. The sign-in happens at the identity provider, and the API checks the token it receives: signature, issuer, audience and expiry. A script gets a token of a test person with `MotorcycleRental/get-token.sh`.
- **Main flow:**
  1. The person asks to sign in, and the application sends them to the identity provider.
  2. The person proves who they are at the identity provider.
  3. The provider sends the person back to the application, with what the application exchanges for a token. The token carries the role, `admin` or `driver`.
  4. The application shows what the role may use and hides the rest. The API checks the token and the role at each request.
- **Alternative flows:**
  - A1. The person has no account: they create one at the identity provider and get the role driver.
  - A2. The person signs out, and nothing of their role is shown any more. The session at the provider ends too; when the provider does not answer, the application says that it may still be open. A token already given is not expected to end with the sign-out ([ADR 0003](adr/0003-identity-provider.md)).
  - A3. The token ends, after five minutes locally: the request is answered 401, and the application renews the token and repeats it.
  - A4. The provider is down and the API already has its keys: requests with a token still valid are answered as usual.
- **Exceptions:**
  - E1. The provider does not accept what the person typed: the provider says so and no token is given.
  - E2. A request with no valid token to an endpoint that is not public: 401, nothing is stored.
  - E3. A token whose role may not do the action: 403, nothing is stored.
  - E4. The role was taken away: the operation is accepted until the token ends and then refused with 403. The end has a tolerance of 30 seconds between clocks (D202).
  - E5. The provider is down: nobody can sign in or renew. When the API has no key and cannot read them, a request with a token is answered 500 in 10 seconds at most, and nothing is stored. A person whose token was refused while the provider does not answer is put out of the application, which says so and that the session at the provider may still be open (#33).
  - E6. The provider changed its keys: 401 until the API has read the new ones. Usually the repeated request is accepted, and it can take five minutes. Nothing is stored.
- **Rules:** BR-22.

## 5. Fleet

### SUC-02 Consult the fleet

- **Actor:** Administrator.
- **Business use case:** UC-02.
- **Requirements:** FR-03, FR-32.
- **Screen:** planned by the prototype (`fleet`) and built in `web/src/app/motorcycles` (#33).
- **Precondition:** signed in as administrator.
- **Endpoint:** `GET /api/admin/motorcycles`, `GET /api/admin/motorcycles/{id}`.
- **Main flow:**
  1. The administrator asks for the motorcycles.
  2. The platform answers a page of them, rented or not, in the order of the plates, with the total.
- **Alternative flows:**
  - A1. With part of a plate, in any case of letters: only the motorcycles whose plate has it.
  - A2. No motorcycle matches, or the page is after the last one: an empty list.
  - A3. Another page or page size is asked for.
  - A4. One motorcycle is asked for by its id: the platform answers its data, with the current plate.
- **Exceptions:**
  - E1. No motorcycle has the id: 404, "Motorcycle not found".
  - E2. The part of the plate has a character that cannot be stored: 400, told in the field of the plate.
- **Rules:** none, no numbered rule applies to reading the fleet.

### SUC-03 Register a motorcycle

- **Actor:** Administrator.
- **Business use case:** UC-01.
- **Requirements:** FR-01, FR-02, FR-06, FR-32.
- **Screen:** planned by the prototype (`new`) and built in `web/src/app/motorcycles` (#33).
- **Precondition:** signed in as administrator.
- **Endpoint:** `POST /api/admin/motorcycles`.
- **Main flow:**
  1. The administrator informs identifier, year, model and plate.
  2. The platform checks the fields and that no motorcycle has the plate.
  3. The platform records the motorcycle and, in the same operation, the event of the registration (SUC-07), and answers 201 with the motorcycle and its address.
- **Alternative flows:**
  - A1. The plate is sent in small letters or with spaces around it: it is accepted and kept in capitals.
  - A2. The identifier is one that another motorcycle has: it is accepted, the identifier may repeat (D12).
  - A3. The year is the cutoff year: a notification is stored later by the worker (SUC-07). The answer does not say whether there will be one.
- **Exceptions:**
  - E1. Fields missing or not valid: 400, all told together, among them "Plate must be in format ABC1234 or ABC1D23" and "Year must be between 1900 and …". Nothing is stored.
  - E2. The plate belongs to a motorcycle, also when two registrations arrive at the same moment: 409, "Plate already exists". Nothing is stored for the refused one.
- **Rules:** BR-01, BR-02, BR-03, BR-04.

### SUC-04 Consult the notifications

- **Actor:** Administrator.
- **Business use case:** UC-05.
- **Requirements:** FR-09, FR-32.
- **Screen:** planned by the prototype (`notifications`) and built in `web/src/app/notifications` (#34). The list is read when the screen opens; what arrives by itself is of SUC-18.
- **Precondition:** signed in as administrator.
- **Endpoint:** `GET /api/admin/notifications`.
- **Main flow:**
  1. The administrator asks for the notifications.
  2. The platform answers a page of the ones stored, newest first, with the total.
- **Alternative flows:**
  - A1. None stored, or the page is after the last one: an empty list.
  - A2. Another page or page size is asked for.
  - A3. A motorcycle of the cutoff year was just registered and the worker did not store the notification yet: it is listed at a later request, and on the screen it appears by itself (SUC-18): the screen asks every 5 s (#70). Being told by the live channel is planned (#70).
- **Exceptions:** none beyond section 3.
- **Rules:** BR-04.

## 6. Driver registration

### SUC-08 Sign up as a driver

- **Actor:** Driver.
- **Business use case:** UC-06.
- **Requirements:** FR-10, FR-11, FR-33.
- **Screen:** planned by the prototype (`signup`) and built in `web/src/app/registration` (#35).
- **Precondition:** signed in with the role driver. Not yet registered as a driver.
- **Endpoint:** `POST /api/drivers`.
- **Main flow:**
  1. The driver informs name, company number, birth date, licence number and category.
  2. The platform checks the fields, that the person is not a driver yet, and that no driver has the company number or the licence number.
  3. The platform records the driver, tied to who signed in for good, makes their identifier (PA-92, decided by the owner on 2026-12-29; it is the id) and answers 201 with the driver and its address.
  4. The driver goes on to send the licence photo (SUC-10).
- **Alternative flows:**
  - A1. The category is B: the sign-up is accepted, and this driver cannot rent (SUC-12).
  - A2. The company number or the licence number is sent with punctuation: only its digits count.
- **Exceptions:**
  - E1. Fields missing or not valid: 400, all told together, among them "Driver must be at least 18 years old", "CNPJ is not valid" and "CNH must have 11 digits". Nothing is stored.
  - E2. The company number belongs to a driver: 409, "CNPJ already exists", also when two requests arrive together. Nothing is stored for the refused one.
  - E3. The licence number belongs to a driver: 409, "CNH already exists", also when two requests arrive together. Nothing is stored for the refused one.
  - E4. A client of before sends an identifier: it is ignored, and the sign-up goes on. It refuses nothing, and it is kept here so that no label moves.
  - E5. The person is already a driver, also when two requests arrive together or when the answer of a first sign-up was lost and it is repeated: 409, "You are already registered as a driver". One driver is stored.
- **Rules:** BR-07, BR-08, BR-09, BR-10.

### SUC-09 See one's own registration

- **Actor:** Driver.
- **Business use case:** UC-06.
- **Requirements:** FR-12, FR-33.
- **Screen:** planned by the prototype (`registration`) and built in `web/src/app/registration` (#35).
- **Precondition:** registered as a driver (SUC-08). Signed in as that driver.
- **Endpoint:** `GET /api/drivers/me`, `GET /api/drivers/{id}`, `GET /api/drivers/by-identifier/{identifier}`, `GET /api/drivers/{id}/cnh-image`.
- **Main flow:**
  1. The driver asks for their registration, with the sign-in alone, or by the id of the sign-up.
  2. The platform answers the data of the driver, with the address where the licence photo is read, when one was sent.
- **Alternative flows:**
  - A1. The registration is asked for by the identifier, which is the id; a driver stored before #29 keeps the one that was chosen.
  - A2. No photo was sent: the answer has none. The field `cnhImageReceived`, which every answer with a driver has, says that it was not received.
  - A3. The photo is asked for, at that address: the platform answers the image itself, to the driver and to an administrator. When none is stored: 404, "No photo of this driver is stored". No screen shows it: the prototype never shows it back.
- **Exceptions:**
  - E1. No driver has the id or the identifier, it is of another driver, or the person is not registered as a driver: 404, "Driver not found".
- **Rules:** none, no numbered rule applies to reading a registration.

### SUC-10 Send the licence photo

- **Actor:** Driver.
- **Business use case:** UC-07.
- **Requirements:** FR-13, FR-14, FR-33.
- **Screen:** planned by the prototype (`photo`) and built in `web/src/app/registration` (#35).
- **Precondition:** registered as a driver (SUC-08). Signed in as that driver.
- **Endpoint:** `POST /api/drivers/{id}/cnh-image`.
- **Main flow:**
  1. The driver sends a PNG, BMP or JPEG file of the licence, of at most 5 MB (a setting).
  2. The platform checks that there is a file, its size, that the driver exists, and that the extension of the name and the content are of the same accepted format.
  3. The platform keeps the file under a name of its own, links it to the driver and answers the driver with the address where it is read (SUC-09 A3).
- **Alternative flows:**
  - A1. A new photo is sent: it takes the place of the one before, which is removed.
- **Exceptions:**
  - E1. No file: 400, "File is required". Nothing is stored.
  - E2. The body is not a form that can be read: 400, "The form could not be read: send multipart/form-data with the file in the field …". Nothing is stored.
  - E3. The photo is larger than the limit: 413, "The photo is larger than …", with the size in words, or "The request body is too large". Nothing is stored.
  - E4. No driver has the id, or it is of another driver: 404, "Driver not found". Nothing is stored.
  - E5. Another format, by the name or by the content: 400, "Invalid image format. Only …". Nothing is stored.
  - E6. Another request changed the driver at the same moment: 409, "The driver was changed or deleted by another request. Read it again and repeat the operation". The photo is not kept, and the driver has the one of the other request.
- **Rules:** BR-11.

## 7. Rental and payment

### SUC-11 See available motorcycles and plans

- **Actor:** Driver.
- **Business use case:** UC-08.
- **Requirements:** FR-15, FR-16, FR-33.
- **Screen:** planned by the prototype (`available`) and built in `web/src/app/rental` (#36).
- **Precondition:** signed in, for the motorcycles. The plans are public: they are the price list a person reads before creating an account (D198).
- **Endpoint:** `GET /api/motorcycles/available`, `GET /api/rentals/plans`.
- **Main flow:**
  1. The driver asks what can be rented.
  2. The platform answers a page of the motorcycles with no active rental, in the order of the models and then of the plates, with the total.
  3. The platform answers the plans, with their days, daily rate, total, penalty of an early return and charge of an extra day.
- **Alternative flows:**
  - A1. No motorcycle is free: an empty list, and the plans are still shown.
  - A2. Another page or page size is asked for.
  - A3. A motorcycle is rented or returned by someone else: the list changes at the next request, and on the screen by itself (SUC-18): the screen asks every 5 s (#70). Being told by the live channel is planned (#70).
  - A4. The dates of a plan are wanted before renting: the answer of the plans brings the start and the expected end of a rental made today, and the screen calculates no date and no amount (D287).
- **Exceptions:** none beyond section 3.
- **Rules:** BR-14, BR-15.

### SUC-12 Rent a motorcycle

- **Actor:** Driver.
- **Business use case:** UC-09.
- **Requirements:** FR-17, FR-18, FR-19, FR-20, FR-21, FR-22, FR-33.
- **Screen:** planned by the prototype (`confirm`) and built in `web/src/app/rental` (#36).
- **Precondition:** registered as a driver (SUC-08), and a motorcycle and a plan chosen (SUC-11). Signed in as that driver.
- **Endpoint:** `POST /api/rentals`.
- **Main flow:**
  1. The driver chooses a motorcycle and a plan, sees the total and confirms. The client sends the request with an `Idempotency-Key`.
  2. The platform checks the fields, that who signed in is a driver, is of category A or AB, has no active rental and has sent the licence photo, and that the motorcycle exists and has none.
  3. The platform creates an active rental that starts on the next day, with the daily rate, the expected end and the total, and answers 201 with the rental and its address.
- **Alternative flows:**
  - A1. The answer is lost and the request repeated with the same key and body: the first answer comes back, with `Idempotency-Replayed: true`. One rental is stored ([ADR 0009](adr/0009-idempotency-key.md)).
  - A2. The first request with the key was refused and its cause corrected: the same refusal comes back until the key expires (24 hours, a setting), so a new attempt takes a new key. Nothing is stored.
  - A3. The first request with the key was answered 500: the repeated one runs again. At most one rental is stored.
  - A4. No key, and the answer of a created rental was lost: repeating is refused as in E5, and SUC-13 shows the rental.
- **Exceptions:**
  - E1. The key is not valid: 400, "The header Idempotency-Key must have one value of 1 to … characters, with no control character". Nothing is stored.
  - E2. Fields missing or not valid: 400, all told together, among them "Plan is required: Days7, Days15, Days30, Days45 or Days50". Nothing is stored.
  - E3. A client of before sends a `driverId`: it is ignored, and the rental is of who signed in. It refuses nothing, and it is kept here so that no label moves.
  - E4. The driver has category B only: 409, "Driver cannot rent. Only drivers with CNH type A or AB are allowed". Nothing is stored.
  - E5. The driver has an active rental, also when two requests arrive together: 409, "Driver already has an active rental". No second rental is stored.
  - E6. No motorcycle has the id: 404, "Motorcycle not found". Nothing is stored.
  - E7. The motorcycle is rented, also when two requests arrive together: 409, "Motorcycle is not available". No second rental is stored.
  - E8. Another request held the motorcycle for too long: 409, "The motorcycle was changed or deleted by another request. Read it again and repeat the operation". Nothing is stored.
  - E9. The driver has not sent the licence photo: 409, "The photo of your driving licence was not received. Send it before renting". Nothing is stored. It is told after the category and the active rental, and before what is wrong with the motorcycle.
  - E10. Repeated while the first request with the key is still running: 409, "The first request with this Idempotency-Key is still running. Try again in a moment", with `Retry-After`. One rental at most.
  - E11. The same key with another body: 422, "This Idempotency-Key was already used with another request. Use a new key for a new request". Nothing new is stored.
  - E12. The process stopped after saving and before keeping the answer: a repeated request is answered 409, "The first request with this Idempotency-Key is still running. Try again in a moment", until the claim ends (60 seconds, a setting), and then 409, "Driver already has an active rental". One rental is stored, and SUC-13 shows it.
  - E13. The person is signed in and not registered as a driver: 409, "Register as a driver before renting". Nothing is stored. It is told before what is wrong with the motorcycle.
- **Rules:** BR-12, BR-13, BR-14, BR-15, BR-16, BR-17, BR-18.

### SUC-13 See one's own rentals

- **Actor:** Driver.
- **Business use case:** UC-09, UC-11.
- **Requirements:** FR-27, FR-33.
- **Screen:** planned by the prototype (`rentals`, `rental`) and built in `web/src/app/rental` (#36); since #37 a returned rental shows the day, the penalty and the extra days, and its card opens it (D303).
- **Precondition:** registered as a driver (SUC-08). Signed in as that driver.
- **Endpoint:** `GET /api/rentals/{id}`, `GET /api/rentals/driver/{driverId}`.
- **Main flow:**
  1. The driver asks for their rentals.
  2. The platform answers a page of them, active or completed, newest first, with the total. Each rental, here and in A1, brings the model and the plate its motorcycle has now (#36, D288).
- **Alternative flows:**
  - A1. One rental is asked for by its id: status, dates and, after the return, what was charged.
  - A2. The driver has no rental: an empty list, not 404.
  - A3. Another page or page size is asked for.
- **Exceptions:**
  - E1. No rental has the id, or it is of another driver: 404, "Rental not found".
  - E2. The list of the rentals of another driver, or of an id that no driver has, is asked for: 404, "Driver not found".
- **Rules:** none, no numbered rule applies to reading a rental.

### SUC-14 Simulate a return

- **Actor:** Driver.
- **Business use case:** UC-10.
- **Requirements:** FR-23, FR-25, FR-33.
- **Screen:** planned by the prototype (`return`) and built in `web/src/app/rental` (#37).
- **Precondition:** an active rental of the driver (SUC-13). Signed in as that driver.
- **Endpoint:** `POST /api/rentals/{id}/simulate-return`.
- **Main flow:**
  1. The driver informs a return date, any day from the start of the rental.
  2. The platform answers the days used, the penalty or the extra charge and the final amount, with a sentence that says which case it is. Nothing is stored.
- **Alternative flows:**
  - A1. Early, on the plan of 7 or 15 days: the days used are charged, plus a penalty over the unused days.
  - A2. Early, on the plan of 30, 45 or 50 days: the days used are charged, with no penalty.
  - A3. On the expected end: the total of the plan.
  - A4. Late: the total of the plan, plus a fixed amount for each extra day.
  - A5. On the start date: one day is charged as used.
- **Exceptions:**
  - E1. No date: 400, "Return date is required".
  - E2. No rental has the id, or it is of another driver: 404, "Rental not found".
  - E3. The rental is not active: 409, "Rental is not active".
  - E4. The date is before the start: 409, "Return date cannot be before the rental start date".
  - E5. The amount is larger than a rental can hold: 400, "Return date is too far in the future".
- **Rules:** BR-19, BR-20, BR-21.

### SUC-15 Return a motorcycle

- **Actor:** Driver. The driver confirms their own return (D245).
- **Business use case:** UC-11.
- **Requirements:** FR-22, FR-24, FR-25, FR-26, FR-33.
- **Screen:** planned by the prototype (`return`) and built in `web/src/app/rental` (#37).
- **Precondition:** an active rental of the driver (SUC-13). Signed in as that driver.
- **Endpoint:** `POST /api/rentals/{id}/return`.
- **Main flow:**
  1. The driver informs the return date and confirms. The client sends the request with an `Idempotency-Key`.
  2. The platform accepts a date from today up to the expected end of the rental or, when that has passed, today only, and never before the start. So a rental created today cannot be returned today, and a late amount that was simulated for any day is registered only on that day.
  3. The platform charges as the simulation of the same day does, records the end date, completes the rental and answers it. The motorcycle is free again. It cannot be undone.
  4. The platform stores the charge with the return, and asks the payment provider for it right after, by itself (PA-93, decided by the owner on 2026-12-29, #320). The answer of the return does not wait for it, and the screen only follows it (SUC-16).
- **Alternative flows:**
  - A1. The return is early, on the day or late: the amounts of A1 to A5 of SUC-14, inside the dates of step 2. A return registered before its day charges the amount of the declared day, as the simulation does, and nothing checks that the motorcycle came back (D245, RK-32).
  - A2. The answer is lost and the request repeated with the same key and body: the first answer comes back, with `Idempotency-Replayed: true`. The rental is returned once ([ADR 0009](adr/0009-idempotency-key.md)).
  - A3. The first request with the key was refused and its cause corrected: the same refusal comes back until the key expires (24 hours, a setting), so a new attempt takes a new key. Nothing is stored.
  - A4. The first request with the key was answered 500: the repeated one runs again. At most one return is stored.
  - A5. No key, and the answer of a return was lost: repeating is refused as in E4, and SUC-13 shows the rental.
- **Exceptions:**
  - E1. The key is not valid: 400, "The header Idempotency-Key must have one value of 1 to … characters, with no control character". Nothing is stored.
  - E2. No date: 400, "Return date is required". Nothing is stored.
  - E3. No rental has the id, or it is of another driver: 404, "Rental not found". Nothing is stored.
  - E4. The rental is not active, also when two returns arrive at the same moment: 409, "Rental is not active". No second return is stored.
  - E5. The date is before the start: 409, "Return date cannot be before the rental start date". Nothing is stored.
  - E6. The date is before today: 409, "Return date cannot be before today. Send today's date". Nothing is stored.
  - E7. The date is after the last day accepted: 409, "Return date cannot be after the expected end of the rental. …". Nothing is stored.
  - E8. Repeated while the first request with the key is still running: 409, "The first request with this Idempotency-Key is still running. Try again in a moment", with `Retry-After`. One return at most.
  - E9. The same key with another body: 422, "This Idempotency-Key was already used with another request. Use a new key for a new request". Nothing new is stored.
  - E10. The process stopped after saving and before keeping the answer: a repeated request is answered 409, "The first request with this Idempotency-Key is still running. Try again in a moment", until the claim ends (60 seconds, a setting), and then 409, "Rental is not active". One return is stored, and SUC-13 shows the rental.
- **Rules:** BR-19, BR-20, BR-21.

### SUC-16 Follow the payment of a rental

- **Actor:** Driver.
- **Business use case:** UC-12.
- **Requirements:** FR-28, FR-29.
- **Screen:** planned by the prototype (`payment`) and built in `web/src/app/rental` (#70, step 1).
- **Precondition:** a rental just returned (SUC-15), by the signed-in driver.
- **Endpoint:** none of its own. The state comes with the rental, in the readings of SUC-13, as `paymentStatus`: `Waiting`, `Paid`, `Refused`, or nothing for a rental with no charge (D255). The driver never asks for the charge.
- **Main flow:**
  1. After a return, the platform asks the payment provider for the charge of the final amount (PA-93, decided by the owner on 2026-12-29, #320). While the provider does not answer, it asks again, with a wait that grows. The provider is a simulator where no real money moves (#67).
  2. The screen shows "waiting for payment" and reads the rental again every 5 s.
  3. The provider confirms (SUC-17), and the screen shows "payment confirmed" with no reload, at its next question (SUC-18). The live channel that tells the screen is planned (#70).
- **Alternative flows:**
  - A1. A question of the screen has no answer: the screen says that the updates stopped and asks again; the next answer shows the state of now. The same for a dropped live channel is planned (#70).
- **Exceptions:**
  - E1. The confirmation does not arrive: the rental stays waiting for payment. The platform asks the provider for the same charge again each hour (#320, [ADR 0012](adr/0012-payment-events-and-live-updates.md)).
  - E2. The provider refuses the charge for good: the payment is refused and nobody asks for it again. The rental stays completed, and the driver can rent again (#320).
- **Rules:** none, no numbered rule applies to the payment yet.

### SUC-17 Receive the confirmation of a payment

- **Actor:** Payment provider, a simulator (#67).
- **Business use case:** UC-12.
- **Requirements:** FR-28.
- **Screen:** none: one system calls another.
- **Precondition:** a charge was asked for a returned rental (SUC-16).
- **Endpoint:** `POST /api/webhooks/payments`, with the contract of [ADR 0012](adr/0012-payment-events-and-live-updates.md). It exists only when the API has the secret of the events.
- **Main flow:**
  1. The provider sends a signed event that says the payment was confirmed (#67).
  2. The platform checks the signature and the age of the event before trusting it.
  3. The platform marks the rental as paid, records the id of the event and acknowledges.
  4. The driver is told (SUC-18), in every page they have connected.
- **Alternative flows:**
  - A1. The same event arrives twice, in sequence or at the same moment: both are acknowledged and it is applied once.
  - A2. The rental is already paid: it is not changed again.
  - A3. The receiver fails or takes too long: the provider sends the event again with a growing delay (#67).
- **Exceptions:**
  - E1. The signature is not valid: 400, "The event was refused: its signature or its time is not valid", and nothing is changed.
  - E2. The event is older than the tolerance of 5 minutes: 400, "The event was refused: its signature or its time is not valid", and nothing is changed.
  - E3. No rental matches the event: 204, nothing is changed and the provider stops retrying.
  - E4. The event says another amount than the one due: 204, nothing is changed, the rental goes on waiting for payment, and an Error in the log says both amounts.
- **Rules:** none, no numbered rule applies to the payment yet.

### SUC-18 See changes without refreshing

- **Actor:** Administrator, Driver.
- **Business use case:** UC-05, UC-08, UC-12.
- **Requirements:** FR-29.
- **Screen:** planned by the prototype (`payment`, `available`, `notifications`) and built in `web/src/app` (#70, step 1).
- **Precondition:** signed in.
- **Endpoint:** `/api/live/driver` and `/api/live/administrator`, one for each role. The live channel is SignalR, and only a WebSocket opens it ([ADR 0012](adr/0012-payment-events-and-live-updates.md), D305).
- **Main flow:**
  1. After the sign-in, the application connects to the live channel with the token, planned (#70).
  2. The platform sends each person what their role may see: to a driver, the confirmation or the refusal of their own payment and the motorcycles that were rented or returned; to an administrator, each new notification.
  3. The screen that shows the list or the payment changes with no reload. Today it does so by reading the state again every 5 s, without listening to the live channel (#70, step 1); when it listens it goes on reading, more spaced, as a reserve for a notice that is lost, planned (#70).
- **Alternative flows:**
  - A1. The connection drops: a question with no answer makes the screen say that the updates stopped, and it asks again. The live channel reconnecting and reading the current state is planned (#70).
- **Exceptions:**
  - E1. A connection with no valid token: refused.
  - E2. A request for the events of another role: refused.
- **Rules:** none, no numbered rule applies to the live channel.

## 8. Not detailed

| # | Name | Endpoint | Rules | Requirements | Why not detailed |
|---|---|---|---|---|---|
| SUC-05 | Correct a plate | `PUT /api/admin/motorcycles/{id}/plate` | BR-01, BR-02, BR-05 | FR-02, FR-04 | #33 leaves it out of the screen unless time remains |
| SUC-06 | Remove a motorcycle | `DELETE /api/admin/motorcycles/{id}` | BR-06 | FR-05 | #33 leaves it out of the screen unless time remains |
| SUC-07 | Store a notification | none: the worker | BR-04 | FR-06, FR-07, FR-08 | Nobody asks for it and no screen shows it: the worker does it |
| SUC-19 | Follow a request across the parts | none: the dashboard of traces and `MotorcycleRental/follow.sh` (#43) | none | FR-34 | No endpoint and no screen of the application: its steps are in [the how-to](follow-a-rental.md) |

The health addresses, `GET /health`, `GET /health/ready`, `GET /health/outbox` and `GET /health/charges`, serve no use case: they are for whoever runs the platform.

## 9. What is not decided

Nothing. The one choice that was open, how the expected end is shown before confirming, is answered by #36 (D287).

## 10. Traceability

Counts by identifier: SUC 19

Counts: system use cases: 19; detailed: 15; not detailed: 4; business use cases: 15; requirements: 34; by a detailed one: 29; only by one not detailed: 5; not covered: 0; endpoints: 20; health addresses with no use case: 4.

Requirements not covered: none.

### Business use cases to system use cases

| Business use case | System use cases |
|---|---|
| UC-01 | SUC-03 |
| UC-02 | SUC-02 |
| UC-03 | SUC-05 |
| UC-04 | SUC-06 |
| UC-05 | SUC-04, SUC-18 |
| UC-06 | SUC-08, SUC-09 |
| UC-07 | SUC-10 |
| UC-08 | SUC-11, SUC-18 |
| UC-09 | SUC-12, SUC-13 |
| UC-10 | SUC-14 |
| UC-11 | SUC-13, SUC-15 |
| UC-12 | SUC-16, SUC-17, SUC-18 |
| UC-13 | SUC-01 |
| UC-14 | SUC-19 |
| UC-15 | SUC-07 |

### Functional requirements to system use cases

A requirement under a use case of section 8 only is covered and not detailed.

| Requirement | System use cases |
|---|---|
| FR-01 | SUC-03 |
| FR-02 | SUC-03, SUC-05 |
| FR-03 | SUC-02 |
| FR-04 | SUC-05 |
| FR-05 | SUC-06 |
| FR-06 | SUC-03, SUC-07 |
| FR-07 | SUC-07 |
| FR-08 | SUC-07 |
| FR-09 | SUC-04 |
| FR-10 | SUC-08 |
| FR-11 | SUC-08 |
| FR-12 | SUC-09 |
| FR-13 | SUC-10 |
| FR-14 | SUC-10 |
| FR-15 | SUC-11 |
| FR-16 | SUC-11 |
| FR-17 | SUC-12 |
| FR-18 | SUC-12 |
| FR-19 | SUC-12 |
| FR-20 | SUC-12 |
| FR-21 | SUC-12 |
| FR-22 | SUC-12, SUC-15 |
| FR-23 | SUC-14 |
| FR-24 | SUC-15 |
| FR-25 | SUC-14, SUC-15 |
| FR-26 | SUC-15 |
| FR-27 | SUC-13 |
| FR-28 | SUC-16, SUC-17 |
| FR-29 | SUC-16, SUC-18 |
| FR-30 | SUC-01 |
| FR-31 | SUC-01 |
| FR-32 | SUC-02, SUC-03, SUC-04 |
| FR-33 | SUC-08, SUC-09, SUC-10, SUC-11, SUC-12, SUC-13, SUC-14, SUC-15 |
| FR-34 | SUC-19 |

### Endpoints to system use cases

| Endpoint | System use cases |
|---|---|
| `GET /api/admin/motorcycles` | SUC-02 |
| `GET /api/admin/motorcycles/{id}` | SUC-02 |
| `POST /api/admin/motorcycles` | SUC-03 |
| `PUT /api/admin/motorcycles/{id}/plate` | SUC-05 |
| `DELETE /api/admin/motorcycles/{id}` | SUC-06 |
| `GET /api/admin/notifications` | SUC-04 |
| `POST /api/drivers` | SUC-08 |
| `GET /api/drivers/{id}` | SUC-09 |
| `GET /api/drivers/by-identifier/{identifier}` | SUC-09 |
| `GET /api/drivers/me` | SUC-09 |
| `GET /api/drivers/{id}/cnh-image` | SUC-09 |
| `POST /api/drivers/{id}/cnh-image` | SUC-10 |
| `GET /api/motorcycles/available` | SUC-11 |
| `GET /api/rentals/plans` | SUC-11 |
| `POST /api/rentals` | SUC-12 |
| `GET /api/rentals/{id}` | SUC-13 |
| `GET /api/rentals/driver/{driverId}` | SUC-13 |
| `POST /api/rentals/{id}/simulate-return` | SUC-14 |
| `POST /api/rentals/{id}/return` | SUC-15 |
| `POST /api/webhooks/payments` | SUC-17 |
