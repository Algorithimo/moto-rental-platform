# Client session on the document (criterion 3 of #133)

Session of 2026-12-27 on the code of bab5b92: a new agent with no access to the source, 49 requests. It ran outside the
container of the client agent of #59, against a local API and worker with a database and a virtual host of their own, under
the same charter with `curl` only. Some calls that joined several commands were denied by the permission mode, and the
agent repeated them one by one. The request bodies the report names are not kept here.

## Compared with the first session

The [first session](../../059-client-agent/evidence/03-first-session-report.md) reported what the document did not say in
its findings 4.7 (fees not explained, and the currency shown as a placeholder), 4.8 (the start on the next day said nowhere
beforehand) and 4.14 (the document leaves out most of what a customer needs). None of the three appears in this one, which
is criterion 3 of the issue. The other half of the old 4.8, that there is no way to cancel, is reported again (4.6 below).

This session was run before the corrections listed in [result.md](../result.md), with the triage of each finding.

---

The report of the agent, as written:

# Exploratory session report

## 1. Session

- **Role:** driver (admin steps done only as far as needed)
- **Base URL:** http://127.0.0.1:5071
- **Requests made:** 49 HTTP requests, all with `curl` (limit: 60)
- **Date of the session:** 2026-12-27, about 19:07–19:09 in America/Sao_Paulo
- **Request bodies:** saved in `report/bodies/`; the file names below refer to that folder
- **Data left on the service:** 2 motorcycles, 3 drivers (`EXP-DRV-1` to `EXP-DRV-3`), 1 completed rental, and 1 **active** rental of the 2024 motorcycle (`7e4fd0d4-32ef-4a9a-a759-4c17f2d99fdd`), created to test renting without a photo

## 2. Steps completed

All six steps were completed, with one caveat on step 3.

| Step | Done | Request | Result |
|---|---|---|---|
| 1. Register two motorcycles | Yes | `POST /api/admin/motorcycles` (`m1.json`, year 2023; `m2.json`, year 2024) | 201, 201 |
| 2. Sign up (company number, category A) | Yes | `POST /api/drivers` (`d-ok.json`) | 201, driver `d66e7982-…` |
| 3. Send the licence photo | Yes, **but not with a real photo** | `POST /api/drivers/d66e7982-…/cnh-image`, `file=@fake.png` (a text file) | 200. No real image was sent, so a genuine PNG or BMP upload was not tested |
| 4. Rent the first motorcycle, 7 days | Yes | `POST /api/rentals` (`r-first.json`) | 201, rental `b40a9019-…`, start 2026-12-28, expected end 2027-01-04, total 210 |
| 5a. Cost three days early (2027-01-01) | Yes | `POST /api/rentals/b40a9019-…/simulate-return` | 200, 120 + penalty 18 = **138** |
| 5b. Cost on the expected day (2027-01-04) | Yes | same | 200, **210** |
| 5c. Cost two days late (2027-01-06) | Yes | same | 200, 210 + 100 = **310** |
| 5d. Return | Yes (dated 2027-01-04) | `POST /api/rentals/b40a9019-…/return` | 200, `Completed`, final 210 |
| 6. Records about the 2024 motorcycle | Yes | `GET /api/admin/notifications` | 200, one notification with identifier, model, plate, year and time |

The three amounts match the published rules of the 7-day plan.

## 3. Where I got stuck

Nothing blocked the path.

The one limitation is on my side: I did not produce a real image file to upload. Only the refusal of wrong uploads and the acceptance of a fake `.png` were observed.

## 4. What was confusing

Ordered by how much a customer could be hurt.

### 4.1 A return can be registered for a future day, before the rental has started

- **Request:** on 2026-12-27, `POST /api/rentals/b40a9019-…/return` with `{"returnDate":"2027-01-04"}`
- **Answer:** 200, `"status":"Completed"`, `"finalAmount":210.00`. `GET /api/motorcycles/available` then listed the motorcycle again.
- **Why a customer would stumble:** the rental was to start on 2026-12-28. A driver who wants to see or schedule a return, and calls `return` instead of `simulate-return`, is charged and loses the rental. The documentation says it cannot be undone, and says nothing about future dates being accepted.

### 4.2 A mistyped year is accepted and priced in millions

- **Request:** `POST /api/rentals/b40a9019-…/simulate-return` with `{"returnDate":"2207-01-04"}`
- **Answer:** 200, `"finalAmount":3287360.00`, "An additional fee of R$ 3287150.00 will be applied."
- **Why a customer would stumble:** nothing questions the date. Given 4.1, the same typo on `return` would presumably close the rental with that amount and could not be undone. I did **not** send it to `return`.

### 4.3 A text file is accepted as the photo of the driving licence

- **Request:** `POST /api/drivers/d66e7982-…/cnh-image` with `file=@fake.png`, whose content is `this is not an image`
- **Answer:** 200, "CNH image updated successfully"
- **Why a customer would stumble:** a driver who attaches a broken or wrong file is told it worked. The documentation says the type is "told by the extension of its name", so this is as written, but the owner ends up without a licence photo.

### 4.4 A motorcycle can be rented without any licence photo

- **Request:** `POST /api/rentals` (`r-nophoto.json`), for a category A driver with `cnhImageUrl: null`
- **Answer:** 201, rental created
- **Why a customer would stumble:** "From the first motorcycle to the return" lists the photo as step 3, before renting, so it reads as required. The "Who may rent" list does not mention it. One of the two is misleading.

### 4.5 A start date sent by the driver is silently ignored

- **Request:** `POST /api/rentals` with `"startDate":"2027-01-10"` (`r-first.json`)
- **Answer:** 201, `"startDate":"2026-12-28T00:00:00"`, "Rental created successfully"
- **Why a customer would stumble:** they believe the rental begins on 10 January, and it begins tomorrow. The documentation says the request does not choose the date, and the schema has `additionalProperties: false`, so a refusal would be expected.

### 4.6 Returning on the start day costs R$ 42 for zero days, and there is no way to cancel

- **Requests:** `simulate-return` with `2026-12-28` gave 200, `"totalDays":0`, `"finalAmount":42.0000`. With `2026-12-27` (today) it gave 409, "Return date cannot be before the rental start date".
- **Why a customer would stumble:** someone who rented by mistake a minute ago cannot cancel. The cheapest way out shown is 20% of the plan. The published operations have no cancellation, although the status `Cancelled` exists.

### 4.7 A repeated sign-up names only the company number

- **Request:** `POST /api/drivers` (`d-ok.json`) sent twice
- **Answer:** 409, `"detail":"CNPJ already exists"`
- **Why a customer would stumble:** the identifier and licence number were also taken. Someone who changes only the CNPJ would expect to succeed and be refused again (not tried). The message also does not say that they are probably signed up already, or how to get their id (`GET /api/drivers/by-identifier/{identifier}`).

### 4.8 Smaller points

- **Broken JSON:** `d-broken.json` gave 400, "The body is not valid JSON: send a JSON object with the fields". It does not say where the error is, and "with the fields" does not say which fields.
- **Amounts:** decimals vary between answers (`18.0000`, `138.0000`, `210.00`, `100`).

### What worked well

- Missing and badly formatted fields were all reported together, per field, with the accepted format or values (400 on `empty.json`, `d-badfmt.json`, `r-bad.json`).
- Refusals for underage sign-up, category B, second active rental, rented motorcycle, second return and simulation after return each said what was wrong.
- `Idempotency-Key` behaved as documented: replay with `Idempotency-Replayed: true` on rent and return, and 422 when the key was reused with another body.

## 5. Open questions

1. Should a return be accepted for a day that has not arrived yet, or before the rental starts?
2. Is there a limit for how late a return date can be?
3. Can a rental be cancelled before it starts, and at what cost?
4. Is the licence photo required to rent? Does anyone check that it is a real photo of a licence?
5. Can the driver choose the start date?
6. The 45-day and 50-day plans both cost R$ 900. Is that intended?
7. What happens if the driver returns the motorcycle late but sends an earlier date? The request takes the date from the caller, and I saw nothing that checks it against the actual day.
