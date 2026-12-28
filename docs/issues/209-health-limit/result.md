# Issue #209: result

## What was done

- `/health/ready` and `/health/outbox` count against the limit of requests of the client address: `.DisableRateLimiting()` was taken off the two in `Program.cs`. Over the limit they answer 429 with `Retry-After`, and nothing is asked. `/health` stays outside the limit. No new setting and no new answer.
- The two tests that fixed the old rule changed: `The_health_endpoints_are_never_limited` is now `Health_is_never_limited_and_spends_no_limit`, about `/health` alone, and `OutboxStateEndpointTests.It_is_never_limited_as_the_other_health_addresses` was removed.
- Texts: the README, `perf/README.md`, `CLAUDE.md`, the comment of `EveryEndpointTests`, decision D110 (which changes the scenario of #161 and part of D104) and a note on RK-01. The published document (#133) does not list the health addresses, so nothing changed there.

The behaviour is not a regression but two recorded choices, `d5b4587` (#161) and `a411845` (#194), so there was nothing to bisect.

## Proof

| Criterion | Proof |
|---|---|
| The reproduction seen failing, for each address | `evidence/01-red.txt`: against the code of `ab6c2d3`, of 10 requests 10 were served and the database (or the readiness) was asked 10 times |
| Asked at most as many times as the limit allows | `The_readiness_is_asked_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429`, `The_state_of_the_outbox_is_read_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429` |
| Over the bound, 429 with `Retry-After` | The same two tests |
| `/health` never limited, spends no limit | `Health_is_never_limited_and_spends_no_limit`, seen failing with the limit put on `/health` |
| Under the limit, 200, and 503 when what they ask does not answer | The same two tests (200), `When_what_it_asks_does_not_answer_an_address_answers_503_under_the_limit_and_429_over_it` (three cases) |
| The two addresses spend the common limit | `The_readiness_and_the_state_of_the_outbox_spend_the_limit_the_other_endpoints_spend` |
| Smoke test of the container in the pipeline | Passed on pull request #215 |
| Smoke test of the deploy on `main` | Passed in the deploy of 9c9d861 |
| Measurement of the response time runs to the end | `evidence/06-response-time.md`: 30 samples of each endpoint |
| Baseline of the outbox runs to the end | `evidence/04-outbox-baseline.md` |
| Behaviour at the public URL | `evidence/05-public-url.txt`: of 15 requests to the readiness after 90 others, 10 served and 5 refused; of 10 to the outbox after 95, 5 and 5; `/health` 200 while the others were limited |

Tests shown failing on purpose, one change at a time and each undone: `evidence/02-deliberate-breaks.txt`. Whole suite: `evidence/03-suite.txt`.

## Differences from the plan

- The base moved after the plan: the suites were 420 unit and 352 integration; they are now 420 and 357, not the 419 unit the plan expected.
- The decision is D110, not D107: D108 and D109 belong to #204 and #206.
- `docs/roadmap.html`, `docs/roadmap.md` and `docs/roadmap-andamento.md` (the task and PA-45) are changed by the orchestrator, not here.
- The smoke test of the container was not run on the machine, because the containers of the development stack were in use; the pipeline runs it on the pull request.
- Tests 1 and 2 state the served, the refused and the asked in one assertion, so that the red output shows the three numbers. Test 2 stayed out of the commit of the readiness, so that no commit holds a failing test.
- The helper `LimitedHost` of the tests gained an optional parameter for extra settings (cleanup after the tests were green). The deliberate breaks were run before this cleanup, which does not touch what they break.

## What is open for PA-45

The count of the outbox still grows with the number of waiting events, and the address is public until #28. The limit is for each client address.

## What was learned about the practice

The two tests that reproduce the claim turned "from reading the code" into a number: 10 requests, 10 served, 10 questions. Counting the questions, and not only the statuses, is what separates a refusal that protects the database from one answered after the work was done.
