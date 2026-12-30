# Result of #327: standard security response headers

`SecurityHeadersMiddleware`, the first of the pipeline, sends `X-Content-Type-Options: nosniff` on every answer and, under `/swagger`, `X-Frame-Options: DENY` and a `Content-Security-Policy`. The plan is in [plan.md](plan.md).

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| A successful answer carries `nosniff` | met | `SecurityHeadersTests.A_successful_answer_says_its_type_is_not_to_be_guessed` |
| A refusal carries `nosniff` | met | `A_refusal_says_it_too` (400, 404), `An_answer_that_ends_before_the_endpoint_says_it_too` (413, 401, preflight, 429), `A_failure_of_the_api_says_it_too` (500), `A_redirect_to_https_says_it_too` |
| The page of Swagger carries the three headers | met | `The_page_of_swagger_and_its_files_are_protected`, `The_policy_lets_the_page_ask_the_provider_for_a_token` |
| An integration test asserts them and the suite stays green | met | [full-suite.txt](evidence/full-suite.txt): 679 unit and 690 integration, 0 failures |
| The headers do not break Swagger UI | **not verified** (PA-110) | No browser opened the page. What it loads was read from its files (see the plan) |

## Red before green

- [red.txt](evidence/red.txt): the 10 cases with no production code, each for a header that is missing.
- [red-wrong-order.txt](evidence/red-wrong-order.txt): the registration moved after `IdempotencyMiddleware`: 8 of 10 fail. The two that pass are answered by an endpoint or by the end of the pipeline, which still run the middleware.

## What differs from the plan

- The last step of the test plan, the local Compose stack and a browser, was not run: a permission of the session denied a command that listed `MotorcycleRental/.env`, the file that stack reads, and the check was stopped there. It includes the sign-in by Keycloak, a request from the page, the console with no violation and `curl -I` on a running API.
- One commit for the whole cycle: the tests of the two sets of headers were written and seen red together.

## Open point

PA-110: open `/swagger` on the Compose stack with the console of the browser open, sign in with a test person and try one request. The doubt is `style-src 'self'`: a style set by markup would be refused. A directive is loosened only for a violation seen there.

The risk register did not change: the gap is defence in depth, with nothing that can be exploited today, and no risk of the register is about it.
