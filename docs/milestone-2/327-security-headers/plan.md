# Plan of #327: send standard security response headers

Approach: tdd

Issue: [#327](https://github.com/Algorithimo/moto-rental-platform/issues/327). It is configuration of the pipeline of the API, with no business scenario, so BDD is skipped.

## Practice

Test-driven development at the integration level: the headers are what a client receives after the whole pipeline ran, so each test asks the API in memory and reads the answer. The expected values are literals of this plan. The tests are written first and seen failing before the middleware exists.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Unit test of the middleware with a fake context | It would not prove the thing that can go wrong: an answer ended by another middleware, or a place in the pipeline that comes too late |
| `verification` with `curl -I` only | Nothing would turn red when somebody reorders the pipeline |
| A package of security headers | Three headers; a dependency is not worth it |
| Headers on every answer, the Content-Security-Policy included | The issue asks for the policy on the Swagger UI page; an answer in JSON runs nothing |

## Design

One middleware, the first of the pipeline, sets the headers before it calls the next one.

- **Every answer:** `X-Content-Type-Options: nosniff`. First in the pipeline, so it is also on the answers that another middleware ends: preflight (CORS), 429 (limiter), 413 (size), 401 (authorisation), 500 (`ErrorHandlingMiddleware`), the HTTPS redirect, `/health` and the files of Swagger UI. No code of the API clears the headers: `ErrorAnswer.WriteAsync` sets the status and writes the body. The tests prove it for each of these answers.
- **Addresses under `/swagger`:** also `X-Frame-Options: DENY` and `Content-Security-Policy`:

  `default-src 'none'; script-src 'self'; style-src 'self' 'sha256-RL3ie0nH+Lzz2YNqQN83mnU0J1ot4QL7b99vMdIX99w='; img-src 'self' data:; connect-src 'self' <origin of Swagger:TokenUrl>; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`

  With no sign-in settings, `connect-src 'self'` alone.

What the page of Swashbuckle.AspNetCore 10.3.1 (Swagger UI 5.33.3) loads, read from the API running locally on 2026-12-30:

| Fact | What the policy does with it |
|---|---|
| `index.html` and `oauth2-redirect.html` have no inline script or style; their scripts and style sheets are files of the same origin | `script-src 'self'`, `style-src 'self'` |
| The logo, drawn by the script, holds a `<style>` element (seen in the browser, not in the files read at first) | the hash of that text in `style-src` |
| `swagger-ui.css` has images in `data:` addresses; the favicons are files | `img-src 'self' data:` |
| The bundle reads `Function("return this")` only when the browser has no `globalThis` or `self`; `index.js` uses `eval` only with plugins, and there is none | no `unsafe-eval` |
| The validator badge is turned off (`validatorUrl` is null) and the document names no other server | nothing of another origin |
| The sign-in opens the page of the provider in another window (a navigation, which the policy does not restrict) and the page then asks the token endpoint, another origin, with `fetch` (PKCE) | `connect-src` with the origin of `Swagger:TokenUrl` |

Whether the page needs more (for example a style set by markup) is only known in a browser with the console open: see the last step of the test plan. A directive is loosened only for a violation seen there.

Out of scope, as the issue says: HSTS, CORS, authentication and the shape of the refusals. An answer that the web server gives before the pipeline (a request it cannot parse) has none of these headers, and no middleware can give it one.

## Test plan (TDD)

All integration tests, in `SecurityHeadersTests`; PostgreSQL in a container, the identity provider in memory, the broker replaced. In this order:

1. `A_successful_answer_says_its_type_is_not_to_be_guessed`: 200 of `GET /api/motorcycles/available`.
2. `A_refusal_says_it_too`: 400 and 404.
3. `An_answer_that_ends_before_the_endpoint_says_it_too` (401, 413, 429, preflight, `/health`), `A_failure_of_the_api_says_it_too` (500) and `A_redirect_to_https_says_it_too`.
4. `The_page_of_swagger_and_its_files_are_protected`: the three headers, with the whole policy, on the redirect of `/swagger`, the page, a script and the page of return of the sign-in.
5. `The_policy_lets_the_page_ask_the_provider_for_a_token`: the origin of `Swagger:TokenUrl` in `connect-src`.

Then, on the local Compose stack and in a browser (no test can prove it): the page renders, the sign-in by Keycloak works, one request is tried, and the console shows no violation of the policy.
