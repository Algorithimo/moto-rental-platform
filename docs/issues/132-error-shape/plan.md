# Issue #132: plan

Approach of the issue: **bdd+tdd**, specification by example. The scenarios come first, one kind of mistake at a time; each becomes a test seen failing before the code. The decisions on the shape and on the status codes are in [ADR 0007](../../adr/0007-error-shape-and-status-codes.md).

## How it is today, and after

| | Today (`main` at `c1f17a9`) | After |
|---|---|---|
| Shape of a refusal | Two: the envelope of the application (`success`, `errors` as a list) and the validation shape of the framework (`title`, `errors` by field). A route that does not exist, a wrong method and a wrong media type have a third or an empty body | One, everywhere: problem details (RFC 9457), `application/problem+json`, with `errors` by field when the mistake is in a field and `detail` when it is not |
| Who writes it | `BaseController`, `ErrorHandlingMiddleware`, `RateLimiting`, `RequestSizeMiddleware`, `DriversController` and the framework, each its own | One class, `Errors/ErrorAnswer.cs` |
| A value in a wrong format | "The JSON value could not be converted to MotorcycleRental.Application..., Path, LineNumber, BytePositionInLine", under `$.birthDate`, plus "The request field is required" | `errors.birthDate`: what is accepted |
| Several mistakes | In rounds: first the format of the first wrong field, then the framework, then the validators, and the birth date last | All in one answer |
| Status codes | A creation 200, every refusal 400 | A creation 201, a mistake in the request 400, a business refusal 409 |

## Behaviour

Every refusal below has the one shape.

**The fields of a body**

1. **Field missing.** Given a sign-up with `{}`, when it is sent, then 400 and `errors` names the six required fields at once, the birth date included, each with one message.
2. **Wrong format.** Given `birthDate: "10/05/1995"`, then 400 and `errors.birthDate` says a date is written `yyyy-MM-dd`; there is no `request` key, no class name, no namespace, no `$.` and no position.
3. **Value not allowed.** Given `cnhType: "C"` or `plan: "Days10"`, then 400 and the field comes with the list of the accepted values.
4. **A number where a name is documented.** Given `plan: "7"`, `plan: 7` or `cnhType: 0`, then 400 with the same list. Two names in one text (`"A, B"`) are refused in the same way.
5. **Mistakes of different kinds together.** Given one field missing, one in a wrong format, one not allowed and one refused by a validator, then all four are in one answer, and the field in a wrong format is not also called required.
6. **All-zero id.** Given `motorcycleId` with only zeros, then 400 and `errors.motorcycleId` says it is not the id of anything, not that it is missing. Given no `motorcycleId`, then it is required.
7. **Missing return date.** Given `{}` on `simulate-return` or `return`, then 400 and `errors.returnDate` is required.
8. **Names in another case.** Given `BIRTHDATE` in the request, then it is read as today, and a mistake in it is reported as `birthDate`, the documented name.

**The body itself**

9. **No body, a body that is not JSON, a JSON array, `null`.** Then 400 with a `detail` that says what to send.
10. **A body in another media type.** Then 415.

**The address**

11. **An id in a route that is not an id.** Then 400 and `errors.id` says the format of an id.
12. **A query parameter that is not a number** (`page=abc`). Then 400 and `errors.page`.
13. **An address that does not exist, a method it does not accept.** Then 404 and 405.

**Refusals and failures**

14. **Unknown id.** Then 404, with the message of today in `detail`.
15. **Business refusal.** Then 409, with the message of today in `detail`, with no internal code before it.
16. **The system cannot do the work.** Then 500 with a generic sentence; the text of the exception only in Development, a stack trace never.
17. **Body too large, too many requests.** Then 413 and 429 (with `Retry-After`), as today.

**Values only the database refuses** (PA-9)

18. **A NUL character** in an identifier, a name, a model, a plate or a filter. Then 400 naming the field.
19. **A return date so far away that the amount does not fit its column.** Then 400 and `errors.returnDate`; the last day that fits is accepted.
20. **A text longer than its column.** Then 400 naming the field (exists; kept by a test at the boundary).

**What is right**

21. **A creation.** Then 201, the body of today, and `Location` with the address where the record is read.
22. **An amount in a message** is written `R$ 18.00`, whatever the language of the machine.

**Over all endpoints**

23. Given every endpoint that the API has, when it is called with what it cannot accept, then the refusal has the one shape and tells nothing internal. The endpoints are discovered, so a new one is covered the day it is added.
