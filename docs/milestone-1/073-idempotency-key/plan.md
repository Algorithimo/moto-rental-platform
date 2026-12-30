# Issue #73: plan

Approach of the issue: **bdd+tdd**. Practice: specification by example (the scenarios below) and TDD, as the issue names. The alternative, a contract test written from the document of the API, would describe the header and prove nothing about a request repeated while the first one runs, which is where the money is.

## How it is today, and after

| | Today (`main` at `716568f`) | After, when the request carries `Idempotency-Key` |
|---|---|---|
| The answer of a rental is lost and the client sends it again | 409 "Driver already has an active rental", for an operation that succeeded | 201, the same body, and `Idempotency-Replayed: true` |
| The answer of a return is lost and the client sends it again | 409 "Rental is not active"; the client does not learn the amount | 200, the same settlement |
| Two copies arrive together | One is applied, the other gets the refusal of the rule | One is applied, the other gets 409 with `Retry-After`, or the first answer |
| Without the header | | As today, in every case |

The options (which endpoints, where the answers live, for how long, the scope, another body, a request in progress) and what each costs are in [ADR 0009](../../adr/0009-idempotency-key.md).

## Behaviour

Each scenario is a test of the name in the last column. (U) unit, (I) integration with a real PostgreSQL.

| # | Given | When | Then | Test |
|---|---|---|---|---|
| 1 | a driver and a motorcycle | a rental is started with a key | 201 as today, with no `Idempotency-Replayed`, and the answer is stored | (I) `The_first_request_with_a_key_is_answered_as_today_and_its_answer_is_stored` |
| 2 | the rental was started | the same request is sent again | the same status, bytes, `Content-Type` and `Location`, `Idempotency-Replayed: true`, and one rental | (I) `A_repeated_rental_gets_the_first_answer_and_there_is_one_rental` |
| 3 | a driver with no category A was refused (409) | the same request is sent again, even after the cause is gone | the same 409, replayed | (I) `A_repeated_request_gets_the_first_refusal_even_after_its_cause_is_gone` |
| 4 | a request that is not valid (400), or of a type that is not accepted (415) | it is sent again | the same answer, replayed | (I) `A_repeated_request_that_is_not_valid_gets_the_same_answer` |
| 5 | a key used with one body | it is sent with another body | 422 that says so; the first body still gets the first answer | (I) `A_key_used_with_another_body_is_refused_and_the_first_answer_is_kept` |
| 6 | the first request is still running | the same request arrives | 409 that says so, with `Retry-After`; when the first ends, its answer is replayed | (I) `While_the_first_request_runs_a_repeated_one_is_told_to_wait` |
| 7 | twelve copies of one rental with one key | they arrive at the same moment | one is applied; each of the others gets 409 with `Retry-After` or the first answer; none 500 | (I) `One_rental_asked_many_times_at_the_same_moment_with_one_key_is_created_once_and_nobody_is_told_it_failed` |
| 8 | twelve copies of one return with one key | they arrive at the same moment | settled once, one amount | (I) `One_return_sent_many_times_at_the_same_moment_with_one_key_is_settled_once` |
| 9 | a rental was returned with a key | the return is sent again | the first settlement, the same total | (I) `A_repeated_return_gets_the_first_settlement` |
| 10 | a key used 24 hours ago | it is sent again | treated as new; one second before, still replayed | (I) `A_key_is_forgotten_24_hours_after_the_first_request` |
| 11 | the process died after claiming the key | the request is sent again | 409 until the claim is 60 seconds old, and then it runs | (I) `A_claim_whose_process_died_is_given_to_the_next_request_after_its_time` |
| 12 | the operation failed (500) | the same request is sent again | it runs | (I) `A_failure_is_not_stored_and_the_same_key_runs_again` |
| 13 | one key on the returns of two rentals | both are sent | both are settled | (I) `The_same_key_on_two_addresses_is_two_keys` |
| 14 | a key empty, longer than 255 characters, with a control character, or two keys | it is sent | 400 that names the header, and nothing runs; 255 characters are accepted | (U) `IdempotencyKeyTests`, (I) `A_malformed_key_is_refused_and_nothing_runs` |
| 15 | the client gives up and closes the connection while the first request runs | the same request is sent again | the whole first answer | (I) `When_the_client_gives_up_the_operation_ends_and_its_whole_answer_is_kept` |
| 16 | a limit of requests | an answer is replayed | it counts for the limit | (I) `A_replayed_answer_counts_for_the_limit_of_requests` |
| 17 | a body over the limit and a malformed key | it is sent | 413, and no key is stored | (I) `A_body_over_the_limit_is_refused_before_the_key_is_looked_at` |
| 18 | the operation was done and its answer cannot be stored | | the client still gets its answer | (U) `An_answer_that_cannot_be_stored_is_still_given` |
| 19 | an endpoint that did not ask for this (the simulation) | a key is sent | ignored, nothing stored | (I) `An_endpoint_that_did_not_ask_for_it_ignores_the_key` |
| 20 | the document of the API | it is read | the header, 409 and 422 are on the two endpoints and on no other | (I) `The_document_of_the_API_describes_the_key_on_the_endpoints_that_take_it` |

Without a key: the existing tests, unchanged, and the characterization.

**Scenario 15 was not in the issue.** It is the case the issue exists for (the answer is lost because the connection is), and the framework stops writing an answer when the client is gone: an empty 201 would be stored and replayed.

The server of the tests in memory ends the call only after the operation, so this scenario and the empty key (14) run on the real web server.

**An invalid request stores its answer too** (scenario 4): one rule for every 4xx. The cost is one row for each invalid request with a key, held back by the limit of requests.

## Design

- `[Idempotent]` on an action is all an endpoint needs. A middleware after the limits (`IdempotencyMiddleware`) reads the mark, claims the key, runs the endpoint with the answer written to memory, stores it and then sends it. A filter of MVC was the alternative: it runs inside the place where a refused type of content and an exception get their body, so it would not see the final answer.
- The rows are behind `IIdempotencyStore`, an interface of `Application/ExternalServices`: a key is not a concept of the business, so by principle 8 of ADR 0005 it is not persistence of the domain. The implementation writes with statements of its own and never through what the operation left in the unit of work.
- The guard is the database: one statement inserts the row, or takes over one that expired, and the unique index on scope and key lets one request through.
- One column says until when a row counts: the end of the claim (60 seconds) while the operation runs, 24 hours after the first request once there is an answer.

## The migration

One table, `IdempotencyKeys`, with its primary key and one unique index. Nothing that exists changes; the API of the version before works with the table there. No new grant: proven by `migration-check.sh` of this folder.

## Out of scope

- Removing the expired rows (the table grows by one row for each new key).
- The caller in the scope of a key: there is no sign-in yet.
- The key on the registrations of motorcycles and drivers.
- The screens that send the key (#36, #37), and the public URL (checked by the orchestrator after the deploy).
