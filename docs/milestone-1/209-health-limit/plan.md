# Plan of #209: limit the health addresses that ask the database and the broker

Approach: bdd+tdd

## Practice

BDD and TDD, as the issue names. Triage of the skill `bdd-tdd`: the label is `bdd+tdd` and it fits, because a client of `/health/ready` and `/health/outbox` receives a new answer and there are several cases (under the limit, over it, what they ask not answering, and `/health`, which stays free). The scenarios come first; each becomes an integration test named after it, written before the change and seen red.

The issue is also a claim of a defect "from reading the code", so the first two tests are the ones that reproduce it, one for each address, with their failing output kept in `evidence/` before any line of `Program.cs` changes. If they pass against the code of today, the work stops there and the issue is closed with that evidence.

The skill asks for three approvals (scenarios, list of tests, learning note). This plan was written by the planner agent inside the loop of `CLAUDE.md`, so none was waited for: each was decided by the recommended option and is recorded here.

The origin is not a regression but two recorded choices (#161 for `/health/ready`, #194 for `/health/outbox`), so `git bisect` has nothing to search: `git log -S"DisableRateLimiting" -- MotorcycleRental/src/MotorcycleRental.Api/Program.cs` names the two commits, and `result.md` cites them.

## Alternatives considered

Of the practice:

- **`tdd` alone, no scenarios.** The change is two edits in the start code, which looks like a route guard. Not chosen: what changes is what a client receives, in several cases, and the scenarios are what the smoke tests and the measurement are checked against.
- **A test of the metadata of the endpoints** (ask `EndpointDataSource` which routes disable the limiter). One fast test, no database. Not chosen: it tests how the rule is written, not what a client receives, and it would pass with a limiter that is registered and never used.
- **A local burst with a script as the proof** (as the short burst of #161). Not chosen as the proof: it is not repeated by the pipeline. A burst is kept only for the check at the public URL.

Of the design, the two options of the issue and two more:

| Option | What a client sees | Cost | Chosen |
|---|---|---|---|
| The limit of the other endpoints: take `.DisableRateLimiting()` off the two addresses | Over the limit of its address, 429 with `Retry-After`, the answer every other endpoint already gives. What it asks of the health addresses spends the same 100 a minute as the rest | Two edits in `Program.cs`, no new line, no new setting, no new answer | Yes: the smallest change that meets the criteria, and the recommended one |
| An answer kept for a few seconds | Always 200 or 503, possibly some seconds old | A cache, its lifetime as a setting, the clock behind `TimeProvider`, a guard against many requests arriving while the answer is made, and a readiness that can be late for a smoke test that just deployed | No. It is the only option whose bound does not depend on the number of addresses; kept as the next step if the weakness below is seen in practice |
| A lower limit of their own for the two addresses (a named policy, for example 10 a minute) | 429 sooner on these addresses | A second policy and setting, and every poller (the two smoke tests, the measurement, the baseline) sized against it | No |
| At most one question at a time (a concurrency limiter) | A wait or a refusal under a burst | Bounds what runs together, not how many times the database is asked, which is what the criterion states | No |

Weaknesses accepted with the chosen option, on purpose:

- The bound is for each client address, as the criterion says. A caller with many addresses gets one limit for each. At the published API the address is the one the ingress appends, so it cannot be made up; locally and in Compose there is no ingress and a caller can write `X-Forwarded-For` (already recorded in the plan of #161).
- 100 questions a minute for one address is still 100. Sent together they are 100 questions at the same moment. Making each question cheaper is out of scope (PA-23, and the count of PA-45).
- A refused request still writes its line to the log: that is #210, not this issue.

No ADR: no new mechanism or answer is introduced; an exception to an existing rule is removed. The decision is recorded here, in `result.md` and as a new row of the decisions of `docs/milestones.md`.

## How it is today, and after

| | Today (read in the code) | After |
|---|---|---|
| `/health` | Outside the limit (`Program.cs:97`), asks nothing | Unchanged |
| `/health/ready` | Outside the limit (`Program.cs:98`); each request runs `DatabaseHealthCheck` (`CanConnectAsync`) and, with `Messaging:Provider=RabbitMQ`, `BrokerHealthCheck`, which opens a new connection (`RabbitMQConnectionProbe.cs:35`) | Counted against the limit of the client address. Over it: 429 with `Retry-After`, problem details, and no check runs |
| `/health/outbox` | Outside the limit (`Program.cs:100`); each request reads the first waiting event and counts all of them (`OutboxRepository.ReadLineAsync`) | The same: counted, 429 over the limit, and nothing is read |
| The limit of a client | 100 a minute for each address, spent only by the other endpoints | The same 100, spent also by these two addresses |
| Limiter off (`RateLimit:PermitsPerMinute` 0 or less) | Nothing is limited | Unchanged; the integration suite runs this way (`ApiFixture`) |

Production code: `MotorcycleRental/src/MotorcycleRental.Api/Program.cs`, lines 98 and 100, `.DisableRateLimiting()` removed from each. Line 97 keeps it. No line is added or removed, so the `path:line` references of `docs/diagnosis.md` to this file do not move; if a line does get added, run `node docs/issues/001-diagnosis/check-references.mjs`. The file is edited byte for byte and `git diff --stat` must show two lines (known hurdle of the line endings).

## The decision that changes

- #161 decided: "Given any number of requests, when the health endpoints are asked, then they answer, and they do not spend the limit" (`docs/issues/161-limits/plan.md`, fixed by `RequestLimitTests.The_health_endpoints_are_never_limited`).
- #194 repeated it for the new address: "public and outside the limit of requests" (D104 of `docs/milestones.md`, fixed by `OutboxStateEndpointTests.It_is_never_limited_as_the_other_health_addresses`), and left the cost of the count as PA-45.
- From #209 on: the decision stands for `/health` only. `/health/ready` and `/health/outbox` are limited as any endpoint. Reason: the checks of the platform ask only `/health` (`infra/api.json`, probes `Startup` and `Liveness`), so nothing that must never be refused asks the other two; and each of their requests makes the one small replica and the one database work.

## Who asks these addresses

Read in the files on 2026-12-27. No caller needs a change.

| Caller | What it asks | Limit it runs under | After the change |
|---|---|---|---|
| Probes of the platform (`infra/api.json:107-124`) | `/health` only, at start and every 30 s | Not limited | Unchanged |
| Smoke test of the container (`MotorcycleRental/smoke-test.sh`) | `/health/ready` up to 30 times, 2 s apart, one registration, `/health/ready` once more | 100 a minute (the Compose file sets no limit) | At most about 32 requests in more than a minute: passes |
| Smoke test of a deploy (`infra/smoke-test-api.sh`) | `/health` (free), `/health/ready` up to 20 times, 6 s apart, Swagger (served before the limiter) | 100 a minute, for the address of the runner | At most 10 a minute: passes. Another client cannot spend the limit of the runner |
| Measurement of the response time (`perf/response-time.js`) | In `setup`, `/health/ready` until 200, at most one each 2 s; then 5 requests each 3.75 s (80% of the limit) | 100 a minute, for the address of the runner | Normally 1 readiness request and then 80 a minute. A window holds at most 30 requests of a readiness that keeps failing, or 85 of the path (17 iterations of 5), and a window shared by the two stays at 86 or less: passes. The margin of 20% the script keeps is what pays for it |
| Baseline of the outbox (`perf/outbox-baseline.sh`, `outbox-baseline.js`) | `/health/ready` at start, one a second; `/health/outbox` five a second while it registers up to 20 a second | 1,000,000 a minute (`RateLimit__PermitsPerMinute`, line 97 of the script) | About 1,500 a minute at most: passes. The samples of `/health/outbox` now spend that raised limit |
| Characterization (`docs/issues/004-dotnet10/run.sh`, `scenario.mjs`) | `/health` only | Not limited | Unchanged; it does not walk the two addresses, so it proves nothing here and is not part of this plan |
| Integration suite | `/health/ready` and `/health/outbox`, polled by several tests | Limiter off (`ApiFixture`, 0 permits) | Unchanged, except the two tests that fix the old rule |
| Client agent | Finds the endpoints in the published document, where the health addresses are not | 100 a minute | Unchanged |

## Behaviour (BDD)

The limit in the scenarios is the one of a test host: 3 requests (or 2) in a window of one minute for each client address. At the published API it is 100.

**1. Under the limit, the readiness answers as before**

- Given the limit of 3 requests a minute for each client address, and a database that answers
- When the client of address 203.0.113.1 asks `GET /health/ready` 3 times
- Then each answer is 200 with the word `Healthy`

**2. Over the limit, the readiness is refused and nothing is asked**

- Given the same limit and the same database
- When the client 203.0.113.1 sends 10 `GET /health/ready` together
- Then 3 are answered 200 and 7 are answered 429, each with `Retry-After` between 1 and 60 and the detail "Too many requests. Try again in N seconds", N being the header
- And the readiness ran 3 times, not 10
- And the client 203.0.113.2, which sent nothing yet, asks `GET /health/ready` and is answered 200

**3. Over the limit, the state of the outbox is refused and nothing is read**

- Given the same limit and no waiting event
- When the client 203.0.113.1 sends 10 `GET /health/outbox` together
- Then 3 are answered 200 with `{"waiting":0,"oldestAgeSeconds":0,"oldestAttempts":0}` and 7 are answered 429 with `Retry-After` and the same detail
- And the database received 3 reads of the outbox, not 10

**4. The two addresses spend the limit the other endpoints spend**

- Given the limit of 3 requests a minute
- When one client asks `GET /health/ready`, `GET /health/outbox` and `GET /api/rentals/plans`, once each
- Then the three are answered 200
- And a fourth request to each of the three is answered 429

**5. `/health` is never limited and spends no limit**

- Given the limit of 2 requests a minute
- When one client asks `GET /health` 6 times
- Then the six are answered 200
- And its next two `GET /api/rentals/plans` are answered 200 and the third 429, so `/health` spent nothing
- And `GET /health` is still answered 200 while the client is limited

**6. When what they ask does not answer: 503 under the limit, 429 over it**

- Given the limit of 2 requests a minute and a database at an address where nothing listens (127.0.0.1, port 1)
- When one client asks `GET /health/ready` 3 times
- Then the first two are answered 503 with the word `Unhealthy`, and the third 429
- The same for `GET /health/outbox`
- And, with the database answering and a broker configured at an address where nothing listens (`Messaging:Provider=RabbitMQ`, 127.0.0.1, port 1), `GET /health/ready`: 503, 503, then 429

Each acceptance criterion and where it is proven:

| Criterion | Proven by |
|---|---|
| The reproduction seen failing, for each address | Scenarios 2 and 3, written first and run against the code of today: `evidence/01-red.txt` |
| The database and the broker asked at most as many times as the limit allows | Scenarios 2, 3 and 6 |
| Over the bound, an answer the API already gives; 429 with `Retry-After` | Scenarios 2 and 3 |
| `/health` never limited, spends no limit | Scenario 5 |
| Under the limit, 200, and 503 when what they ask does not answer | Scenarios 1 and 6, and the tests of the start and of the outbox that already exist and stay as they are |
| The two smoke tests, the measurement, the baseline, the public URL | No scenario: the verification list at the end of the test plan |

Not written, on purpose: the end of a window and the reading of `X-Forwarded-For` are rules of the limiter itself, already proven by `RequestLimitTests` for every endpoint; a second copy for these two addresses would be a scenario made to fill the page.

## Test plan (TDD)

All integration (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests`): the rule is in the start code, and only the real host shows whether an endpoint passes through the limiter. No unit test: no class with logic is added or changed.

What runs where: PostgreSQL in the container of `ApiFixture`; each test builds its own host with `ApiFixture.NewHost` and a low limit (the helper `LimitedHost` of `RequestLimitTests`), since the host of the suite has the limiter off. No broker container: the broker case uses a port where nothing listens, as `StartupTests` does. The clock is not replaced: the limiter of the framework reads the real time (recorded in #161), the window stays at one minute and no test waits for it or sleeps. Requests "together" use `Support/Together`.

How the questions are counted, so that "not asked" is seen and not inferred from the status:

- `/health/outbox`: `Support/DatabaseTrips`, added to the host as `RentalCreationTripsTests` does; the test counts the reads of `OutboxMessages`.
- `/health/ready`: the host of the test gains one more check with the tag `ready` that only counts how many times it ran. Each run of the readiness asks the database once and, when configured, the broker once (`DatabaseHealthCheck`, `BrokerHealthCheck`), so the runs are the questions. `DatabaseTrips` is not used here because the check opens a connection and sends no command.

Order, one cycle at a time:

| # | Test (in `RequestLimitTests`) | Scenario | Starts |
|---|---|---|---|
| 1 | `The_readiness_is_asked_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429` | 1, 2 | Red against the code of today: 10 answered 200, 10 runs. Output to `evidence/01-red.txt` |
| 2 | `The_state_of_the_outbox_is_read_only_as_many_times_as_the_limit_allows_and_the_rest_is_answered_429` | 3 | Red against the code of today: 10 answered 200, 10 reads. Output to the same file |
| 3 | `Health_is_never_limited_and_spends_no_limit`, which is `The_health_endpoints_are_never_limited` renamed, with `/health/ready` taken out of it | 5 | Changed in cycle 1 |
| 4 | `The_readiness_and_the_state_of_the_outbox_spend_the_limit_the_other_endpoints_spend` | 4 | Green; then broken on purpose |
| 5 | `When_what_it_asks_does_not_answer_an_address_answers_503_under_the_limit_and_429_over_it` (three cases: readiness with no database, outbox with no database, readiness with no broker) | 6 | Green; then broken on purpose |

The cycles:

1. Write tests 1 and 2. Run them against the code of today and keep the failing output (`evidence/01-red.txt`, with the path of the machine replaced by `<repo>`). If either passes, stop: the claim did not reproduce for that address.
2. Cycle of the readiness: remove `.DisableRateLimiting()` from `/health/ready` (`Program.cs:98`). Test 1 goes green and `The_health_endpoints_are_never_limited` goes red, which shows it was the test that fixed the old rule: keep that output too, then change it into test 3. Commit.
3. Cycle of the outbox: remove it from `/health/outbox` (`Program.cs:100`). Test 2 goes green and `OutboxStateEndpointTests.It_is_never_limited_as_the_other_health_addresses` goes red: keep the output and remove that test, which test 2 replaces. Commit.
4. Tests 4 and 5, which describe the new rule and start green. Each is then shown failing, with the output in `evidence/02-deliberate-breaks.txt`:
   - `.DisableRateLimiting()` put back on `/health/ready`, then on `/health/outbox`: tests 1, 2, 4 and 5 fail;
   - `.DisableRateLimiting()` taken off `/health`: test 3 fails. This is the break that matters most: a limited `/health` would make the platform restart the container.
5. The comment of `EveryEndpointTests.Endpoints()` says the health addresses "refuse nothing"; correct the sentence. Its filter stays: the health checks accept any method, so they do not belong in the test of the 405.
6. The whole suite: `dotnet test MotorcycleRental/MotorcycleRental.sln`, output in `evidence/03-suite.txt`. Expected: 419 unit, and 357 integration (352, plus tests 1 and 4, plus the three cases of test 5; tests 2 and 3 take the place of the two that fixed the old rule). Write the numbers seen in the commands table of `CLAUDE.md`.

Verification outside the suite, each with its output in `evidence/`:

| Criterion | Command | Expected |
|---|---|---|
| Smoke test of the container, locally before the push | `bash MotorcycleRental/smoke-test.sh` (development stack stopped) | `SMOKE TEST PASSED` |
| Smoke test of the container in the pipeline | `gh pr checks <number> --watch` | "Build and test" and "Container smoke test" pass |
| Baseline of the outbox runs to the end | `bash perf/outbox-baseline.sh` with `ENV_FILE` pointing to the `.env` of the main checkout, `postgres` and `rabbitmq` up | Exit 0, and the table has a number of waiting events and of age for every part (a sample refused with 429 is dropped without a word, so an empty column is the sign) |
| Smoke test of the deploy on `main` | After the merge: `gh run list --workflow deploy.yml --limit 1` | The run of the merge commit ends in success |
| Measurement of the response time runs to the end | `gh workflow run response-time.yml --ref main`, some minutes after the deploy | The run reaches the report with 30 samples for each endpoint and no line "status 429" in the step of k6. Whether each endpoint meets 100 ms is not a criterion of this issue |
| Behaviour at the public URL | From one machine, in one window: 90 `GET /api/rentals/plans`, then 15 `GET /health/ready` one after the other. In the next window: 95 of the plans, then 10 `GET /health/outbox`. While limited: `GET /health` | The first 10 of the readiness 200, the next 5 answered 429 with `Retry-After`; the first 5 of the outbox 200, the next 5 answered 429; `/health` 200. The file states the counts and no address |

The check at the public URL spends the limit with the cheap endpoint on purpose: one hundred questions at once to the published database would be the very harm the issue describes.

Texts changed in the same pull request:

- `README.md` (in Portuguese; check that the file is valid UTF-8 afterwards): the row of `RateLimit:PermitsPerMinute`, where only `/health` does not count now; the rows of `/health/ready` and `/health/outbox` in the table of the endpoints, which gain the 429.
- `docs/roadmap-andamento.md`: the row of the task, and PA-45 closed by #209 (what remains is named there: the address is public until #28, and the count still grows with the line).
- `docs/milestones.md`: a new decision row, the next free number (D107 on this tree), saying that it changes the part "outside the limit of requests" of D104 and the scenario of #161. D104 itself is history and is not edited.
- `docs/risk-analysis.md`: the claim compared with the register. Recommended: no new risk; the note of #161 in RK-01 (the limits slow abuse) gains that since #209 the two health addresses count too. Then `node docs/tools/check-artifacts.mjs`.
- `CLAUDE.md`: in the pattern of the health addresses, that only `/health` is outside the limit and that a script that polls the other two spends the limit of its address; the counts of the test commands.
- `perf/README.md`: one sentence, that the readiness request of the setup now counts against the limit and fits in the margin.
- `docs/roadmap.html` and `docs/roadmap.md`: #209 was not found in either on this tree; add it where the order of work puts it, and to `SNAPSHOT.closed` when it closes.

## Doubts

- That `CanConnectAsync` of the PostgreSQL provider opens a new connection at each call and sends no command was not confirmed in the code of the library (no way to read it from here). The plan does not depend on it: the readiness is counted by its runs. If it is true, one hundred readiness requests together are one hundred connections at once, which the limit does not prevent.
- The helper that registers a check from a function with tags (`AddCheck(name, function, tags)`) is from memory: confirm it in the documentation of the version in use before writing test 1.
- The three cases of test 5 try a connection that is refused: fast on Linux, about two seconds each on Windows. If the test takes much longer than that, read why before accepting it.
- Which risk of the register this belongs to is a recommendation (RK-01), not a reading of every row.
- `outbox-baseline.js` drops a sample that is not 200 without counting it. Not changed here; with the limit raised to 1,000,000 no sample is refused.
