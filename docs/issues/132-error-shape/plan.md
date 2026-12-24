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

## Test plan

Order: the tests that exist are first made to read refusals through one helper (`Support/Refusals.cs`), still green with the old shape; the helper then asks for the new shape and the suite goes red; then one group of scenarios at a time.

| Scenario | Test (integration, unless said) | Seen red |
|---|---|---|
| 1 | `RequestMistakeTests`: `A_sign_up_with_nothing_...`, `A_motorcycle_and_a_rental_with_nothing_...` | `02` |
| 2, 3, 4 | `RequestMistakeTests`: `A_field_of_a_sign_up_in_a_wrong_format_...`, `A_plan_that_is_not_one_of_the_documented_names_...`, `A_year_that_is_not_a_whole_number_...` | `02` |
| 5 | `RequestMistakeTests`: `Mistakes_of_different_kinds_are_all_in_one_answer_...` | `02` |
| 6 | `RequestMistakeTests`: `An_id_of_zeros_is_not_called_missing_...`; unit `CreateRentalRequestValidatorTests` | `02` |
| 7 | `RequestMistakeTests`: `A_return_date_in_a_wrong_format_...`; the missing date in `RentalFlowTests` (#130) | `01`, `02` |
| 8 | `RequestMistakeTests`: `A_field_written_in_another_case_...`, `A_name_that_is_not_a_field_...` | `02` |
| 9, 10 | `RequestMistakeTests`: `A_body_that_is_not_an_object_...`, `A_body_of_another_type_is_answered_415` | `02` |
| 11, 12 | `RequestMistakeTests`: `A_value_of_the_address_in_a_wrong_format_...`, `A_wrong_id_in_the_address_and_a_wrong_field_...` | `02` |
| 13 | `EveryEndpointTests`: `An_address_that_does_not_exist_...`, `A_method_that_no_endpoint_accepts_...` | `04` (break) |
| 14, 15 | `ErrorStatusTests`, `ConcurrencyTests`, `ForeignKeyConflictTests`, `RentalFlowTests`; unit `ErrorAnswerTests`, `BaseControllerTests` | `01` |
| 16 | `EveryEndpointTests`: `With_the_database_unreachable_...`; unit `ErrorAnswerTests` | `04` (break) |
| 17 | `RequestLimitTests` | `01` |
| 18, 19, 20 | `ValuesTheDatabaseRefusesTests` | `03` |
| 21 | `MotorcycleRegistrationTests`, `DriverSignUpTests`, `RentalFlowTests`, there also `Each_creation_gives_the_address_where_its_record_is_read` | `01`, `04` (break) |
| 22 | unit `ReturnMessageTests` | in the session: `¤18.00`, `$18.00`, `R$ 18,00` |
| 23 | `EveryEndpointTests` | `04` (break) |

The files `01` to `07` are in [evidence](evidence/). `04-broken-on-purpose.txt` shows what each deliberate break makes fail.

## Differences of the characterization

40 steps before and after: the schema, the stored rows and the start with no broker are identical. Of the answers, 24 changed, all intended:

| Class | Steps |
|---|---|
| Creation, 200 to 201, same body | register 2024, register 2023, sign up A, sign up B, rental of 7 days, rental asking to start in 30 days |
| Business refusal, 400 to 409, the same sentence now in `detail` | same plate, change to a plate in use, same company number, rental with licence B, driver with an active rental, delete one with a rental, process again, simulate and process before the start |
| Unknown id, still 404, envelope to problem details | get unknown |
| Mistake told by a validator, still 400, envelope to `errors` by field | invalid plate, under 18, photo that is a text file |
| Mistake told by the framework, still 400, now with the name of the field and what is accepted | motorcycle with missing fields, licence type C, plan of 10 days |
| Amount of a message, `R$ 18,00` to `R$ 18.00` | simulate 3 days early, simulate 2 days late |

The full comparison is in [05-characterization.diff](evidence/05-characterization.diff).

## Choices that the issue did not settle

| Choice | Other option |
|---|---|
| A return date before the start is a business refusal: 409 with `detail` | 400 on `returnDate` |
| An id in a wrong format in an address is 400 with `errors.id` | 404, with a constraint of the route |
| A simulation whose amount no column holds is refused like the return, by `returnDate` (it was 200) | Accept a simulation that the return would refuse |
| An invalid new plate, a company number of one repeated digit and a birth date more than 100 years ago are told by field, 400 (they were refusals of the domain) | 409 with `detail` |
| `title` is the name of the status and there is no `type` | An address that explains each kind of refusal |
| The sentence of a refusal is the one of before, also the four that say only "An error occurred while ..." | Rewrite the four |
| `/health` and `/health/ready` keep their plain text | The shape of a refusal for 503 |
| The log of a request states the status the client received (it said 200 for an exception): the two middlewares changed places | - |
| The schema of a refusal in the OpenAPI document is left to #133; only the status codes were corrected | Do it here |

Not run here: the smoke test of the image, which now expects 201, needs the development stack stopped; the pipeline runs it.
