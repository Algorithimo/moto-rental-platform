# Plan of #232: count a CORS preflight against the limit of requests

Approach: bdd+tdd

The label of the issue stands: what a client receives changes, in several cases.

## Practice

BDD for what a client receives, TDD to build it. The scenarios become integration tests of the API in memory, with a low limit on a host of their own; the first one reproduces the gap and is seen failing.

### What the code says today

`UseCors` runs before `UseRateLimiter` (`Program.cs`). The CORS middleware of ASP.NET Core 10 answers a preflight (`OPTIONS` with `Origin` and `Access-Control-Request-Method`) with 204 and calls nothing after it, so the limiter never sees one (read in `CorsMiddleware.cs` and `CorsService.cs` of `dotnet/aspnetcore`, branch `release/10.0`). The same branch shows that the rate limiting middleware skips an endpoint marked `DisableRateLimiting` whatever the method, and that its global limiter is the one instance of the options.

## Alternatives considered

### How a preflight is counted

| Option | Cost | Choice |
|---|---|---|
| The limit every request spends, with the same 429 | A call that needs a preflight spends two of the 100 | **Chosen** (the one the issue recommends): one number bounds what one address makes the API do, and nothing new is configured |
| A limit of its own | A second counter and setting; one address could then send the sum of the two | Not chosen |

How it is built: the limiter runs a second time, in a branch before the CORS middleware, only for a preflight. A preflight that passes is answered by the CORS middleware, so it is counted once; an ordinary request keeps the order of today, which is what puts the CORS header on its 429. The branch drops the matched endpoint first, because `/health` is outside the limit and a preflight to it must not be.

Not chosen: moving `UseRateLimiter` before `UseCors` for every request (the 429 of an allowed origin would lose its CORS header, and a preflight to `/health` would still not count); adding the CORS headers by hand in the refusal (a copy of what the middleware does); a limiter written for the preflight.

### How long a browser may keep the answer of a preflight

| Option | What it means | Choice |
|---|---|---|
| Say nothing (today) | A browser keeps it for 5 seconds (Fetch standard), so nearly every call that needs one spends two requests | Not chosen |
| 10 minutes | A front end pays one preflight for each address and method in that time; an origin taken off the list may go on sending for up to 10 minutes, without being able to read the answers | **Chosen** |
| Hours | Fewer preflights; a change of the list takes as long to reach a browser that already asked, and each browser cuts the value at its own maximum | Not chosen |

The value is a constant beside the policy, not a setting: nobody asked for another one. Only an allowed origin receives it.

## Behaviour (BDD)

The limit is 3 requests in a window unless said otherwise. `https://app.example` is the allowed origin, `https://evil.example` is not.

1. **Under the limit.** Given no request yet, when the allowed origin sends a preflight, then it is answered 204 with the permission of today and may be kept for 600 seconds; when the other origin sends one, then it is answered 204 with no permission.
2. **Over the limit.** Given an address that sent 3 preflights, when it sends another, from either origin, then it is answered 429 with `Retry-After` and the error shape of the API.
3. **Every address of the API.** Given an address over its limit, when it sends a preflight to an endpoint of the API, to `/health/ready`, to `/health/outbox`, to `/health` or to an address with nothing, then each is answered 429.
4. **One count.** Given an address that sent 3 preflights, when it sends an ordinary request, then it is answered 429; and the other way round.
5. **Another client.** Given an address over its limit, when another address sends a preflight and an ordinary request, then both are served.
6. **The refusal is readable.** Given an address over its limit, when the allowed origin sends an ordinary request, then the 429 carries `Access-Control-Allow-Origin` of that origin.
7. **Health.** Given a limit of 2, when `/health` is asked 6 times, then all are 200 and two other requests are still served.
8. **The log.** Given a limit of 3, when 10 preflights arrive together, then 7 are refused and the log holds one warning for them, and an entry for each of the 3 served.
9. **No limit.** Given the limit turned off, when an address sends more preflights than any limit of these scenarios, then none is refused.

The behaviour at the public URL is verified after the deploy: a preflight is answered 204, and over 100 in a minute from one address 429 with `Retry-After`. The published API allows no origin, so no permission header is expected there.

## Test plan (TDD)

All are integration tests (`CorsLimitTests`), with the API in memory and the PostgreSQL container of the suite; the limiter is real.

| Order | Test | Scenario | Criterion of the issue | How it is seen red |
|---|---|---|---|---|
| 1 | `A_preflight_over_the_limit_is_answered_429_whether_its_origin_is_allowed_or_not` | 2 | 1, 2 | On the code as it is |
| 2 | `A_preflight_over_the_limit_is_refused_at_every_address_health_included` | 3 | 3 | With the branch not dropping the endpoint: `/health` passes |
| 3 | `The_answer_of_a_preflight_of_an_allowed_origin_may_be_kept_for_ten_minutes` | 1 | 4, 10 | On the code as it is |
| 4 | `Preflights_and_ordinary_requests_spend_one_limit` | 4 | 2, 10 | Deliberate break: the branch removed |
| 5 | `Another_address_is_served_while_the_first_one_is_limited` | 5 | 5 | Deliberate break: one partition for all addresses |
| 6 | `An_ordinary_request_refused_by_the_limit_still_carries_the_header_of_its_allowed_origin` | 6 | 6 | Deliberate break: `UseRateLimiter` before `UseCors` |
| 7 | `Refused_preflights_write_one_warning_and_not_an_entry_each` | 8 | 8 | Deliberate break: the branch removed |
| 8 | `With_the_limit_turned_off_no_preflight_is_refused` | 9 | 9 | Deliberate break: a limit used in place of no limiter |

Criterion 7 is proven by `Health_is_never_limited_and_spends_no_limit`, which exists (`RequestLimitTests`) and is shown red by ignoring the mark of `/health` for every request. Criterion 4 is also proven by `CorsTests`. Criterion 11 is the check at the public URL.
