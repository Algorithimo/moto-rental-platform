# Exploratory session: motorcycle rental, first-time customer

## 1. Session

- **Role:** driver (admin steps done only as far as needed)
- **Base URL:** `http://api:8080`
- **Date (server clock):** 2026-12-22
- **Requests made:** 53 HTTP requests, with `curl`
- **Credentials used:** none. The documentation describes no login, and every request, including `/api/admin/...`, was accepted without one.
- **Test files:** the only file uploaded successfully was a **text file renamed to `licence.png`**. No genuine PNG or BMP was sent.

### Most important findings

1. A text file is accepted as a driving licence photo (4.1).
2. A driver with no licence photo can rent (4.2).
3. A sign-up without a licence category is registered as category `A` (4.3).
4. A rental can be closed with a future return date, before it has even started (4.4).
5. Driver personal data can be read without any login (4.5).
6. The late-return breakdown does not add up (4.6).

## 2. Steps completed

| Step | Done? | Request | Result |
|---|---|---|---|
| 1. Register two motorcycles | Yes | `POST /api/admin/motorcycles` `{"identifier":"moto-expl-1","year":2023,"model":"Sport 160","plate":"EXP1A23"}`, then the same with `moto-expl-2`, `2024`, `EXP2B24` | 200, 200 |
| 2. Sign up as driver, category A | Yes | `POST /api/drivers` `{"identifier":"drv-main","name":"Ana Test","cnpj":"55666777000181","birthDate":"1995-05-10T00:00:00Z","cnhNumber":"52345678901","cnhType":"A"}` | 200 |
| 3. Send licence photo | Request succeeded, but with a non-image | `POST /api/drivers/aa939bad-…/cnh-image`, `file=@notes.txt;filename=licence.png;type=image/png` | 200 |
| 4. Rent first motorcycle, 7 days | Yes | `POST /api/rentals` `{"driverId":"aa939bad-…","motorcycleId":"8a89e7e5-…","plan":"7"}` | 200, `Days7`, total 210 |
| 5a. Quote 3 days early (12-27) | Yes | `POST /api/rentals/ef38c138-…/simulate-return` `{"returnDate":"2026-12-27T00:00:00Z"}` | 200, final 138 |
| 5b. Quote on expected day (12-30) | Yes | same, `2026-12-30T00:00:00Z` | 200, final 210 |
| 5c. Quote 2 days late (01-01) | Yes | same, `2027-01-01T00:00:00Z` | 200, final 310 |
| 5d. Return | Yes (dated 12-30, a future date) | `POST /api/rentals/ef38c138-…/return` `{"returnDate":"2026-12-30T00:00:00Z"}` | 200, `Completed`, final 210 |
| 6. Find what was recorded about the 2024 motorcycle | **No** | see section 3 | nothing beyond the registration data |

## 3. Where I got stuck

**Step 6: no record of the 2024 motorcycle could be found.** The documentation publishes no endpoint for events, notifications or history.

- `GET /api/admin/motorcycles/86d2d546-…` → 200, only id, identifier, year, model, plate, createdAt, updatedAt.
- `GET /api/admin/motorcycles?plate=EXP2B24` → 200, the same fields.
- `GET /api/admin/notifications` (my guess, not documented) → 404, empty body.
- `GET /api/admin/motorcycles/86d2d546-…/notifications` (my guess, not documented) → 404, empty body.

This does not show that nothing was recorded, only that I found no way to see it through HTTP.

**Not tested:** upload of a genuine PNG or BMP; whether a returned motorcycle can be rented again; plans other than 7 days; plate change and motorcycle deletion; repeating a motorcycle registration.

## 4. What was confusing

### 4.1 A text file is accepted as the licence photo
- **Request:** `POST /api/drivers/aa939bad-…/cnh-image` with a one-line text file named `licence.png`, declared `image/png`.
- **Answer:** 200, `"message":"CNH image updated successfully"`.
- The same file as `notes.txt` got 400 `Invalid image format. Only PNG and BMP are allowed`. The file's content was evidently not what was checked.
- **Why it matters:** a customer who sends a damaged or wrong file is told all is well.

### 4.2 Renting works without a licence photo
- **Request:** `POST /api/rentals` for driver `ff1e892d-…` (`cnhImageUrl: null`, never uploaded).
- **Answer:** 200, `Rental created successfully`.
- **Why it matters:** the customer cannot tell whether the photo is required at all.

### 4.3 Missing licence category becomes `A`
- **Request:** `POST /api/drivers` with every field except `cnhType`.
- **Answer:** 200, `"cnhType":"A"`.
- **Why it matters:** someone who holds only category B and skips the field is registered as allowed to ride. A driver registered as `B` is correctly refused a rental: 400 `Only drivers with CNH type A or AB are allowed`.

### 4.4 A future return date closes the rental immediately
- **Request:** on 2026-12-22, `POST /api/rentals/ef38c138-…/return` `{"returnDate":"2026-12-30T00:00:00Z"}`. The rental starts on 12-23.
- **Answer:** 200, `status: "Completed"`. The other rental was likewise closed with `2027-01-01` (200, late fee 100 recorded).
- **Why it matters:** a mistyped date ends the rental and fixes the charge. A second attempt gets 400 `Rental is not active`, and no documented endpoint undoes it.

### 4.5 Personal data is readable without login
- **Request:** `GET /api/drivers/by-identifier/drv-main`, no credentials.
- **Answer:** 200 with name, company number, birth date and licence number.
- **Why it matters:** anyone who can reach the service and guess an identifier can read them.

### 4.6 The late-return quote does not add up
- **Request:** `simulate-return` with `2027-01-01T00:00:00Z` on a 7-day rental.
- **Answer:** 200, `totalDays: 9, dailyRate: 30, baseAmount: 270, additionalAmount: 100, finalAmount: 310`.
- **Why it matters:** 270 + 100 is 370, not 310. The final amount matches 210 (7 days) + 100, so `baseAmount` seems to count the two late days that the total does not charge. A customer would expect to pay 370, or think they were charged wrongly.

### 4.7 Fees are not explained, and the currency is `¤`
- **Request:** `simulate-return` early and late.
- **Answer:** 200, `A penalty of ¤18.00 will be applied.` and `An additional fee of ¤100.00 will be applied.`
- **Why it matters:** `¤` is a placeholder symbol, not a currency. Neither the answer nor the documentation states the rule. 18 is 20% of the three unused days (90), and 100 looks like 50 per late day, but I had to work that out.

### 4.8 The rental starts tomorrow, and nobody says so beforehand
- **Request:** `POST /api/rentals` on 12-22 → 200, `startDate: 2026-12-23`.
- `POST …/return` with today, `2026-12-22T15:00:00Z` → 400 `Return date cannot be before the rental start date`.
- **Why it matters:** the request has no start date field and the documentation does not mention the rule. I found no way to cancel on the day of booking, other than closing with a future date.

### 4.9 A missing return date is reported as a date that is too early
- **Request:** `simulate-return` or `return` with `{}`.
- **Answer:** 400 `Return date cannot be before the rental start date`.
- **Why it matters:** the customer sent no date. The message should say `returnDate` is required.

### 4.10 Wrong formats produce internal, technical errors
- **Requests:** `birthDate: "10/05/1995"`, `cnhType: "C"`, `plan: "Days10"`, `returnDate: "30/12/2026"`.
- **Answer:** 400, for example `"request":["The request field is required."], "$.birthDate":["The JSON value could not be converted to MotorcycleRental.Application.DTOs.Driver.CreateDriverRequest. Path: $.birthDate | LineNumber: 0 | BytePositionInLine: 89."]`
- **Why it matters:** there is no `request` field to fill in, class names mean nothing to a customer, and neither the expected date format nor the allowed values are given.

### 4.11 Errors are reported in two shapes, and not all at once
- Some 400s use `{"title", "errors": {field: [...]}, "traceId"}`, others `{"success": false, "errors": ["..."]}`.
- `POST /api/drivers` with `{}` → 400 listing CNPJ, Name, CNHNumber and Identifier, but not birth date. `Birth date is required` appears only after those are filled in (400).
- **Why it matters:** clients must handle both shapes, and users fix errors in rounds.

### 4.12 An all-zero motorcycle id is reported as missing
- **Request:** `POST /api/rentals` with `motorcycleId: "00000000-0000-0000-0000-000000000000"` and no plan.
- **Answer:** 400 `Motorcycle ID is required`, `Invalid rental plan`.
- **Why it matters:** an id was sent. A missing plan is also called "invalid" without listing the choices.

### 4.13 The stored photo address does not work
- **Request:** `GET /temp-storage/cnh/aa939bad-…/licence.png` (the `cnhImageUrl` returned by the upload).
- **Answer:** 404, empty body.
- **Why it matters:** the customer cannot check what was stored. It may be deliberately private, but then the address is misleading, and `temp-storage` suggests the file may not be kept.

### 4.14 The documentation leaves out most of what a customer needs
`/swagger/v1/swagger.json` (200) has no descriptions or examples, no response body schemas for successful calls, no required fields, no accepted image types, no prices, no fee rules and no business rules (category A, age 18, one active rental). `cnpj`, `cnhNumber`, `cnhType` and `identifier` are never explained.

`plan: "7"` is accepted as `Days7` (200), although the documented values are `Days7`, `Days15`, `Days30`, `Days45`, `Days50`.

### What worked well
- Repeated sign-up: 400 `CNPJ already exists`. Reused licence number: 400 `CNH already exists`.
- Second rental by the same driver: 400 `Driver already has an active rental`. Taken motorcycle: 400 `Motorcycle is not available`.
- Under 18, short company number and short licence number are all reported together (400).
- A formatted company number (`66.777.888/0001-81`) is accepted and normalised (200).
- Unknown driver or rental: 404 with a clear message.

## 5. Open questions

1. Is the licence photo required before renting? Is anyone checking what was uploaded?
2. What are the prices for each plan, and the early and late fee rules? In which currency?
3. For a late return, should I pay 310 or 370?
4. When does a rental start? Can I cancel before then, and what does it cost?
5. Can I report a return date in the future? How do I correct a wrong one?
6. Who can see my personal data, and is there a login?
7. Where is my licence photo kept, and can I see it?
8. For the administrator: where can I see what was recorded about a 2024 motorcycle?

## Test data left behind

- Motorcycles `moto-expl-1`, `moto-expl-2`, `moto-expl-3`.
- Drivers `drv-main`, `drv-x6`, `drv-x7`, `drv-b`.
- Two rentals, both `Completed` with future return dates.
