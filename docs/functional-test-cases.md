# Functional test cases

Version 1.23, 2027-01-02 (1.23 has what the live channel tells and refuses, FT-108, FT-117 and FT-118, and in part FT-028, FT-052 and FT-115, and takes #69, closed, out of section 9, #69; 1.22 says what of FT-028, FT-052, FT-105, FT-106, FT-115 and FT-116 the screens that ask again prove, #70; 1.21 takes #38, closed, out of section 9, #38; 1.20 says what proves RK-84, #37; 1.19 takes #37, closed, out of section 9, #37; 1.18 has FT-053 and FT-072 automated and takes #36, closed, out of section 9, with FT-030 among its cases as PA-140 decided, #36; 1.17 says what proves that a failed send is not in the trace and that the charge is found by the rental, #350; 1.16 says what proves the rest of FR-34, #43; 1.15 says what proves the trace of a registration, #42; 1.14 takes #35, closed, out of section 9 and adds the rules of the driver to RK-72, #35; 1.13 says what proves the part of FR-34 that exists, #41; 1.12 takes #34, closed, out of section 9, #34; 1.11, the confirmation of a payment, in FT-107 to FT-114, and an event of another amount, FT-121, #68; 1.10 takes #33, closed, out of section 9 and says what keeps RK-72, #33; 1.9, the charge of a return, in FT-089, FT-105 and FT-107, and its refusal for good, FT-120, #320; 1.8, the tests that were missing, #323; 1.7, the sign-in in the front end, whose tests are of the project `web`, #32; 1.6, what a return registered before its day charges, as D245 says (#303); 1.5, the photo asked before a rental, #57; 1.1 has the cases of the sign-in that #28 built; 1.2, the ones of what belongs to a driver, #29; 1.3, the one of the payment simulator, #67; 1.4, the photo that is checked by its content, replaced and read back, #24), checked against the code at commit `1c825c5` (#86) and, for the sign-in and what belongs to a driver, with #28 and #29; FT-111, with #67; FT-037, FT-041 to FT-048 and FT-119, with #24; FT-039 and FT-067, with #57; FT-089 and FT-120, with #320. Written under the standing instruction; approved by the owner on 2026-12-30. Steps 20 and 21 of the method ([scope.md](scope.md)). Derived from the [system use cases](system-use-cases.md) and the [test plan](test-plan.md), with the [requirements](requirements-specification.md), the [decision records](adr/README.md) and the tests that exist.

## 1. How to read this page

There is one case for each flow of the 15 detailed system use cases: the main flow, each alternative (`A`) and each exception (`E`). A case says what is answered and what is stored. What a screen shows is not said here: that is in the [UI test cases](ui-test-cases.md).

- **Flow:** the label in the [system use cases](system-use-cases.md), as in "SUC-12 E3".
- **Given, When, Then:** the data is in section 2, by name. Examples of one flow are in one row, separated by `;`. A sentence between double quotes is what the API answers; "…" stands for a value.
- **State:**
  - `automated`: the tests of section 8 prove the whole row.
  - `partly automated: …`: they prove a part, and the state says what is missing.
  - `no test: …`: it exists and no test asks for it.
  - `checked by` a script: no .NET test reaches it. `partly checked by` says what is missing, as above. "By hand" means that the pipeline does not run the script, and its output is in the same folder.
  - `automated, and checked by` a script: the tests prove what the API does, and the script, run by hand, what happens at the identity provider.
  - `planned (#n)`: the behaviour does not exist yet, and the issue builds it.
- A test of the domain or of a service proves an amount or a sentence. It does not prove the status of an answer or the field that has the mistake: for these the case needs a test through HTTP.
- An answer that nobody chose yet says "decided in #n" and takes no side.
- A case keeps its number. A new flow takes the next free one, and a flow that goes away takes its case with it.

**The sign-in is said once, here.** Every "given" of sections 4 to 6 adds a person signed in with the role of the precondition of the use case. A driver of the case is the one who signed in: D1, D2 and D3 are three people. Most tests of section 8 use people with both roles; which role each endpoint takes is proved by `AuthorizationMatrixTests.Each_row`, and what each person reaches by `CrossDriverTests`, whose people have one role each.

## 2. Data the cases share

Invented and valid by format. It belongs to nobody, and it is the data of the tests.

| Name | Data |
|---|---|
| Today | 10 June 2030, noon, in the time zone of the business, unless the case says another day |
| Motorcycle M1 | `MOTO-001`, 2030, `Model A`, plate `ABC1D23` |
| Motorcycle M2 | `MOTO-002`, 2030, `Model A`, plate `XYZ9K87` |
| Motorcycle of the cutoff year | `MOTO-2024`, 2024, `Model A`, plate `ABC1D23` |
| Driver D1 | Driver One, company number 12345678000195, born 1990-05-15, licence 12345678901, category A |
| Driver D2 | Company number 98765432000110, licence 10987654321, category B; the rest as D1 |
| Driver D3 | Company number 11222333000181, licence 11122233344, category A; the rest as D1 |
| Rental R1 | D1 with M1, 7 days: starts on 11 June 2030, expected end on 18 June, 30.00 a day, 210.00 in total |
| Unknown id | `11111111-1111-1111-1111-111111111111` |

A driver who rents has sent the photo of the licence, which a rental asks for, unless the case says that there is none.

## 3. Access

### SUC-01 Sign in

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-001 | SUC-01 main | FR-30, FR-31 | an account of an administrator | they sign in and open the application | they see what the role `admin` may use and nothing of the driver; the token carries the role, and the API checks it at each request | automated |
| FT-002 | SUC-01 A1 | FR-30 | a person with no account | they create one in the page of the identity provider, which signs them in | the token carries the role `driver`, and never `admin` | checked by `docs/milestone-2/027-local-identity-provider/evidence/sign-up.mjs`, by hand |
| FT-003 | SUC-01 A2 | FR-30 | an administrator signed in | they sign out | nothing of the role is shown any more; a token already given is not expected to end | automated |
| FT-004 | SUC-01 A3 | FR-30 | a driver signed in, whose token of five minutes has ended | the application sends a request with it | 401; the application renews the token, repeats the request and it is answered | automated |
| FT-005 | SUC-01 A4 | FR-30 | the provider stopped, the API with its keys already read, a token still valid | a request with the token | answered as usual | automated |
| FT-006 | SUC-01 E1 | FR-30 | an account at the provider | the person types a wrong password | the provider says so and gives no token | checked by `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs`, by hand |
| FT-007 | SUC-01 E2 | FR-31 | no token; a token that is not valid | a motorcycle is registered: M1 | 401, "Sign in to do this. If you had signed in, sign in again: your session may have ended.", and no motorcycle is stored | automated |
| FT-008 | SUC-01 E3 | FR-31 | a driver signed in | they register M1 | 403, "Your account is not allowed to do this. Use an account with the right role.", and no motorcycle is stored | automated |
| FT-009 | SUC-01 E4 | FR-31 | an administrator with a valid token, whose role was taken away at the provider | they register M1 before the token ends, and M2 after | M1 is stored; for M2, 403 and nothing is stored. The token is accepted until 30 seconds after its end | automated, and checked by `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs`, by hand |
| FT-010 | SUC-01 E5 | FR-30 | the provider stopped | a person signs in; another renews a token; the API, which has no key yet, receives a token | nobody signs in or renews. The request to the API is answered 500 and nothing is stored | automated, and checked by `docs/milestone-2/323-missing-tests/evidence/sign-in.mjs`, by hand |
| FT-011 | SUC-01 E6 | FR-30 | the provider changed its keys | a request with a token signed by the new key, repeated until the API has read it | 401 and nothing is stored, and then it is answered. It can take five minutes | automated |

## 4. Fleet

### SUC-02 Consult the fleet

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-012 | SUC-02 main | FR-03, FR-32 | five motorcycles stored out of order, plates `AAA0001` to `AAA0005`, one of them rented | the list is asked for | the five, in the order of the plates, with the total of 5; the first page has 20 when there are more | automated |
| FT-013 | SUC-02 A1 | FR-03 | plates `ABC1D21`, `ABC1D22`, `ABC1D23` and `XYZ9K87` | the list is asked for with `plate=abc`, page 2, two in a page | only `ABC1D23`, with the total of 3 | automated |
| FT-014 | SUC-02 A2 | FR-03 | two motorcycles stored | the page after the last is asked for; a plate that none has is asked for | an empty list; for the page, with the total of 2 | automated |
| FT-015 | SUC-02 A3 | FR-03 | five motorcycles stored | pages 1, 2 and 3 are asked for, two in a page | two, two and one, each motorcycle once, with the total of 5 in each page | automated |
| FT-016 | SUC-02 A4 | FR-03 | M1 registered, and its plate changed to `XYZ9K87` | it is asked for by its id | its identifier, year and model, and the plate `XYZ9K87` | automated |
| FT-017 | SUC-02 E1 | FR-03 | no motorcycle has the unknown id | it is asked for by that id | 404, "Motorcycle not found" | automated |
| FT-018 | SUC-02 E2 | FR-03 | any fleet | the list is asked for with the null character in `plate` | 400, and in the field `plate`, "Plate has a character that is not accepted: the null character (U+0000)" | automated |

### SUC-03 Register a motorcycle

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-019 | SUC-03 main | FR-01, FR-06, FR-32 | no motorcycle stored | M1 is registered | 201 with the motorcycle and the address where it is read; M1 is stored, with one event waiting to be sent that has its data | automated |
| FT-020 | SUC-03 A1 | FR-01, FR-02 | no motorcycle stored | M1 is registered with the plate `abc1d23`; with spaces around it | 201, and the plate is answered, stored and listed as `ABC1D23` | automated |
| FT-021 | SUC-03 A2 | FR-01 | M1 registered | M2 is registered with the identifier `MOTO-001` | 201, and both are stored | automated |
| FT-022 | SUC-03 A3 | FR-06 | the worker running; the message broker answering, or stopped and back later | the motorcycle of the cutoff year is registered | 201, and the answer has the fields of a motorcycle and none about a notification; later one notification is stored for it | automated |
| FT-023 | SUC-03 E1 | FR-01 | no motorcycle stored | a registration with no field; with the plate `ABC-1234` and the year 2032 | 400, each mistake in its field, all together: "Identifier is required", "Year is required", "Model is required", "Plate is required"; "Plate must be in format ABC1234 or ABC1D23" and "Year must be between 1900 and 2031". Nothing is stored | automated |
| FT-024 | SUC-03 E2 | FR-02 | M1 registered; or no motorcycle and 12 requests at the same moment | another registration with the plate `ABC1D23`; the 12 with that plate | 409, "Plate already exists", for all but one. One motorcycle and one event are stored | automated |

### SUC-04 Consult the notifications

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-025 | SUC-04 main | FR-09, FR-32 | notifications of `AAA1A11`, `BBB2B22` and `CCC3C33`, stored in this order | the list is asked for | the three, `CCC3C33` first, with the total of 3; the first has the year, identifier, model and plate of its event | automated |
| FT-026 | SUC-04 A1 | FR-09 | none stored; two stored | the list is asked for; the page after the last is asked for | an empty list, with the total of 0; of 2 | automated |
| FT-027 | SUC-04 A2 | FR-09 | five notifications stored | pages 1 and 2 are asked for, three in a page | three and two, newest first, with the total of 5 in each | automated |
| FT-028 | SUC-04 A3 | FR-09 | the worker running, the list open | the motorcycle of the cutoff year is registered | the notification is in a later answer of the list, once; on the screen it appears by itself | partly automated: a later request, and appearing by itself while the screen asks every 5 s (#70, step 1), and what the live channel tells; the screen that listens to it is planned (#70) |

## 5. Driver registration

### SUC-08 Sign up as a driver

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-029 | SUC-08 main | FR-10, FR-33 | no driver stored | D1 signs up | 201 with the driver and the address where it is read; D1 is stored | automated |
| FT-030 | SUC-08 A1 | FR-10 | no driver stored, M1 registered | D1 signs up with category B; then asks to rent M1 | 201, and the category is stored; the rental is refused as in SUC-12 E4 | automated |
| FT-031 | SUC-08 A2 | FR-11 | no driver stored | D1 signs up with `12.345.678/0001-95` and `123.456.789-01` | the sign-up is accepted, and 12345678000195 and 12345678901 are stored | automated |
| FT-032 | SUC-08 E1 | FR-10, FR-11 | today is 10 June 2030 | a sign-up with no field; one with the birth date 2012-06-11, the company number `11.111.111/1111-11` and a licence number with a digit of another script | 400, each mistake in its field, all together: for the second, "Driver must be at least 18 years old", "CNPJ is not valid" and "CNH must have 11 digits". Nothing is stored | automated |
| FT-033 | SUC-08 E2 | FR-11 | D1 registered; or no driver and 12 requests at the same moment | another sign-up with the company number of D1; the 12 with that number | 409, "CNPJ already exists", for all but one. One driver is stored | automated |
| FT-034 | SUC-08 E3 | FR-11 | D1 registered; or no driver and 12 requests at the same moment | another sign-up with the licence number of D1; the 12 with that number | 409, "CNH already exists", for all but one. One driver is stored | automated |
| FT-035 | SUC-08 E4 | FR-10 | no driver stored | D1 signs up and sends also the identifier `DRV-001`; then the registration is asked for by it | 201, and the identifier of D1 is the id; by `DRV-001`, 404 | automated |
| FT-036 | SUC-08 E5 | FR-10 | the person who signed in is already D1 | they sign up again with the data of D3; two sign-ups of one person at the same moment; the first one repeated after its answer was lost | 409, "You are already registered as a driver", and one driver is stored for that person | automated |

### SUC-09 See one's own registration

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-037 | SUC-09 main | FR-12, FR-33 | D1 registered, with a photo sent | D1 asks for their registration, with the sign-in alone and by the id of the sign-up | the same data of D1 in both, with the address where the photo is read | automated |
| FT-038 | SUC-09 A1 | FR-12 | D1 registered | the registration is asked for by the identifier of the answer of the sign-up | the driver, with the company number and the licence number that are stored | automated |
| FT-039 | SUC-09 A2 | FR-12 | D1 registered, with no photo | the registration is asked for | the data of D1, with no address of a photo, and a field that says it was not received | automated |
| FT-040 | SUC-09 E1 | FR-12 | no driver has the unknown id or the identifier `nobody`; D1 registered; D3 not registered | the registration is asked for by each; D2 asks for the one of D1; D3 asks for their own | 404, "Driver not found" | automated |
| FT-119 | SUC-09 A3 | FR-12 | D1 with a photo of each format in turn; D1 with no photo; D1 with a photo that is not in the storage; D2 registered; an administrator | D1 asks for the photo at the address that is in their registration; the administrator asks for it; D2 asks for it; D1 asks for it with no photo, and with one that is not in the storage | the bytes that were sent, with the type of the format, to D1 and to the administrator; 404, "Driver not found", to D2; 404, "No photo of this driver is stored", with no photo and with one that is not in the storage | automated |

### SUC-10 Send the licence photo

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-041 | SUC-10 main | FR-13, FR-33 | D1 registered | a PNG file named `../../../../escaped.png` is sent; a BMP file; a JPEG file, as `.jpg` and as `.jpeg`; a file of the largest size, 5 MB | the driver, with the address where the photo is read. The storage has the file under a name the platform made, in the folder of D1, and the driver keeps that name | automated |
| FT-042 | SUC-10 A1 | FR-14 | D1 with a PNG photo, and another driver with one | D1 sends a BMP photo, and the same again as who got no answer | it is accepted, the driver has the last one, and the ones before are removed. The photo of the other driver stays | automated |
| FT-043 | SUC-10 E1 | FR-13 | D1 registered | a form with no file is sent | 400, and in the field `file`, "File is required". Nothing is stored | automated |
| FT-044 | SUC-10 E2 | FR-13 | D1 registered | a body that says it is a form and is not one is sent | 400, "The form could not be read: send multipart/form-data with the file in the field …". Nothing is stored | automated |
| FT-045 | SUC-10 E3 | FR-13 | D1 registered; D1 with a photo | a photo of one byte over the limit is sent; one of twice the limit | 413, "The photo is larger than 5 MB"; "The request body is too large". Nothing is stored, and the photo of before stays | automated |
| FT-046 | SUC-10 E4 | FR-13 | no driver has the unknown id; D1 registered | D3 sends a PNG photo for each | 404, "Driver not found". No file is written | automated |
| FT-047 | SUC-10 E5 | FR-13 | D1 with a photo | `cnh.gif` is sent; `cnh`, with no extension; a text named `cnh.png`; a JPEG file named `cnh.png` | 400, and in the field `file`, "Invalid image format. Only …", with PNG, BMP and JPEG. Nothing is stored, and the photo of before stays | automated |
| FT-048 | SUC-10 E6 | FR-13 | D1 registered, and its record changed or removed by another request while the photo is being saved | a PNG photo is sent | 409, "The driver was changed or deleted by another request. Read it again and repeat the operation". The photo is not kept, and the driver has the one that the other request left | automated |

## 6. Rental and payment

### SUC-11 See available motorcycles and plans

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-049 | SUC-11 main | FR-15, FR-16, FR-33 | motorcycles of `Model A` and `Model B` stored out of order, two of them rented | the available ones and the plans are asked for | the ones with no active rental, by model and then by plate, with their total; the plans of 7, 15, 30, 45 and 50 days, at 30.00, 28.00, 22.00, 20.00 and 18.00 a day, with their totals, the penalty of 20% and 40% on the first two and 50.00 for an extra day | automated |
| FT-050 | SUC-11 A1 | FR-15, FR-16 | no motorcycle registered; M1 registered and rented | the available ones and the plans are asked for | an empty list, and the five plans | automated |
| FT-051 | SUC-11 A2 | FR-15 | five motorcycles with no rental | pages 1, 2 and 3 are asked for, two in a page | two, two and one, each motorcycle once, with the total of 5 in each page | automated |
| FT-052 | SUC-11 A3 | FR-15 | M1 and M2 free, the list open | another driver rents M1; then returns it | the next answer of the list has only M2, and then M1 again; on the screen it changes by itself | partly automated: the next request, and changing by itself while the screen asks every 5 s (#70, step 1), and what the live channel tells; the screen that listens to it is planned (#70) |
| FT-053 | SUC-11 A4 | FR-16 | today is 10 June 2030, no rental | the plan of 7 days is looked at before renting | the driver knows that the rental would end on 18 June 2030, from the answer of the plans (D287) | automated |

### SUC-12 Rent a motorcycle

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-054 | SUC-12 main | FR-17, FR-18, FR-19, FR-33 | D1 and M1, neither with an active rental | D1 rents M1 for 7 days, with an `Idempotency-Key` | 201 with the address and R1: active, from 11 to 18 June 2030, 30.00 a day, 210.00 in total. R1 is stored | automated |
| FT-055 | SUC-12 A1 | FR-22 | R1 created with a key, its answer lost | the same request with the same key | the first answer, to the byte, with `Idempotency-Replayed: true`. One rental is stored | automated |
| FT-056 | SUC-12 A2 | FR-22 | D2 refused with a key, whose category is then A | the same request with the same key; with a new key; with the first key 24 hours later | the first refusal, with `Idempotency-Replayed: true`, and nothing is stored; with a new key, 201; after 24 hours the request runs again | automated |
| FT-057 | SUC-12 A3 | FR-22 | the first request with a key failed with 500 | the same request with the same key | 201, with no `Idempotency-Replayed`. One rental is stored | automated |
| FT-058 | SUC-12 A4 | FR-22 | R1 created with no key, its answer lost | the same request again; then the rentals of D1 are asked for | 409, "Driver already has an active rental"; the list has R1 | automated |
| FT-059 | SUC-12 E1 | FR-22 | D1 and M1 free | a rental with an empty key; with a tab inside the key; with a key of 256 characters | 400, "The header Idempotency-Key must have one value of 1 to 255 characters, with no control character". Nothing is stored | automated |
| FT-060 | SUC-12 E2 | FR-19 | nothing stored | a rental with no field | 400, each in its field, all together: "Motorcycle ID is required" and "Plan is required: Days7, Days15, Days30, Days45 or Days50". Nothing is stored | automated |
| FT-061 | SUC-12 E3 | FR-17 | D1 and D3 registered, M1 free | D1 rents M1 and sends also a `driverId`: the id of D3; a text that is not an id | 201, and the rental is of D1. D3 has none | automated |
| FT-062 | SUC-12 E4 | FR-17 | D2, M1 free | D2 rents M1 | 409, "Driver cannot rent. Only drivers with CNH type A or AB are allowed". Nothing is stored | automated |
| FT-063 | SUC-12 E5 | FR-17, FR-21 | D1 with an active rental; or free, and 12 requests at the same moment | D1 rents another motorcycle; the 12 ask for one each | 409, "Driver already has an active rental", for all but one. One active rental is stored | automated |
| FT-064 | SUC-12 E6 | FR-17 | D3 with no rental, no motorcycle with the unknown id | D3 rents it | 404, "Motorcycle not found". Nothing is stored | automated |
| FT-065 | SUC-12 E7 | FR-17, FR-21 | M1 rented to D1; or free, and 12 drivers at the same moment | D3 rents M1; the 12 ask for M1 | 409, "Motorcycle is not available", for all but one. One active rental is stored | automated |
| FT-066 | SUC-12 E8 | FR-21 | M1 free, and held by another request that does not end | D1 rents M1 | 409, "The motorcycle was changed or deleted by another request. Read it again and repeat the operation". Nothing is stored | automated |
| FT-067 | SUC-12 E9 | FR-20 | D1 with no photo, M1 free | D1 rents M1 | 409, "The photo of your driving licence was not received. Send it before renting", and no rental is stored | automated |
| FT-068 | SUC-12 E10 | FR-22 | the first request with a key still running | the same request with the same key | 409, "The first request with this Idempotency-Key is still running. Try again in a moment", with `Retry-After`. One rental is stored when the first ends | automated |
| FT-069 | SUC-12 E11 | FR-22 | R1 created with a key | another motorcycle with the same key | 422, "This Idempotency-Key was already used with another request. Use a new key for a new request". The only rental is R1, and the first request repeated still gets its answer | automated |
| FT-070 | SUC-12 E12 | FR-22 | the process stopped after R1 was saved and before its answer was kept | the same request with the same key, 59 seconds later; 60 seconds later; then the rentals of D1 are asked for | 409, "The first request with this Idempotency-Key is still running. Try again in a moment"; then 409, "Driver already has an active rental". One rental is stored, and the list has it | automated |
| FT-071 | SUC-12 E13 | FR-17 | a person signed in who is not a driver, M1 free | they rent M1; they rent the unknown id | 409, "Register as a driver before renting". Nothing is stored | automated |

### SUC-13 See one's own rentals

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-072 | SUC-13 main | FR-27, FR-33 | D1 with two rentals returned and then R1, active | the rentals of D1 are asked for | the three, newest first, with the total of 3, each with its status | automated |
| FT-073 | SUC-13 A1 | FR-27 | R1 active; R1 returned on 20 June 2030 | R1 is asked for by its id | active, from 11 to 18 June; completed, returned on 20 June, with 100.00 for the extra days and 310.00 in total | automated |
| FT-074 | SUC-13 A2 | FR-27 | D1 registered, with no rental | the rentals of D1 are asked for | an empty list with the total of 0, and not 404 | automated |
| FT-075 | SUC-13 A3 | FR-27 | D1 with five rentals | pages 1, 2 and 3 are asked for, two in a page | two, two and one, each rental once, with the total of 5 in each page | automated |
| FT-076 | SUC-13 E1 | FR-27 | no rental has the unknown id; R1 of D1 | D3 asks for each by its id | 404, "Rental not found" | automated |
| FT-077 | SUC-13 E2 | FR-27 | D3 signed in, R1 of D1, no driver with the unknown id | D3 asks for the rentals of D1; for the ones of the unknown id | 404, "Driver not found", the same for both | automated |

### SUC-14 Simulate a return

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-078 | SUC-14 main | FR-23, FR-33 | R1 active | a return on 15 June 2030 is simulated | 4 days used, 120.00 for them, a penalty of 18.00, no extra charge and 138.00 in total, with "Early return detected. A penalty of R$ 18.00 will be applied." R1 is still active, with no final amount | automated |
| FT-079 | SUC-14 A1 | FR-23 | a rental of 7 days; one of 15 days | a return after 4 days is simulated; after 10 days | a penalty of 20% of the 3 days left, 18.00, and 138.00 in total; of 40% of the 5 days left, 56.00, and 336.00 in total | automated |
| FT-080 | SUC-14 A2 | FR-23 | rentals of 30, 45 and 50 days | a return after 20, 35 and 40 days is simulated | no penalty; 440.00, 700.00 and 720.00 in total, with "Early return detected. No penalty will be applied; the days used are charged." | automated |
| FT-081 | SUC-14 A3 | FR-23 | R1 active | a return on 18 June 2030 is simulated | no penalty, no extra charge and 210.00 in total, with "Return on expected date. No additional charges." | automated |
| FT-082 | SUC-14 A4 | FR-23 | R1 active | a return on 20 June 2030 is simulated | an extra charge of 100.00, 50.00 for each of the two days, and 310.00 in total, with "Late return detected. An additional fee of R$ 100.00 will be applied." | automated |
| FT-083 | SUC-14 A5 | FR-23 | rentals of 7, 15, 30, 45 and 50 days that start on 11 June 2030 | a return on 11 June is simulated | 1 day used; 66.00, 184.80, 22.00, 20.00 and 18.00 in total | automated |
| FT-084 | SUC-14 E1 | FR-25 | R1 active | a simulation with no date; with a null date | 400, and in the field `returnDate`, "Return date is required" | automated |
| FT-085 | SUC-14 E2 | FR-23 | no rental has the unknown id; R1 of D1 | D3 simulates a return of each | 404, "Rental not found" | automated |
| FT-086 | SUC-14 E3 | FR-23 | R1 returned | a return of R1 is simulated | 409, "Rental is not active" | automated |
| FT-087 | SUC-14 E4 | FR-25 | R1 active | a return on 10 June 2030 is simulated, the day before the start | 409, "Return date cannot be before the rental start date" | automated |
| FT-088 | SUC-14 E5 | FR-23 | R1 active | a return on 8 April 7506 is simulated, the first day whose amount no rental can hold; on the day before it | 400, and in the field `returnDate`, "Return date is too far in the future"; the day before is answered | automated |

### SUC-15 Return a motorcycle

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-089 | SUC-15 main | FR-24, FR-33 | R1 active, today is 18 June 2030 | D1 returns M1 on 18 June, with an `Idempotency-Key` | R1 completed, with the date of 18 June and 210.00; M1 is available again; the platform asks the payment provider for the charge of 210.00 | automated |
| FT-090 | SUC-15 A1 | FR-24 | R1 active | a return on 15 June, on that day; on 18 June; on 20 June, on that day; on 11 June, on that day; on 11 June, on 10 June | 138.00; 210.00; 310.00; 66.00; 66.00, as in the simulation, and stored. A return registered before its day, as the ones on 18 June and on 10 June, charges the amount of the declared day | automated |
| FT-091 | SUC-15 A2 | FR-22 | R1 returned with a key, its answer lost | the same request with the same key | the first answer, to the byte, with `Idempotency-Replayed: true`. The rental is returned once | automated |
| FT-092 | SUC-15 A3 | FR-22 | a return of R1 on 20 June 2030 refused with a key, today being 10 June | R1 is returned on 18 June with a new key; then the first request is repeated with its key, and again 24 hours later | the first refusal, with `Idempotency-Replayed: true`, and nothing changes; after 24 hours the request runs again | automated |
| FT-093 | SUC-15 A4 | FR-22 | the first return with a key failed with 500 | the same request with the same key | R1 is completed, once, with no `Idempotency-Replayed` | automated |
| FT-094 | SUC-15 A5 | FR-24, FR-26 | R1 returned with no key, its answer lost | the same request again; then the rentals of D1 are asked for | 409, "Rental is not active"; the list has R1, completed | automated |
| FT-095 | SUC-15 E1 | FR-22 | R1 active | a return with an empty key; with a tab inside the key; with a key of 256 characters | 400, "The header Idempotency-Key must have one value of 1 to 255 characters, with no control character". Nothing is stored | automated |
| FT-096 | SUC-15 E2 | FR-25 | R1 active | a return with no date; with a null date | 400, and in the field `returnDate`, "Return date is required". R1 is still active | automated |
| FT-097 | SUC-15 E3 | FR-24 | no rental has the unknown id; R1 of D1 | D3 returns each | 404, "Rental not found". Nothing is stored, and R1 stays active | automated |
| FT-098 | SUC-15 E4 | FR-24, FR-26 | R1 returned; or an active rental of 15 days and 12 returns at the same moment, each on another day | R1 is returned again; the 12 are sent | 409, "Rental is not active", for all but one. The amount stored is the one of the return accepted | automated |
| FT-099 | SUC-15 E5 | FR-25 | R1 active, today is 10 June 2030 | a return on 10 June; on 9 June | 409, "Return date cannot be before the rental start date". R1 is still active | automated |
| FT-100 | SUC-15 E6 | FR-25 | R1 active, today is 21 June 2030 | a return on 20 June; on 18 June; on 11 June | 409, "Return date cannot be before today. Send today's date". R1 is still active | automated |
| FT-101 | SUC-15 E7 | FR-25 | R1 active, today is 10 June 2030; today is 21 June | a return on 19 June; on 22 June | 409, "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed". R1 is still active | automated |
| FT-102 | SUC-15 E8 | FR-22 | the first return with a key still running | the same request with the same key | 409, "The first request with this Idempotency-Key is still running. Try again in a moment", with `Retry-After`. One return is stored | automated |
| FT-103 | SUC-15 E9 | FR-22 | R1 returned with a key | a return on another date with the same key | 422, "This Idempotency-Key was already used with another request. Use a new key for a new request". Nothing new is stored | automated |
| FT-104 | SUC-15 E10 | FR-22 | the process stopped after the return was saved and before its answer was kept | the same request with the same key, 59 seconds later; 60 seconds later; then the rentals of D1 are asked for | 409, "The first request with this Idempotency-Key is still running. Try again in a moment"; then 409, "Rental is not active". One return is stored, and the list shows R1 completed | automated |

### SUC-16 Follow the payment of a rental

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-105 | SUC-16 main | FR-28, FR-29 | R1 just returned, 210.00 to pay | D1 stays on the screen of the return | "waiting for payment", and then "payment confirmed" with no reload, when the provider confirms the charge that the platform asked for | partly automated: the screen asks every 5 s (#70, step 1); the screen says "waiting for payment" and "payment confirmed" with a capital first letter; the screen that listens to the live channel is planned (#70) |
| FT-106 | SUC-16 A1 | FR-29 | R1 waiting for payment, and the live connection dropped | the provider confirms, and then the application reconnects | the screen reads the current state again and shows R1 as paid | partly automated: the screen asks every 5 s (#70, step 1); reading again when the live channel reconnects is planned (#70) |
| FT-107 | SUC-16 E1 | FR-28 | R1 returned, and a confirmation that never arrives | D1 looks at R1 | R1 is still waiting for payment, and the platform asks the provider for the same charge again each hour | automated |
| FT-120 | SUC-16 E2 | FR-28 | R1 active, and a provider that refuses the charges | D1 returns M1; the provider accepts charges again; D1 rents M1 again and returns it | the payment of R1 is refused after one request, nobody asks for it again, R1 stays completed, and the new rental is created and charged | automated |

### SUC-17 Receive the confirmation of a payment

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-108 | SUC-17 main | FR-28 | R1 returned and waiting for payment | the provider sends a signed event that says R1 was paid | the event is acknowledged, R1 is paid, the id of the event is recorded, and D1 is told | automated |
| FT-109 | SUC-17 A1 | FR-28 | the event of R1 applied; or R1 waiting for payment | the same event arrives again; twice at the same moment | both are acknowledged, and R1 is marked as paid once | automated |
| FT-110 | SUC-17 A2 | FR-28 | R1 already paid | another event says that R1 was paid | R1 is not changed again | automated |
| FT-111 | SUC-17 A3 | FR-28 | R1 waiting for payment, and a receiver that fails; that takes too long | the provider sends the event | it sends the event again, waiting longer each time, and stops when it is acknowledged | automated |
| FT-112 | SUC-17 E1 | FR-28 | R1 waiting for payment | an event of R1 with a signature that is not valid | 400, "The event was refused: its signature or its time is not valid", and R1 is still waiting for payment | automated |
| FT-113 | SUC-17 E2 | FR-28 | R1 waiting for payment | an event of R1 with a valid signature, older than the tolerance of 5 minutes | 400, "The event was refused: its signature or its time is not valid", and R1 is still waiting for payment | automated |
| FT-114 | SUC-17 E3 | FR-28 | no rental has the unknown id | a signed event says that it was paid | 204, nothing is changed, and the provider stops sending it | automated |
| FT-121 | SUC-17 E4 | FR-28 | R1 waiting for payment, 210.00 due | a signed event says that R1 was paid with one cent less; with one more; in another currency | 204, R1 is still waiting for payment, and an Error in the log says both amounts | automated |

### SUC-18 See changes without refreshing

| Case | Flow | Requirement | Given | When | Then | State |
|---|---|---|---|---|---|---|
| FT-115 | SUC-18 main | FR-29 | D1, D3 and an administrator signed in, each with the application open | R1 is paid; M2 is rented; the motorcycle of the cutoff year is registered | D1 sees the payment of R1, and D3 does not; both drivers see M2 leave the list; the administrator sees the new notification. No page is reloaded | partly automated: the payment, the motorcycle and the notification appear while each screen asks every 5 s (#70, step 1), and what the live channel tells; the screen that listens to it is planned (#70) |
| FT-116 | SUC-18 A1 | FR-29 | D3 with the list of motorcycles open, and the live connection dropped | M2 is rented, and then the application reconnects | the list is read again and does not have M2 | partly automated: the screen asks every 5 s (#70, step 1); reading again when the live channel reconnects is planned (#70) |
| FT-117 | SUC-18 E1 | FR-29 | no token; a token that is not valid | a connection to the live channel | refused, and no event is received | automated |
| FT-118 | SUC-18 E2 | FR-29 | D1 signed in | D1 asks for the events of the administrator | refused, and no notification is received | automated |

## 7. The shared refusals

What any request can receive is in section 3 of the [system use cases](system-use-cases.md). It belongs to no flow, so it has no case. One row for each row there, with the test that proves it or the case that covers it.

| Status | Sentence | Proved by |
|---|---|---|
| 400 | by field, … | `EveryEndpointTests.A_body_that_is_not_the_one_of_the_endpoint_is_answered_in_the_shape_with_every_field_that_is_wrong` (integration), `EveryEndpointTests.An_address_in_a_wrong_format_is_answered_400_and_never_500` (integration), `ListPagesTests.A_page_or_a_size_out_of_range_is_refused_with_the_sentences_of_the_notifications` (integration) |
| 401 | "Sign in to do this. If you had signed in, sign in again: your session may have ended." | FT-007, and for every endpoint `AuthorizationMatrixTests.Each_row` (integration) |
| 403 | "Your account is not allowed to do this. Use an account with the right role." | FT-008, and for every endpoint `AuthorizationMatrixTests.Each_row` (integration) |
| 400 | "The request has no body: … | `RequestMistakeTests.A_body_that_is_not_an_object_is_told_what_to_send` (integration), `ErrorAnswerTests.A_request_that_the_server_could_not_read_keeps_the_status_of_the_server_and_not_its_words` (unit) |
| 404 | "There is nothing at this address" | `EveryEndpointTests.An_address_that_does_not_exist_is_answered_404_in_the_shape` (integration), `StartupTests.Swagger_is_served_outside_Development_only_when_its_flag_is_on` (integration), which has the sentence |
| 405 | "This address does not accept this method" | `EveryEndpointTests.A_method_that_no_endpoint_accepts_is_answered_405_in_the_shape` (integration) |
| 404 | the sentence of the use case | FT-017, FT-064; also for the record of another driver, FT-040, FT-046, FT-076, FT-077, FT-085, FT-097 and FT-119, compared whole by `CrossDriverTests.What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist` (integration) |
| 413 | "The request body is too large" | `EveryEndpointTests.A_body_over_the_limit_is_answered_413_by_every_endpoint_that_takes_one` (integration), `RequestLimitTests.A_json_body_over_the_limit_is_answered_413_and_nothing_is_stored` (integration) |
| 415 | "This type of content is not accepted: …" | `RequestMistakeTests.A_body_of_another_type_is_answered_415` (integration) |
| 429 | "Too many requests. Try again in … seconds" | `EveryEndpointTests.A_client_over_the_limit_is_answered_429_by_every_endpoint` (integration), `RequestLimitTests.A_client_over_the_limit_is_answered_429_with_Retry_After_and_is_served_again_after_the_window` (integration) |
| 500 | "An error occurred while processing your request" | `ErrorStatusTests.With_the_database_unreachable_a_list_and_a_read_by_id_answer_500_with_no_internal_detail` (integration), `ErrorStatusTests.With_the_database_unreachable_a_sign_up_answers_500_with_no_internal_detail` (integration); with the keys of the provider unread, FT-010 |
| no answer | none | `IdempotencyTests.When_the_client_gives_up_the_operation_ends_and_its_whole_answer_is_kept` (integration), and FT-024, FT-033, FT-042, FT-055, FT-058, FT-091 and FT-094 for the request repeated |

## 8. Tests that prove the cases

The tests are in `MotorcycleRental/tests/MotorcycleRental.UnitTests` and `MotorcycleRental/tests/MotorcycleRental.IntegrationTests`. The project is said because four class names exist in both. The ones of the project `web` are in `web/src/app`, named by their file and title. An issue that renames one of these tests changes this table.

| Test | Project | Cases |
|---|---|---|
| `ApiDocumentTests.The_example_of_each_request_is_accepted_and_the_answer_has_the_fields_of_its_schema` | integration | FT-022, FT-041, FT-042 |
| `ApiDocumentTests.The_success_of_each_operation_has_the_schema_of_what_it_answers` | integration | FT-022 |
| `AvailableAndPlansTests.A_motorcycle_whose_rental_was_returned_is_listed_again` | integration | FT-050, FT-052, FT-089 |
| `AvailableAndPlansTests.A_motorcycle_with_an_active_rental_is_not_listed_but_the_others_are` | integration | FT-052 |
| `AvailableAndPlansTests.The_plan_a_driver_is_shown_is_the_plan_the_rental_charges` | integration | FT-054 |
| `AvailableAndPlansTests.The_plans_are_the_five_of_the_domain_with_the_values_the_rental_uses` | integration | FT-049, FT-050 |
| `AvailableAndPlansTests.With_no_motorcycle_registered_the_available_list_is_empty` | integration | FT-050 |
| `BirthDateTests.The_day_before_the_18th_birthday_a_birth_date_sent_in_each_form_is_refused_on_its_field` | integration | FT-032 |
| `BusinessDayTests.A_rental_starts_on_the_next_day_of_the_zone_of_the_business_and_its_dates_have_no_offset` | integration | FT-073 |
| `BusinessDayTests.The_plans_say_the_dates_of_a_rental_made_today_in_the_zone_of_the_business` | unit | FT-053 |
| `BusinessDayTests.The_plans_start_on_the_next_day_of_the_zone_of_the_business` | integration | FT-053 |
| `ChargeRequestTests.A_charge_refused_for_good_is_not_asked_again_and_the_driver_can_rent` | integration | FT-120 |
| `ChargeRequestTests.A_return_is_charged_with_nobody_calling_anything` | integration | FT-089 |
| `ConcurrencyTests.A_rental_asked_while_the_first_photo_is_being_saved_is_refused_and_accepted_afterwards` | integration | FT-067 |
| `ConcurrencyTests.A_rental_does_not_wait_for_a_photo_being_replaced` | integration | FT-054 |
| `ConcurrencyTests.Requests_together_with_no_photo_are_all_refused` | integration | FT-067 |
| `ConcurrencyTests.Many_drivers_asking_for_one_motorcycle_at_the_same_moment_get_exactly_one_rental` | integration | FT-054, FT-065 |
| `ConcurrencyTests.One_company_or_licence_number_signed_up_many_times_at_the_same_moment_is_stored_once` | integration | FT-033, FT-034 |
| `ConcurrencyTests.One_driver_asking_for_many_motorcycles_at_the_same_moment_gets_exactly_one_rental` | integration | FT-054, FT-063 |
| `ConcurrencyTests.A_sign_up_that_waits_for_another_of_the_same_person_answers_as_if_it_had_come_after` | integration | FT-036 |
| `ConcurrencyTests.One_person_signed_up_many_times_at_the_same_moment_is_one_driver` | integration | FT-036 |
| `ConcurrencyTests.One_plate_registered_many_times_at_the_same_moment_is_stored_once_and_the_others_are_refused` | integration | FT-024 |
| `ConcurrencyTests.One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once` | integration | FT-094, FT-098 |
| `CreateDriverRequestValidatorTests.A_company_number_of_one_repeated_digit_is_not_valid` | unit | FT-032 |
| `CreateMotorcycleRequestValidatorTests.A_year_before_1900_or_after_next_year_is_refused` | unit | FT-023 |
| `CrossDriverTests.A_driver_reaches_everything_that_is_theirs` | integration | FT-037, FT-074 |
| `CrossDriverTests.An_attempt_on_another_driver_changes_nothing` | integration | FT-046, FT-097 |
| `CrossDriverTests.What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist` | integration | FT-040, FT-046, FT-076, FT-077, FT-085, FT-097, FT-119 |
| `DriverIdentityTests.A_driver_finds_their_registration_with_the_sign_in_alone` | integration | FT-037, FT-038 |
| `DriverIdentityTests.A_driver_id_that_is_sent_is_ignored` | integration | FT-061 |
| `DriverIdentityTests.A_person_who_is_a_driver_is_told_so_at_a_second_sign_up` | integration | FT-036 |
| `DriverIdentityTests.A_rental_is_of_who_signed_in` | integration | FT-054 |
| `DriverIdentityTests.A_repeated_sign_up_is_told_the_person_is_a_driver_and_the_registration_can_be_read` | integration | FT-036 |
| `DriverIdentityTests.A_sign_up_stores_who_signed_in_and_answers_a_code_made_by_the_platform` | integration | FT-029 |
| `DriverIdentityTests.An_identifier_that_is_sent_is_ignored` | integration | FT-035 |
| `DriverIdentityTests.Who_is_not_a_driver_is_told_to_register_before_renting` | integration | FT-071 |
| `DriverIdentityTests.Who_is_not_registered_finds_none` | integration | FT-040 |
| `DriverSignUpTests.A_driver_stored_with_other_digits_is_read_and_goes_on_renting` | integration | FT-037, FT-038 |
| `DriverSignUpTests.A_driver_who_signs_up_is_stored_and_can_be_read_back` | integration | FT-029, FT-037 |
| `DriverSignUpTests.A_registered_number_is_refused_with_or_without_punctuation` | integration | FT-031, FT-034 |
| `DriverSignUpTests.A_registered_number_written_in_other_digits_is_refused_on_its_field` | integration | FT-032 |
| `DriverSignUpTests.A_second_driver_with_the_same_company_number_is_refused` | integration | FT-033 |
| `DriverSignUpTests.A_sign_up_with_each_known_category_is_stored_with_it` | integration | FT-030 |
| `ErrorStatusTests.A_photo_of_an_unknown_driver_still_answers_404` | integration | FT-046 |
| `ErrorStatusTests.A_rental_of_an_unknown_motorcycle_still_answers_404` | integration | FT-064 |
| `ErrorStatusTests.An_unknown_id_still_answers_404` | integration | FT-017, FT-040, FT-076, FT-085, FT-097 |
| `EventDeliveryTests.An_event_that_is_not_acknowledged_is_sent_again_waiting_longer_each_time_and_then_stops` | unit | FT-111 |
| `EventDeliveryTests.It_stops_when_the_event_is_acknowledged` | unit | FT-111 |
| `EveryEndpointTests.An_upload_with_no_file_or_with_a_file_that_is_not_a_photo_is_answered_in_the_shape` | integration | FT-047 |
| `IdempotencyTests.A_claim_whose_process_died_is_given_to_the_next_request_after_its_time` | integration | FT-070, FT-104 |
| `IdempotencyTests.A_failure_is_not_stored_and_the_same_key_runs_again` | integration | FT-057, FT-093 |
| `IdempotencyTests.A_key_is_forgotten_24_hours_after_the_first_request` | integration | FT-056, FT-092 |
| `IdempotencyTests.A_key_of_a_return_used_with_another_date_is_refused_and_the_first_answer_is_kept` | integration | FT-103 |
| `IdempotencyTests.A_key_used_with_another_body_is_refused_and_the_first_answer_is_kept` | integration | FT-069, FT-103 |
| `IdempotencyTests.A_malformed_key_is_refused_and_nothing_runs` | integration | FT-059, FT-095 |
| `IdempotencyTests.A_refusal_for_the_missing_photo_is_kept_under_its_key` | integration | FT-067 |
| `IdempotencyTests.A_refusal_is_forgotten_24_hours_after_and_the_request_runs_again` | integration | FT-056 |
| `IdempotencyTests.A_rental_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list` | integration | FT-070 |
| `IdempotencyTests.A_repeated_rental_gets_the_first_answer_and_there_is_one_rental` | integration | FT-055 |
| `IdempotencyTests.A_repeated_request_gets_the_first_refusal_even_after_its_cause_is_gone` | integration | FT-056 |
| `IdempotencyTests.A_repeated_return_gets_the_first_refusal_even_after_the_rental_was_returned` | integration | FT-092 |
| `IdempotencyTests.A_repeated_return_gets_the_first_settlement` | integration | FT-089, FT-091 |
| `IdempotencyTests.A_return_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list` | integration | FT-104 |
| `IdempotencyTests.A_return_that_failed_with_500_runs_again_with_the_same_key` | integration | FT-093 |
| `IdempotencyTests.A_return_with_a_malformed_key_is_refused_and_nothing_runs` | integration | FT-095 |
| `IdempotencyTests.One_return_sent_many_times_at_the_same_moment_with_one_key_is_settled_once` | integration | FT-102 |
| `IdempotencyTests.The_first_request_with_a_key_is_answered_as_today_and_its_answer_is_stored` | integration | FT-054 |
| `IdempotencyTests.While_the_first_request_runs_a_repeated_one_is_told_to_wait` | integration | FT-068, FT-102 |
| `IdempotencyTests.While_the_first_return_runs_a_repeated_one_is_told_to_wait` | integration | FT-102 |
| `IdempotencyTests.Without_a_key_nothing_is_stored_and_a_repeated_rental_is_refused_as_today` | integration | FT-058 |
| `LicencePhotoNameTests.A_photo_is_stored_under_a_name_the_server_made_with_the_extension_sent` | unit | FT-041 |
| `LicencePhotoNameTests.A_photo_of_another_format_or_with_no_extension_is_refused_and_nothing_is_stored` | unit | FT-047 |
| `LicencePhotoReadingTests.A_driver_with_no_photo_or_whose_photo_is_not_in_the_container_is_told_so` | integration | FT-119 |
| `LicencePhotoReadingTests.The_driver_and_the_administrator_read_the_bytes_that_were_sent_at_the_address_of_the_answer` | integration | FT-037, FT-119 |
| `LicencePhotoReadingTests.Who_may_not_read_the_photo_is_not_told_whether_there_is_one` | integration | FT-119 |
| `LicencePhotoUploadTests.A_content_that_is_not_of_the_format_of_the_name_is_refused_and_the_previous_photo_stays` | integration | FT-047 |
| `LicencePhotoUploadTests.A_name_with_path_segments_stays_in_the_folder_of_the_driver` | integration | FT-041 |
| `LicencePhotoUploadTests.A_photo_of_a_driver_removed_meanwhile_is_refused_and_removes_itself` | integration | FT-048 |
| `LicencePhotoUploadTests.A_photo_of_each_format_is_stored_in_the_container_and_the_database_keeps_only_its_name` | integration | FT-041 |
| `LicencePhotoUploadTests.A_photo_over_the_limit_does_not_touch_the_previous_one` | integration | FT-045 |
| `LicencePhotoUploadTests.A_photo_saved_after_another_of_the_same_driver_is_refused_and_removes_only_itself` | integration | FT-048 |
| `LicencePhotoUploadTests.A_photo_that_was_not_stored_does_not_let_the_driver_rent` | integration | FT-067 |
| `LicencePhotoUploadTests.A_photo_whose_answer_was_lost_lets_the_driver_rent` | integration | FT-054 |
| `LicencePhotoUploadTests.The_registration_says_whether_the_photo_was_received` | integration | FT-039 |
| `LicencePhotoUploadTests.A_photo_sent_again_removes_the_previous_one_and_none_of_another_driver` | integration | FT-042 |
| `ListPagesTests.A_page_beyond_the_end_is_an_empty_list_with_the_total` | integration | FT-014 |
| `ListPagesTests.A_plate_that_is_not_accepted_and_a_wrong_page_are_told_together` | integration | FT-018 |
| `ListPagesTests.A_rented_motorcycle_is_in_no_page_of_the_available_ones` | integration | FT-049 |
| `ListPagesTests.Each_rental_of_the_list_has_the_model_and_the_plate_of_its_own_motorcycle` | integration | FT-072 |
| `ListPagesTests.The_available_motorcycles_come_by_model_and_then_by_plate` | integration | FT-049 |
| `ListPagesTests.The_filter_by_plate_works_with_pages_and_its_total_counts_what_it_found` | integration | FT-013, FT-014 |
| `ListPagesTests.The_motorcycles_come_by_plate_and_a_rented_one_is_among_them` | integration | FT-012 |
| `ListPagesTests.The_rentals_of_a_driver_come_newest_first` | integration | FT-072 |
| `ListPagesTests.The_rentals_of_a_driver_come_newest_first_with_the_status_of_each` | integration | FT-072 |
| `ListPagesTests.Walking_the_pages_returns_every_row_once_in_the_order_of_the_list` | integration | FT-012, FT-015, FT-049, FT-051, FT-075 |
| `ListPagesTests.With_no_parameters_the_first_page_has_the_default_size_and_the_total` | integration | FT-012, FT-072 |
| `ListPagesTests.With_nothing_stored_the_list_is_empty_with_a_total_of_zero` | integration | FT-074 |
| `LiveAccessTests.The_address_of_another_role_does_not_open` | integration | FT-118 |
| `LiveAccessTests.With_no_good_token_nothing_opens` | integration | FT-117 |
| `LiveNotificationTests.A_notification_that_the_worker_stores_reaches_the_administrator_and_no_driver` | integration | FT-028, FT-115 |
| `LiveUpdatesTests.A_motorcycle_rented_and_returned_is_told_to_every_driver_without_who_rented_it` | integration | FT-052, FT-115 |
| `LiveUpdatesTests.The_confirmation_of_a_payment_reaches_its_driver_in_every_open_page_and_nobody_else` | integration | FT-108, FT-115 |
| `MotorcycleNotificationTests.A_motorcycle_of_the_cutoff_year_produces_one_stored_notification_and_its_event_is_marked_as_sent` | integration | FT-022 |
| `MotorcycleNotificationTests.With_the_broker_stopped_a_registration_succeeds_and_its_notification_appears_after_the_broker_returns` | integration | FT-022 |
| `MotorcyclePlateTests.A_plate_in_small_letters_or_with_spaces_is_registered_and_kept_in_capitals` | integration | FT-016, FT-020 |
| `MotorcyclePlateTests.A_plate_is_changed_in_any_case_and_with_spaces` | integration | FT-016 |
| `MotorcyclePlateTests.A_plate_out_of_the_formats_is_refused_on_both_paths` | integration | FT-023 |
| `MotorcycleRegistrationTests.A_registered_motorcycle_is_stored_with_its_event_and_can_be_read_back` | integration | FT-016, FT-019 |
| `MotorcycleRegistrationTests.A_second_motorcycle_with_the_same_plate_is_refused_and_leaves_no_event` | integration | FT-024 |
| `MotorcycleRegistrationTests.Two_motorcycles_may_have_the_same_identifier` | integration | FT-021 |
| `NotificationEndpointWithBrokerTests.A_motorcycle_of_the_cutoff_year_registered_through_the_api_is_listed_as_a_notification` | integration | FT-028 |
| `NotificationListingTests.A_page_beyond_the_end_is_an_empty_list_with_the_total` | integration | FT-026 |
| `NotificationListingTests.Five_notifications_are_read_in_two_pages_with_the_same_total` | integration | FT-027 |
| `NotificationListingTests.The_newest_notification_comes_first_with_the_motorcycle_data_kept_in_the_event` | integration | FT-025 |
| `NotificationListingTests.With_nothing_stored_the_list_is_empty_with_the_default_paging` | integration | FT-026 |
| `PaymentConfirmationTests.Another_amount_or_an_unknown_rental_changes_nothing_and_says_which` | integration | FT-114, FT-121 |
| `PaymentEventReceiverTests.Another_amount_or_currency_is_acknowledged_and_is_an_error_with_the_two_amounts` | unit | FT-121 |
| `PaymentSimulatorTests.A_receiver_that_fails_gets_the_event_again_until_it_acknowledges` | integration | FT-111, FT-114 |
| `PaymentSimulatorTests.A_receiver_that_takes_too_long_or_whose_answer_is_lost_gets_the_same_event_again` | integration | FT-111 |
| `PaymentWebhookFailureTests.A_confirmation_whose_answer_was_lost_is_acknowledged_when_repeated` | integration | FT-109, FT-110 |
| `PaymentWebhookTests.A_signed_event_marks_the_rental_as_paid` | integration | FT-108 |
| `PaymentWebhookTests.An_event_of_another_amount_is_acknowledged_and_the_rental_still_waits` | integration | FT-121 |
| `PaymentWebhookTests.An_event_of_no_payment_is_acknowledged_and_changes_nothing` | integration | FT-114 |
| `PaymentWebhookTests.An_event_out_of_the_tolerance_is_refused_and_changes_nothing` | integration | FT-113 |
| `PaymentWebhookTests.An_event_that_is_not_well_signed_is_refused_and_changes_nothing` | integration | FT-112 |
| `PaymentWebhookTests.Another_event_of_a_paid_rental_changes_nothing` | integration | FT-110 |
| `PaymentWebhookTests.One_event_delivered_many_times_at_the_same_moment_is_applied_once_and_all_are_acknowledged` | integration | FT-109 |
| `PaymentWebhookTests.The_same_event_again_changes_nothing` | integration | FT-109 |
| `PaymentWebhookWithSimulatorTests.A_charge_is_confirmed_by_the_simulator_and_the_rental_is_paid` | integration | FT-108 |
| `PaymentWebhookWithSimulatorTests.A_confirmation_that_never_arrives_leaves_the_rental_waiting_and_the_charge_is_asked_for_again` | integration | FT-107 |
| `PaymentWebhookWithSimulatorTests.The_simulator_delivering_twice_or_out_of_order_pays_once` | integration | FT-109 |
| `PlateChangeRaceTests.A_rental_does_not_wait_for_ever_for_a_motorcycle_that_another_request_keeps` | integration | FT-066 |
| `ProviderFailureTests.A_new_key_is_refused_once_and_then_read_and_a_second_change_waits_for_the_interval` | integration | FT-011 |
| `ProviderFailureTests.With_no_key_the_answer_is_500_until_the_provider_is_back_with_no_restart` | integration | FT-010 |
| `ProviderFailureTests.With_the_keys_in_memory_the_API_serves_while_the_provider_is_down` | integration | FT-005 |
| `RefusalSentenceTests.A_photo_of_a_driver_removed_while_it_is_saved_is_told_that_the_driver_changed` | integration | FT-048 |
| `RefusalSentenceTests.A_photo_sent_while_another_photo_of_the_driver_is_saved_is_told_that_the_driver_changed` | integration | FT-048 |
| `RentalFlowTests.A_driver_with_no_photo_is_refused_and_rents_after_sending_it` | integration | FT-067 |
| `RentalFlowTests.A_driver_with_category_B_cannot_rent` | integration | FT-030, FT-062 |
| `RentalFlowTests.A_rental_of_7_days_starts_tomorrow_costs_210_and_is_stored_as_active` | integration | FT-054, FT-073 |
| `RentalFlowTests.An_active_rental_of_a_driver_with_no_photo_is_returned_and_the_next_one_refused` | integration | FT-067 |
| `RentalFlowTests.A_return_2_days_late_charges_310_and_completes_the_rental` | integration | FT-073, FT-090 |
| `RentalFlowTests.A_return_on_the_first_day_answers_and_stores_what_its_simulation_said` | integration | FT-078, FT-080, FT-083, FT-090 |
| `RentalFlowTests.A_return_repeated_with_no_key_is_refused_and_the_list_shows_the_rental_completed` | integration | FT-094 |
| `RentalFlowTests.A_return_with_no_date_is_refused_and_the_rental_stays_active` | integration | FT-084, FT-096 |
| `RentalFlowTests.A_second_return_on_another_day_is_refused_and_the_first_amount_stays` | integration | FT-098 |
| `RentalFlowTests.A_simulated_return_shows_the_amount_and_stores_nothing` | integration | FT-078, FT-079, FT-081, FT-082 |
| `RentalFlowTests.Each_creation_gives_the_address_where_its_record_is_read` | integration | FT-019, FT-029, FT-054 |
| `RentalFlowTests.The_amounts_of_a_simulated_return_add_up_to_the_final_amount` | integration | FT-078 |
| `RentalFlowTests.The_simulation_of_a_returned_rental_is_refused` | integration | FT-086 |
| `RentalFlowTests.With_several_rules_broken_the_client_is_told_about_the_driver_before_the_motorcycle` | integration | FT-062 to FT-065, FT-067, FT-071 |
| `RentalPeriodTests.A_plan_made_today_starts_tomorrow_and_ends_after_its_days` | unit | FT-053 |
| `RentalPlanCatalogTests.Each_plan_has_its_days_daily_rate_and_penalty_rate` | unit | FT-049 |
| `RentalPricingTests.A_rental_is_returned_only_once` | unit | FT-086, FT-094, FT-098 |
| `RentalPricingTests.Each_plan_has_its_daily_rate_and_total` | unit | FT-049, FT-054 |
| `RentalPricingTests.Early_return_on_the_15_day_plan_charges_days_used_plus_40_percent_of_the_unused` | unit | FT-079 |
| `RentalPricingTests.Early_return_on_the_30_45_and_50_day_plans_has_no_penalty` | unit | FT-080 |
| `RentalPricingTests.Early_return_on_the_7_day_plan_charges_days_used_plus_20_percent_of_the_unused` | unit | FT-078, FT-079 |
| `RequestLimitTests.A_photo_of_the_largest_size_is_accepted` | integration | FT-041 |
| `RequestLimitTests.A_photo_over_the_limit_is_answered_413_and_nothing_is_stored` | integration | FT-045 |
| `RequestMistakeTests.A_form_that_cannot_be_read_is_told_what_to_send` | integration | FT-044 |
| `RequestMistakeTests.A_motorcycle_and_a_rental_with_nothing_are_told_every_required_field_at_once` | integration | FT-023, FT-060 |
| `RequestMistakeTests.A_motorcycle_with_a_plate_and_a_year_not_accepted_is_told_both_and_not_stored` | integration | FT-023 |
| `RequestMistakeTests.A_photo_that_was_not_sent_is_told_by_its_field` | integration | FT-043 |
| `RequestMistakeTests.A_sign_up_with_nothing_is_told_every_required_field_at_once` | integration | FT-032 |
| `RequestMistakeTests.A_sign_up_with_three_values_not_accepted_is_told_all_and_not_stored` | integration | FT-032 |
| `RequestMistakeTests.Mistakes_of_different_kinds_are_all_in_one_answer_and_a_wrong_format_is_not_also_called_missing` | integration | FT-032 |
| `RequestMistakeTests.The_mistakes_of_a_body_with_repeated_fields_are_all_told` | integration | FT-023 |
| `ReturnDateFloorTests.A_late_rental_returned_with_a_date_before_today_is_refused_and_stays_active` | integration | FT-100 |
| `ReturnDateFloorTests.A_return_is_refused_or_charged_by_its_date_and_the_day_of_the_business` | integration | FT-054, FT-089, FT-090, FT-099 to FT-101 |
| `ReturnDateFloorTests.A_simulated_return_answers_as_before_whatever_the_day_of_the_business` | integration | FT-081, FT-082, FT-087 |
| `ReturnDateTests.A_return_dated_the_day_before_the_start_is_refused_with_an_hour_too` | integration | FT-087 |
| `ReturnDateTests.The_return_and_the_later_read_answer_the_same_return_date` | integration | FT-073 |
| `ReturnMessageTests.An_amount_in_a_message_is_in_reais_whatever_the_language_of_the_machine` | unit | FT-078 |
| `ReturnMessageTests.An_early_return_with_no_penalty_is_told_as_early` | unit | FT-080 |
| `TokenTests.A_role_taken_away_is_worth_until_the_next_token` | integration | FT-009 |
| `TokenTests.A_token_that_does_not_say_who_is_refused` | integration | FT-007 |
| `TokenTests.A_token_that_is_not_good_is_refused` | integration | FT-004, FT-007 |
| `TokenTests.With_another_role_the_answer_is_403` | integration | FT-001, FT-008 |
| `TokenTests.With_no_token_the_answer_is_401` | integration | FT-007 |
| `ValuesTheDatabaseRefusesTests.A_null_character_in_the_filter_by_plate_is_told_by_the_name_of_the_filter` | integration | FT-018 |
| `ValuesTheDatabaseRefusesTests.The_simulation_of_a_return_so_late_that_its_amount_does_not_fit_is_told_by_its_date_and_the_day_before_is_accepted` | integration | FT-088 |
| `auth.interceptor.spec.ts: a 403 after a renewal shows that the account may not, because the role was taken away` | web | FT-009 |
| `auth.interceptor.spec.ts: a renewal with no answer puts the person out, once for the requests that wait, and gives each its 401` | web | FT-010 |
| `auth.interceptor.spec.ts: on a 401 renews the token and repeats the same request once` | web | FT-004 |
| `auth.interceptor.spec.ts: sends the token to the API` | web | FT-001 |
| `auth.interceptor.spec.ts: several 401 together make one renewal, and each request is repeated` | web | FT-004 |
| `available.spec.ts: UT-055 takes the rented one away and says it, with the plan kept, until it is back` | web | FT-052, FT-115 |
| `available.spec.ts: UT-056 keeps the list and says that the updates stopped, until a question is answered with the list of now` | web | FT-116 |
| `confirm.spec.ts: UT-058 shows the motorcycle, the plan, its days and amounts, and sends nothing` | web | FT-053 |
| `guards.spec.ts: an administrator opens each address of the administrator, and none of the driver` | web | FT-001 |
| `notification-list.spec.ts: UT-024 puts the new one on top and says how many came since the read of the person` | web | FT-028, FT-115 |
| `oidc-provider.spec.ts: renews with the refresh token, and opens no frame` | web | FT-004 |
| `oidc-provider.spec.ts: signs out at the provider with the ID token as the hint and the address to come back to` | web | FT-003 |
| `payment.spec.ts: UT-099 says that it waits, with the amount and the sentence of the simulation, and asks after 5 seconds` | web | FT-105 |
| `payment.spec.ts: UT-100 says that it was confirmed at the next question, with no reload, and asks nothing more` | web | FT-105, FT-115 |
| `payment.spec.ts: UT-101 shows the confirmation that came while the updates were stopped` | web | FT-106 |
| `session.spec.ts: signing out clears the person, the mark and the return address before the provider is asked, once` | web | FT-003 |
| `shell.spec.ts: "Sign out" shows at once that the person signed out, with nothing of the role` | web | FT-003 |
| `shell.spec.ts: UT-105 the menu of the administrator` | web | FT-001 |

## 9. Issues that should receive cases

The owner approved this list on 2026-12-30 (PA-96 of the [progress page](milestone-2/roadmap-andamento.md)), and each issue has one line with the link of this page and the names of its cases. An issue receives a case when the case names it, or when it is the screen of the use case and a person can meet the flow there.

| Issue | Cases | Why |
|---|---|---|
| #70 | FT-028, FT-052, FT-105 to FT-107, FT-115, FT-116 | Shows the payment and the live changes |

Cases that no screen issue receives: FT-002, FT-005 to FT-011, FT-016, FT-017, FT-038, FT-040, FT-044, FT-046, FT-059, FT-061, FT-069, FT-074 to FT-077, FT-085, FT-095, FT-097, FT-103, FT-109, FT-110, FT-112 to FT-114, FT-117, FT-118, FT-119, FT-120, FT-121

The first eight are of the identity provider and of the API. The others need a request that a screen does not send (an id that does not exist, a key that is not valid or used twice, a token of somebody else, an event of the payment provider) or a page the screens do not have (one motorcycle by its id, the history of the rentals, the photo shown back). They stay proved, or to be proved, at the level of the API.

### Missing tests of what exists

None. #323 wrote the tests that this list had (PA-95, decided by the owner on 2026-12-30), and with them the ones of the sentences of 405 and 415 (section 7).

Proved in part only because the rest is planned: FT-028, FT-052, FT-105, FT-106, FT-115, FT-116

## 10. Traceability

Counts by identifier: FT 121

Counts: cases: 121; main flows: 15; alternative flows: 46; exceptions: 60; automated: 111; automated and checked by a script: 2; partly automated: 6; no test: 0; planned: 0; checked by a script: 2; partly checked by a script: 0; tests: 200; requirements with a case: 29; requirements with no case: 5.

### System use cases to cases

| System use case | Cases |
|---|---|
| SUC-01 | FT-001 to FT-011 |
| SUC-02 | FT-012 to FT-018 |
| SUC-03 | FT-019 to FT-024 |
| SUC-04 | FT-025 to FT-028 |
| SUC-08 | FT-029 to FT-036 |
| SUC-09 | FT-037 to FT-040, FT-119 |
| SUC-10 | FT-041 to FT-048 |
| SUC-11 | FT-049 to FT-053 |
| SUC-12 | FT-054 to FT-071 |
| SUC-13 | FT-072 to FT-077 |
| SUC-14 | FT-078 to FT-088 |
| SUC-15 | FT-089 to FT-104 |
| SUC-16 | FT-105 to FT-107, FT-120 |
| SUC-17 | FT-108 to FT-114, FT-121 |
| SUC-18 | FT-115 to FT-118 |

### Functional requirements to cases

| Requirement | Cases |
|---|---|
| FR-01 | FT-019 to FT-021, FT-023 |
| FR-02 | FT-020, FT-024 |
| FR-03 | FT-012 to FT-018 |
| FR-04 | no case: SUC-05 is not detailed. Proved by `PlateChangeRaceTests` and `MotorcyclePlateTests` (integration) |
| FR-05 | no case: SUC-06 is not detailed. Proved by `ReadWithoutRentalsTests` and `ErrorStatusTests` (integration) |
| FR-06 | FT-019, FT-022 |
| FR-07 | no case: SUC-07 is not detailed. Proved by `MotorcycleNotificationTests` (integration) |
| FR-08 | no case: SUC-07 is not detailed. Proved by `MotorcycleNotificationTests` and `NotificationConcurrencyTests` (integration) |
| FR-09 | FT-025 to FT-028 |
| FR-10 | FT-029, FT-030, FT-032, FT-035, FT-036 |
| FR-11 | FT-031 to FT-034 |
| FR-12 | FT-037 to FT-040, FT-119 |
| FR-13 | FT-041, FT-043 to FT-048 |
| FR-14 | FT-042 |
| FR-15 | FT-049 to FT-052 |
| FR-16 | FT-049, FT-050, FT-053 |
| FR-17 | FT-054, FT-061 to FT-065, FT-071 |
| FR-18 | FT-054 |
| FR-19 | FT-054, FT-060 |
| FR-20 | FT-067 |
| FR-21 | FT-063, FT-065, FT-066 |
| FR-22 | FT-055 to FT-059, FT-068 to FT-070, FT-091 to FT-093, FT-095, FT-102 to FT-104 |
| FR-23 | FT-078 to FT-083, FT-085, FT-086, FT-088 |
| FR-24 | FT-089, FT-090, FT-094, FT-097, FT-098 |
| FR-25 | FT-084, FT-087, FT-096, FT-099 to FT-101 |
| FR-26 | FT-094, FT-098 |
| FR-27 | FT-072 to FT-077 |
| FR-28 | FT-105, FT-107 to FT-114, FT-120, FT-121 |
| FR-29 | FT-105, FT-106, FT-115 to FT-118 |
| FR-30 | FT-001 to FT-006, FT-010, FT-011 |
| FR-31 | FT-001, FT-007 to FT-009 |
| FR-32 | FT-012, FT-019, FT-025 |
| FR-33 | FT-029, FT-037, FT-041, FT-049, FT-054, FT-072, FT-078, FT-089 |
| FR-34 | no case: SUC-19 is not detailed. The trace of one request is proved by `TelemetryTests` (#41), the one of a registration up to its notification, with no failed attempt to send, by `EventTraceTests` (#42, #350), and the trace of a request for a charge, found by the id of the rental, by `ChargeRequestTests` (#350); finding the traces by an id is checked by hand, by the [evidence of #43](milestone-2/043-follow-a-rental/result.md) |

### Medium and low risks

The high risks are in section 4 of the [test plan](test-plan.md). These are the others whose requirement is functional.

| Risk | Cases |
|---|---|
| RK-17 | no case: its use case is not detailed (SUC-07) |
| RK-18 | FT-055 to FT-058, FT-068 to FT-070, FT-091 to FT-093, FT-102 to FT-104 |
| RK-19 | FT-106, FT-115, FT-116 |
| RK-24 | FT-089, FT-090 |
| RK-25 | no case: its use case is not detailed (SUC-07) |
| RK-26 | FT-024 |
| RK-30 | FT-020, FT-032 |
| RK-31 | no case: its use case is not detailed (SUC-05) |
| RK-34 | FT-012, FT-015, FT-049, FT-051, FT-072, FT-075 |
| RK-35 | FT-032 |
| RK-39 | FT-080 |
| RK-53 | FT-022. That the worker runs after the start of the stack is checked by `MotorcycleRental/smoke-test.sh` |
| RK-76 | no case: it is about what leaves the process, which nobody sees in an answer. Proved by `TelemetryPrivacyTests`, `TelemetryTests` and `WorkerTelemetryTests` (integration) |
| RK-57 | FT-005, FT-010 |
| RK-60 | FT-097: to everybody the rental of a driver with no person is one of somebody else. That nobody reaches or claims such a driver is proved by `DriverIdentityTests.A_driver_stored_with_no_person_is_read_by_the_administrator_only_and_claimed_by_nobody` (integration) |
| RK-63 | FT-119 |
| RK-68 | FT-003. That no token is in a storage of the browser is proved by `oidc-provider.spec.ts: keeps no token in localStorage or sessionStorage, at any step` (web) |
| RK-72 | FT-012, FT-019, FT-029, FT-032. That the screen and the API say the same of each field is checked by `docs/milestone-2/033-admin-motorcycles/evidence/browser.mjs` (C3) and, for the driver, `docs/milestone-2/035-driver-sign-up/evidence/browser.mjs` (B3), by hand |
| RK-73 | FT-120. That the administrator sees the charges that wait is proved by `ChargeStateEndpointTests` (integration) |
| RK-74 | FT-003. That a failed renewal leads to the sign-in with no screen left to wait for it is proved by `session-end.spec.ts: the screen is left, and the renewal answers %s: the sign-in is shown` (web) |
| RK-75 | FT-112, FT-113. That the two sides of the local stack have the same secret is checked by `MotorcycleRental/smoke-test.sh` |
| RK-83 | FT-019, FT-029, FT-054, the three requests of a screen that store something. What the screen says when no answer comes is proved by the tests of `web/` (UT-068, `web/src/app/rental/confirm.spec.ts`) and by the browser check of #36 |
| RK-84 | FT-078, FT-089, the simulation and the return, which take the date of the field. What the field does while it is typed in, which no answer of the API shows, is proved by `return.spec.ts: does not write back what is being typed` (web) and by R10 of the browser check of #37 |
| RK-85 | FT-115, the pages that are open at the same time. That one that does not read is closed and holds nobody is proved by `LiveUpdatesTests.A_client_that_stops_reading_holds_nobody_and_loses_its_connection` (integration) |
