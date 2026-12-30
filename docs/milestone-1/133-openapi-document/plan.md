# Issue #133: describe the API in its OpenAPI document

Approach: verification

## Practice

Verification, documentation by reader need, the approach of the issue. The reader has only `/swagger/v1/swagger.json` and
has to do each step of the happy path without guessing; the charter of the client agent
([charter](../../../MotorcycleRental/client-agent/charter.md)) is that path. The filters that write the document are code
with logic, so each was asked for by a test seen failing first.

## Alternatives considered

| Alternative | Why not |
|---|---|
| `[Required]` on the fields of the requests | It changes the validation and the error the API answers |
| Prices, sizes and formats typed in the comments | A change in the domain leaves the document wrong (break 6 of [evidence/08](evidence/08-broken-on-purpose.txt)) |
| Each action declaring all its refusals | The shape, 413, 415 and 429 are the same for every operation |
| A guide written outside the document | The reader has only the document; out of scope of the issue |

## How it is today, and after

| | Today (`main` at `60cdcbe`) | After |
|---|---|---|
| Descriptions | Comments in the code that never reach the document | The same comments, published |
| Required fields | None marked; every field nullable | Asked of the validators |
| Success | A status with no schema | The envelope with the type of `data` |
| Refusals | A status with no schema; 413 (of JSON), 415 and 429 not stated | Problem details, on every operation that answers them |
| Examples | None | One per JSON request, each accepted by the API |
| Rules | Learnt from the answers | Where the client meets them, with the numbers of the domain |

The counts are in [evidence/09-counts.md](evidence/09-counts.md).

## Design

One source for each thing:

| What | Source | How it reaches the document |
|---|---|---|
| Descriptions, examples | The comments of the actions, requests, answers and enumerations | The XML files of `Api`, `Application` and `Domain` |
| Prices, penalties, extra day, photo formats, sizes, time zone, date of the examples | `RentalPlanCatalog`, `LicencePhotoFormats`, `LimitSettings`, the clock | A comment writes `{{plans}}`; `DocumentFacts` fills it in at each reading. A name it does not know stops the document |
| Required fields | The validators | `RequestFields` asks which members refuse null or empty |
| Shape of the refusals, and 413, 415, 429 | ADR 0007 and the limits, the same for every operation | `RefusalDocumentation`; an action declares only refusals of its own |

Order of the filters: comments, idempotency (adds to the 409 and creates the 422), refusals (gives all a schema), facts
(fills in every text).

Choices inside the design:

- A date of a request has the format `date`, not `date-time`: it is what the refusal asks for (yyyy-MM-dd), and an
  example written so has to be valid for the schema. What the API reads does not change.
- 500 is stated once, in the overview, and not on each operation: no test proves it for every one.
- The document says that the photo is not required to rent (BR-18, divergence 4 of the process), because the code does not apply
  the rule; it says nothing of who may call what (BR-22), which the code does not apply either.
- What `DocumentFacts` does not name (the ages, the lengths of texts, the digit counts, the year 1900) is text in the comments,
  changed together with the rule it tells; no mechanism fills it.

## Verification list

| # | Check | Expected | Evidence |
|---|---|---|---|
| 1 | `ApiDocumentTests.Every_operation_parameter_field_and_answer_is_described` | Red with 115 silent places, then green | [01](evidence/01-red-descriptions.txt) |
| 2 | `ApiDocumentTests.Each_rule_is_stated_where_the_client_meets_it` | Red with 135 missing, then green; prices, formats and sizes are read from the domain and from settings changed by the test | [02](evidence/02-red-rules.txt) |
| 3 | `ApiDocumentTests.The_success_of_each_operation_has_the_schema_of_what_it_answers` (17), and the test that none is left out | Red for the 17, then green | [03](evidence/03-red-successes.txt) |
| 4 | `ApiDocumentTests.The_required_fields_of_each_request_are_the_ones_the_API_refuses_to_miss`, `A_date_of_a_request_is_a_day` | Red, then green; the API is sent an empty request, the validator is not read | [04](evidence/04-red-required.txt) |
| 5 | `ApiDocumentTests.Every_refusal_has_the_schema_of_the_problem_details_the_API_answers`, `EveryEndpointTests.The_document_of_the_API_states_the_status_codes_of_each_operation` (17) | Red, then green. The 413 and the 429 of every endpoint are proved in the same class, and start green | [05](evidence/05-red-refusals.txt) |
| 6 | `ApiDocumentTests.The_example_of_each_request_is_accepted_and_the_answer_has_the_fields_of_its_schema`, `The_date_of_an_example_follows_the_day_the_document_is_read` | Red, then green | [06](evidence/06-red-examples.txt), [07](evidence/07-red-example-date.txt) |
| 7 | A description, a kind of required field, a rule and an example broken on purpose; a price changed in the domain | The right test fails for each; the document follows the price | [08](evidence/08-broken-on-purpose.txt) |
| 8 | `node docs/issues/133-openapi-document/counts.mjs` over the document [before](evidence/swagger-before.json) and [after](evidence/swagger-after.json) | Nothing without a description, a schema or an example | [09](evidence/09-counts.md) |
| 9 | `dotnet build MotorcycleRental/MotorcycleRental.sln --no-incremental`, `dotnet test MotorcycleRental/MotorcycleRental.sln` | 0 errors, 16 warnings as before; 0 failures, nothing removed or skipped | [10](evidence/10-suite.txt) |
| 10 | `docs/issues/004-dotnet10/run.sh` on `main` and on the branch, compared with `diff` | Identical: no answer changed | [11](evidence/11-characterization.txt) |
| 11 | The `.xml` files are in the published output, and the document is served by the image | Three files; the smoke test of the container | [12](evidence/12-published-output.txt) |
| 12 | `check-references.mjs` for the diagnosis, the requirements and the process; `check-artifacts.mjs` | 0 broken, each line with the text it had; 0 problems | [13](evidence/13-references.txt) |
| 13 | A new session of the client agent, compared with the first | Findings 4.7, 4.8 and 4.14 no longer reported | [15](evidence/15-client-session.md) |
| 14 | The document at the public URL | As after | `evidence/17-public-url.txt` |
| 15 | `IdempotencyDocumentationTests`; `ApiDocumentTests`: no request schema forbids an unknown field, the notification waits for its process, the photo is not required | Red, then green | [16](evidence/16-red-corrections.txt) |

In the two documents of the evidence the address of the contact is masked.

## Out of scope

- Behaviour and error messages.
- `MotorcycleRental/docs/Guia_API.md`: a guide outside the document.
