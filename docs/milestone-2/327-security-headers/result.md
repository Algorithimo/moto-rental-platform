# Result of #327: standard security response headers

`SecurityHeadersMiddleware`, the first of the pipeline, sends `X-Content-Type-Options: nosniff` on every answer and, under `/swagger`, `X-Frame-Options: DENY` and a `Content-Security-Policy`. The plan is in [plan.md](plan.md).

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| A successful answer carries `nosniff` | met | `SecurityHeadersTests.A_successful_answer_says_its_type_is_not_to_be_guessed`; [A-headers.txt](evidence/A-headers.txt) |
| A refusal carries `nosniff` | met | `A_refusal_says_it_too` (400, 404), `An_answer_that_ends_before_the_endpoint_says_it_too` (413, 401, preflight, 429), `A_failure_of_the_api_says_it_too` (500), `A_redirect_to_https_says_it_too`; [A-headers.txt](evidence/A-headers.txt) (401) |
| The page of Swagger carries the three headers | met | `The_page_of_swagger_and_its_files_are_protected`, `The_policy_lets_the_page_ask_the_provider_for_a_token`; [A-headers.txt](evidence/A-headers.txt) |
| An integration test asserts them and the suite stays green | met | [full-suite.txt](evidence/full-suite.txt): 679 unit and 690 integration, 0 failures |
| The headers do not break Swagger UI | met | The two checks below |

## In a browser

[browse.mjs](evidence/browse.mjs) drives an installed Edge and counts the events `securitypolicyviolation` from before the page loads. After the count it sets a style by markup on purpose, to show that a violation would be seen.

| Check | What was seen |
|---|---|
| A: the API of the branch with `dotnet run`, no database and no provider | 18 operations drawn, one opened, "Try it out" answered 401 by the API, the dialog "Authorize" opened, 0 violations: [A-console.txt](evidence/A-console.txt), [A-page.png](evidence/A-page.png), [A-call.png](evidence/A-call.png) |
| B: the same API with PostgreSQL and Keycloak of a disposable Compose project | The test administrator signed in by the page of Keycloak, the token was asked at its endpoint (200), `GET /api/admin/motorcycles` from the page answered 200, 0 violations: [B-console.txt](evidence/B-console.txt), [B-signed-in.png](evidence/B-signed-in.png). No image of that answer is kept: the page writes the token in it (the script hides it now; it was not run again) |

The first run of A found one violation: the colours of the logo are a `<style>` inside its drawing, refused by `style-src 'self'`, and the logo showed dark on the dark bar ([A-violation-console.txt](evidence/A-violation-console.txt), [A-violation-page.png](evidence/A-violation-page.png); that run also had the API set up wrong, hence its answer 500). The test was changed first and seen failing ([red-logo-style.txt](evidence/red-logo-style.txt)), and `style-src` got the hash of that text and nothing else.

The antivirus of the machine that ran the browser rewrites the policy it receives, adding its own address to the directives, and puts a script of its own in the page; `curl` receives the policy as the API sends it. It allows nothing of the origin of the API or of the provider that the policy refuses. A browser with nothing in between was not tried.

## Red before green

- [red.txt](evidence/red.txt): the 10 cases with no production code, each for a header that is missing.
- [red-wrong-order.txt](evidence/red-wrong-order.txt): the registration moved after `IdempotencyMiddleware`: 8 of 10 fail. The two that pass are answered by an endpoint or by the end of the pipeline, which still run the middleware.

## What differs from the plan

- The check in a browser was to be made on the whole Compose stack. A permission of the session denied a command that listed `MotorcycleRental/.env`, the file that stack reads, so no `.env` was read or written. The check took another shape: the API ran with `dotnet run`, not in its container, and only PostgreSQL and Keycloak ran in Compose, in a project, names and volumes of their own, with random values that lived in the shell and were removed with it. The image of the API was not built here; the pipeline builds it.
- The policy has the hash of one style, which the reading of the files had not found.
- One commit for the first cycle: the tests of the two sets of headers were written and seen red together.

The risk register did not change: the gap is defence in depth, with nothing that can be exploited today, and no risk of the register is about it.
