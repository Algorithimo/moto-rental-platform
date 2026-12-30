# Result of #232: a CORS preflight counts against the limit of requests

## What was done

- `Program.cs`: for a preflight only, the rate limiter runs in a branch before the CORS middleware, after the matched endpoint is dropped, so `/health` counts it too. An ordinary request keeps the order it had.
- `CorsSettings.IsPreflight` says what a preflight is, the way the CORS middleware sees it: `OPTIONS` with `Origin` and `Access-Control-Request-Method`.
- A browser may keep the answer of a preflight of an allowed origin for 10 minutes.
- Decisions D127 and D128 in [milestones](../../milestones.md); note on RK-12; README.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Seen failing before the change | [01](evidence/01-red.txt): 204 where 429 was expected, both origins |
| 429 with `Retry-After` and the shape of the API, either origin | `A_preflight_over_the_limit_is_answered_429_whether_its_origin_is_allowed_or_not` |
| Any address, `/health` included | `A_preflight_over_the_limit_is_refused_at_every_address_health_included`; [02](evidence/02-health-red.txt): with the endpoint kept, only `/health` passed |
| Under the limit, the permission of today or none | `The_answer_of_a_preflight_of_an_allowed_origin_may_be_kept_for_ten_minutes`, `CorsTests` |
| Another address is served | `Another_address_is_served_while_the_first_one_is_limited` |
| The 429 of an ordinary request keeps the CORS header | `An_ordinary_request_refused_by_the_limit_still_carries_the_header_of_its_allowed_origin` |
| `/health` never limited, spends nothing | `Health_is_never_limited_and_spends_no_limit` |
| Refused preflights write no entry each | `Refused_preflights_write_one_warning_and_not_an_entry_each` |
| Limit off, none refused | `With_the_limit_turned_off_no_preflight_is_refused` |
| Decisions recorded | [plan](plan.md), D127, D128 |
| Verified at the public URL | [06](evidence/06-public-url.txt), see below |

The tests that were born green were seen failing against a deliberate change of the rule ([04](evidence/04-deliberate-breaks.txt)). The review saw that the break meant for the header of the refusal (C) went red in the setup of its test, because the branch of the preflight stayed; done again without the branch, it goes red at the header ([08](evidence/08-break-header.txt)). The one of the time a preflight is kept was red first ([03](evidence/03-max-age-red.txt)).

## Results

498 unit and 453 integration tests pass (440 before), at 49d154d ([05](evidence/05-suite.txt)). The five references of `docs/diagnosis.md` to `Program.cs` that moved were corrected; 100 references, 0 broken.

## What differs from the plan

Nothing.

## At the public URL

After the deploy of ac817bd (run 52332429585), from one address ([06](evidence/06-public-url.txt)):

- under the limit, a preflight is answered 204 with no `Access-Control` header;
- of the next 110 preflights 99 were answered 204 and 11 429, so 100 were served in the window;
- over the limit a preflight is answered 429 with `Retry-After: 60` and the problem details, `/health` included;
- at the same time an ordinary `GET /health` answered 200, and an ordinary request to another address 429.

The published API allows no origin and only one address was used, so the permission of an allowed origin, its CORS header on a 429, the 10 minutes, another client being served and the log are not shown there: the tests are their proof.

## Characterization

Asked by the owner on `main`: the scenario of #4 over the code after #242 and over the code before it, against containers made for the run. Responses, rows, schema and the start with no broker are identical ([07](evidence/07-characterization.txt)). No request of the scenario is a preflight, so it proves that nothing else changed, not the new rule.

## Review

Approved at 59ad5fd with nothing sent back. Merged as ac817bd; 498 unit and 453 integration tests pass in the merged tree, and the CI of `main` (run 52331905723) succeeded.
