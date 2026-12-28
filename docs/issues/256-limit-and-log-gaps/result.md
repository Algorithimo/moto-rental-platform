# Result of #256

## What was done

- `/health` is answered without looking at the body: an endpoint outside the limit of requests is outside the limit of size too (`Limits/RequestSizeMiddleware.cs`).
- The document and its page are registered after the whole pipeline (`Program.cs`): they are logged, limited and have the identifier and time headers.
- Seven expected refusals are logged by their message, without the exception. Every other `catch` keeps it.

Unit tests: 498 to 512. Integration tests: 467 to 483. With `main` 693b257 (#257) merged: 533 unit and 489 integration (`main` alone has 519 and 473), 0 failures.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Each defect seen failing before its change | `evidence/01-red.txt`: the three were reproduced |
| `/health` past the limit with large bodies, 200 and no entry | `Health_answers_200_whatever_the_size_of_the_body_and_writes_no_entry`, and the case above the 30 MB of the web server |
| A body that cannot be read writes no stack, on the real web server | `Health_with_a_body_that_cannot_be_read_answers_200_and_writes_no_stack` |
| `/health` with no body past the limit, and a failing one written | `Health_is_never_limited_and_spends_no_limit`, `A_health_that_fails_is_written_with_its_stack` |
| Every other endpoint still answers 413 | the test of the endpoints that take a body, and `A_body_over_the_limit_is_refused_by_the_other_health_addresses_and_where_there_is_nothing` |
| Document and page answer 429 with `Retry-After` | `The_document_and_its_page_are_refused_past_the_limit_with_Retry_After` |
| One limit, one entry for each file served | `The_document_the_page_and_the_other_addresses_spend_one_limit`, `Each_file_of_the_document_served_writes_one_entry_and_the_refused_ones_one_warning` |
| The page opens within the default limit | `evidence/04-swagger-page.txt` and `.png`: 9 requests the first time, 8 the second, no 429 |
| Turned off, 404 | `Swagger_is_served_outside_Development_only_when_its_flag_is_on` |
| Expected refusals: message, no stack, same answer | `ExpectedRefusalLogTests` |
| An error 500 and a conflict keep the stack | `An_error_500_writes_its_stack`, `What_nobody_expected_keeps_its_exception` |
| Suite green and records updated | `evidence/03-suite.txt` |
| At the public URL | **Not checked here.** To be checked after the merge, by another session, as `plan.md` says |

2026-12-28, on the criterion of the conflict: a refusal caught by the unique index is logged by its message only, like the one of the check; the owner confirmed it (PA-58).

The deliberate breaks are in `evidence/02-deliberate-breaks.txt`, and the characterization, identical to `main` 09bb0c8, in `evidence/05-characterization.txt`; not repeated after the merge of #257, which changed no code of #256.

## What the plan had not confirmed

- `ConfigureTestServices` does replace the logger factory of `UseSerilog`: `Support/RecordedLog.cs` sees every category.
- A body with a bad chunk did fail on the code of `main`: the answer was 400. With the change it is 200, and Kestrel wrote no warning and no error when it discarded the body. No level of the log was changed.
- Kestrel applies its largest body only when the body is read: `/health` answers 200 to a declared length of 40,000,000.
- Swashbuckle works registered late. A browser that kept the files gets 304 for them, one request and one entry each. A document filter that throws makes the request throw.

## What differs from the plan

- `RecordedLog` leaves out the warning of the HTTPS redirection, which comes once in each test host and is not about a request. It keeps Microsoft categories from Warning on, as the versioned settings do.
- One test was added beside test 1, for the body over the limit of the web server.
- Tests 10 and 11 were not run before the change of `Program.cs`; they were seen failing with the block moved back.
- The length of the entry of an expected refusal before the change was not measured.
- Scenarios 6 (one entry for each 413) and 10 (the page answered 200 and its files 429) have no complete test of their own. Covered in part by `A_body_over_the_limit_is_refused_by_the_other_health_addresses_and_where_there_is_nothing` and the test of the endpoints that take a body (the 413, not the entry), and by `The_document_the_page_and_the_other_addresses_spend_one_limit` and `The_document_and_its_page_are_refused_past_the_limit_with_Retry_After` (one shared limit and a file of the page refused, not a page opened with one request left).
