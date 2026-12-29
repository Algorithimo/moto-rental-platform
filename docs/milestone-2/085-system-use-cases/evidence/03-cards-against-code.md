# V6: each detailed card against what it was written from

Filled by the writer on 2026-12-29, on the code of `6465db5`; the reviewer checks it. Paths under `MotorcycleRental/src/`; `Services`, `Validators` are of the application, `Controllers`, `Idempotency`, `Limits`, `Errors` of the API. A text of an issue is the one on GitHub on that day.

| Card | Opened | Compared | Difference found and corrected |
|---|---|---|---|
| SUC-01 | ADR 0003; #27, #28, #32 | steps, token life, lost role, provider down | The plan left how a sign-in ends to #28; the record already gives five minutes and a renewal. A3, E4 and E5 say it |
| SUC-02 | `MotorcyclesController`, `MotorcycleService`, `MotorcycleRepository` | order of the list, filter, 404, 400 of the plate | none |
| SUC-03 | `MotorcyclesController`, `MotorcycleService`, `CreateMotorcycleRequestValidator`, `Motorcycle`, `UniqueViolations` | order of the refusals, what is stored | none |
| SUC-04 | `NotificationsController`, `NotificationService`, `MotorcycleEventRepository`; #34 | newest first, pages | none |
| SUC-08 | `DriversController`, `DriverService`, `CreateDriverRequestValidator`, `Driver`, `DocumentDigits`, `UniqueViolations`; ADR 0003 | order: fields, company number, licence, identifier; digits only | The plan left the status of a second sign-up to #29; the record says 409. E5 says it |
| SUC-09 | `DriversController`, `DriverService`, `DriverRepository`; #29, #57 | 404 by id and by identifier, no endpoint for "my" record | none |
| SUC-10 | `DriversController`, `DriverService`, `RequestSizeMiddleware`, `LimitSettings`, `LicencePhotoFormats`, `ErrorAnswer`; #24 | order: file, size, driver, format, conflict | The form that cannot be read (400) and the two sentences of 413 are in the card |
| SUC-11 | `AvailableMotorcyclesController`, `RentalsController`, `MotorcycleRepository`, `RentalService`; #36 | order of the list, what the plans bring | none |
| SUC-12 | `RentalsController`, `RentalService`, `CreateRentalRequestValidator`, `Driver`, `Motorcycle`, `Rental`, `RentalRepository`, `UnitOfWork`, `UniqueViolations`, `ForeignKeyViolations`, `IdempotencyMiddleware`, `IdempotencyKey`, `IdempotencySettings`; ADR 0003; #57 | order of the refusals, deletion at the same moment (404), the key | The invalid key (400, E1) was not in the facts of the plan; the driver not registered (409, E13) is in the record |
| SUC-13 | `RentalsController`, `RentalService`, `RentalRepository`; #29, #36, #37; threat model question 7, D150 | newest first, empty list, 404 | The 404 of `GET /api/rentals/{id}` was not in the facts of the plan; the list of another driver (E2) was missing |
| SUC-14 | `RentalService`, `Rental`, `SimulateReturnRequestValidator`; #37 | order of the refusals, the amount no column holds, nothing stored | none |
| SUC-15 | `RentalService`, `Rental`, `ProcessReturnRequestValidator`, `UnitOfWork`, `IdempotencyMiddleware`; #303, #70 | order: start, today, last day; two at once; the key | The invalid key (400, E1) |
| SUC-16 | #66, #67, #68, #70; threat TM-50 | planned steps | The plan said #68 decides the statuses of the webhook; #66 does ("expected response codes") |
| SUC-17 | #66, #67, #68 | planned events and refusals | The same: statuses and tolerance are of #66 |
| SUC-18 | #66, #69, #70 | who receives what, refusals, reconnection | none |

The texts of #27, #41 to #43, #57, #66 and #303, which the plan had not read, were read before SUC-01, SUC-12, SUC-15, SUC-16 and SUC-19.
