# Plan of #210: bound what each request can write to the log

Approach: tdd

## Practice

TDD, as the issue names. Triage of the skill `bdd-tdd`: the label is `tdd` and it fits, because no answer of the API changes and who reads the log is the operator. The behaviour part (BDD) is skipped for that reason.

The issue is a claim from reading the code, so the first three tests are the ones that reproduce it. They are run against the code of today and their failing output is kept before any production line changes. If none fails, the work stops and the issue is closed with that evidence.

The note "Before starting" asks whether a count of the characters written by a fixed set of requests says more than a test for each rule. It does not: a total can fall while one rule is broken, and it does not say which. The tests by rule are the proof. The failing output of tests 1 to 3 already states today's numbers (length of a line, entries for each request), so no separate count is made.

The skill asks for approvals. This plan was written by the planner inside the loop of `CLAUDE.md`: each choice was decided by the recommended option and is recorded here.

## How it is today, and after

Read in the code on 2026-12-27, on the branch that holds #209.

| | Today | After |
|---|---|---|
| Entries for each request | Two: "Incoming request" before the rest runs, "Request completed" at the end (`RequestLoggingMiddleware.cs:37` and `:53`) | One, "Request completed", at the end, when the status is known |
| Path and method in an entry | Cleaned of line breaks, whole (`LogValue.cs`) | The first 500 characters, then `...(cut)` when there was more |
| Request refused by the limit | Two entries: the middleware runs before `UseRateLimiter` (`Program.cs:85` and `:91`) | None of its own. The first refusal writes one warning that the limit was reached; the next one is written after a whole window of the limit (60 s) |
| `/health` answered 200 | Two entries | None. Any other status is written |
| `X-Request-ID`, `Server-Timing` | Set before the rest runs, on every answer | Unchanged: those lines are not touched |
| Log files | `Program.cs:32` states only that a file is daily | 10 MB each, a new file when one is full, the 7 newest kept: about 70 MB at most (the last entry of a file is written whole even past the size) |

## Design

Three production files, no new class, no new setting. Changed by the answer to doubt 5 (below, under "Answers to the doubts").

1. `Application/Common/LogValue.cs`: a second function for a value whose length the client chooses. It keeps the first 500 characters, cleans them as `Clean` does and adds the mark when something was left out. `Clean` itself does not change, because `OutboxDispatcher` uses it for the text of an error (the worker is out of scope).
   - Why 500: the longest valid path of the API is `/api/drivers/by-identifier/` (27 characters) plus an identifier of 50 characters (`CreateDriverRequestValidator`), each written as up to 9 characters when it is not ASCII: 477. The other paths carry one id and are shorter.
   - The method goes through the same function. It is also chosen by the client, and bounding only the path would leave the same hole beside it.
2. `Api/Middleware/RequestLoggingMiddleware.cs`: the first entry goes; the `finally` decides, from the status, what is written:
   - 429: only `RateLimiting.OnRejected` answers it (searched in the whole API), so the status alone tells a refusal by the limit. A warning is written when a whole window has passed since the last one, otherwise nothing. Proposed text: `Limit of requests reached: {Method} {Path} - Status: {StatusCode} - RequestId: {RequestId}. Other refusals are not written for {Seconds} seconds`.
   - 200 of an endpoint outside the limit: nothing. The endpoint is recognised by the mark that `DisableRateLimiting()` puts on it (`Program.cs:97`), not by comparing the path: `/health/` and `/HEALTH` reach the same endpoint, and a comparison of text would leave an unlimited way to write to the log.
   - anything else: "Request completed", with today's words.
   - The constructor gains `LimitSettings` (the window) and `TimeProvider`, both already registered as singletons. The time since the last warning is read with `GetTimestamp` and `GetElapsedTime`, which do not go back when the clock of the machine is corrected.
   - The moment of the last warning is one number of the process, changed with a compare and exchange. There is no lock, and nothing is kept for each address, so memory does not grow with the number of addresses.
3. `Api/Program.cs:32`: the size, the new file on a full one and the number kept, as named arguments, on the same line. No line is added, so the references of `docs/diagnosis.md` to this file do not move.

Weaknesses accepted:

- The warning tells that the limit was reached, not how many requests or addresses were refused, and it does not name the address (the log holds none today). A second address that reaches the limit in the same minute is not told.
- A CORS preflight (`OPTIONS` with `Origin` and `Access-Control-Request-Method`) is answered 204 by `UseCors` before the limiter, so it is never counted: it writes one bounded entry each time, with no limit of their number, and no browser is needed to send one. A matter for an issue of its own.
- A request that fails still writes a stack trace (`ErrorHandlingMiddleware`). It is needed and it counts against the limit.
- In Development the framework writes entries of its own for each request (`appsettings.Development.json`). The published API runs with the versioned settings, where the framework writes from Warning up.

## Alternatives considered

Of the practice: **a count of characters**, discussed under Practice; **`verification`** with a script that reads the log of a running API, not chosen because the pipeline would not repeat it.

| Question | Option | Chosen |
|---|---|---|
| How a refused request writes no first entry | One entry for each request, at the end | Yes: the smallest change, and it halves what a served request writes |
| | Keep the first entry and write it from a second middleware after the limiter | No: the identifier has to travel between two middlewares, and `/health` needs the rule twice |
| | Move the whole middleware after the limiter | No: a 429 would lose the identifier and the time header, and the status of a failed request would again be written before the error middleware chose it |
| How the limit stays visible | One warning for each window, for the process | Yes: 1,440 a day at most, whatever the number of addresses |
| | One warning for each address and window | No: the entries grow with the addresses, and a table of addresses has to be kept and cleaned |
| | A count written at the end of the window | No: it needs a timer, or a count that waits for the next refusal. No criterion asks for it |
| Where the warning is written | In the middleware | Yes: one class decides everything a request writes, and the recording logger of the tests already reads it |
| | In `RateLimiting.OnRejected` | No: a second logger and a second place to read |
| How `/health` is silenced | By the mark of its endpoint | Yes, for the reason above |
| | A level or filter of Serilog in the settings | No: it cannot see the status, so a `/health` that fails would be lost too |
| Limits of the files | Constants in the call | Yes, as the criterion says |
| | Settings | No: nobody asked to change them by environment |

No ADR: nothing is introduced that another part must follow. The decision is a row of `docs/milestones.md`.

## Test plan (TDD)

Unit tests call the middleware directly and await it, so "nothing was written" is certain when the call ends. Integration tests prove the wiring: the real limiter, the mark of `/health`, the order in `Program.cs`. The limiter reads the real time (#161), so no integration test waits for the end of a window; that rule is a unit test with a clock the test moves (a small `TimeProvider` of the test whose timestamp is set; `FixedClock` does not replace the timestamp).

In the integration tests the entry can be written after the client has the answer. To prove that something was not written, the test sends a last request that must be written, waits for its entry with `Eventually`, and then reads the whole list. The recording logger of `RequestLogTests` receives requests that overlap, so its list becomes a concurrent one.

### The tests that reproduce the claim

| # | Test | Level, class | Today |
|---|---|---|---|
| 1 | `A_path_longer_than_the_maximum_is_written_cut_and_marked_as_cut`: a path of 5,000 characters; every line has at most 700 characters and holds `...(cut)` | Unit, `LoggedRequestValuesTests` | Red: lines of more than 5,000 characters |
| 2 | `Requests_refused_by_the_limit_do_not_write_an_entry_each_and_the_log_tells_the_limit_was_reached`: limit of 3 in 60 s, 10 requests of 203.0.113.1 together, then one of 203.0.113.2. Expected: 4 "Request completed" with status 200, and 1 warning whose identifier is the `X-Request-ID` of one of the 7 refused | Integration, `RequestLogTests` | Red: 22 entries |
| 3 | `A_health_that_answers_200_writes_no_entry`: `/health`, `/health/` and `/HEALTH`, then `/api/rentals/plans`. Expected: one entry, the one of the plans | Integration, `RequestLogTests` | Red: 8 entries |

Test 1 is written with the constructor of today, so that it compiles and fails for the right reason. Output of the three in `evidence/01-red.txt`, with the path of the machine replaced by `<repo>`.

### The cycles

**Cycle 1, the path.** Test 1 goes green, with:

| # | Test | Level |
|---|---|---|
| 4 | `A_value_of_the_maximum_length_is_kept_and_one_character_more_is_cut_and_marked` (500 and 501) | Unit, `LogValueTests` |
| 5 | `The_longest_path_of_the_api_is_written_whole`: `/api/drivers/by-identifier/` with 50 characters that are not ASCII (three bytes each); the entry holds the whole path and no mark | Unit, `LoggedRequestValuesTests` |
| 6 | `A_method_longer_than_the_maximum_is_written_cut_and_marked_as_cut` | Unit, `LoggedRequestValuesTests` |

**Cycle 2, one entry for each request.** The "Incoming request" entry goes.

| # | Test | Level |
|---|---|---|
| 7 | `A_served_request_writes_one_entry_with_the_status_the_client_received` (200, 201, 404) | Unit, `RequestLogEntriesTests` (new) |
| 8 | `The_log_of_a_request_that_failed_has_the_status_the_client_received` | Integration; exists and stays as it is |

`A_request_path_with_a_line_break_is_logged_as_one_line` expects two lines and changes to one. `A_request_method_with_a_line_break_is_logged_as_one_line` uses `Assert.All`, which passes over an empty list: it changes to one line required.

**Cycle 3, `/health`.** Test 3 goes green, with:

| # | Test | Level |
|---|---|---|
| 9 | `An_endpoint_outside_the_limit_that_did_not_answer_well_is_written`: the endpoint with the mark, status 503 | Unit, `RequestLogEntriesTests` |

**Cycle 4, the refusals.** Test 2 goes green. The constructor gains its two parameters here, and the direct calls of `LoggedRequestValuesTests` and of the unit `ServerTimingTests` follow.

| # | Test | Level |
|---|---|---|
| 10 | `While_requests_go_on_being_refused_the_log_tells_it_once_in_each_window`: 3 refusals, the clock moves to just before the end of the window, 1 refusal, the clock reaches the end, 2 refusals. Expected: 2 warnings | Unit, `RequestLogEntriesTests` |
| 11 | `A_refused_client_that_left_before_the_answer_was_written_writes_no_entry_of_its_own`: what follows sets 429 and throws, twice. Expected: 1 warning, no "Request completed" | Unit, `RequestLogEntriesTests` |
| 12 | `Every_answer_has_the_identifier_of_the_request_and_the_time_header`: one host with a limit of 2 and a database where nothing listens: `/health` 200, plans 200, motorcycles 500, plans 429 with `Retry-After`; each has one `X-Request-ID` and one `Server-Timing` | Integration, `RequestLogTests`. Starts green; no test reads `X-Request-ID` today |

**Cycle 5, the files.** No automated test: the change is three arguments of a library, and a test would prove the library or read the text of `Program.cs`. This is the one production line with no test, and it is checked by the verification below.

Each cycle is one commit with everything green; tests 2 and 3 stay out of the commits until their cycle.

### What happens when a mechanism fails

| Mechanism | Failure | What the client is answered | What is written | Proof |
|---|---|---|---|---|
| One warning for each window | Many refusals at the same moment | 429 with `Retry-After`, each | One warning: the exchange has one winner, and the others do not wait | Test 2 |
| | The refusals do not stop | 429, each | One warning for each window | Test 10 |
| | The client leaves while its 429 is written | Nothing reaches it | Counts as any refusal: the framework raises nothing | Test 11 (defence only) |
| | The client has left before the limiter runs, over the limit | Nothing reaches it; the framework leaves the status 200 and calls no rejection | Counts as any refusal | Test 13 |
| | The warning is lost while it is written | 429 | Nothing until the next window, then a warning again | Follows from test 10 |
| | The process restarts | 429 only after the limit is reached again, because the count of the limiter is in memory too | A new warning at the first refusal | No test: nothing is stored |
| Cut of the path | The cut falls inside an escaped character (`%E6%B`) | The same answer: only the text of the log is cut | A text that does not decode at its end | Tests 1 and 4 |
| Silence of `/health` | `/health` fails | The status it has today | One entry with that status | Test 9 |
| Limits of the files | A file is full | The same answer | A new file of the same day; the entry is not lost | Verification |
| | The number of files is reached | The same answer | The oldest file is deleted. A flood therefore erases old days, not the newest entries; the console, which the workspace reads, is not affected | Verification |

### Tests shown failing on purpose

One change at a time, each undone, output in `evidence/02-deliberate-breaks.txt`:

- the mark left out of the cut: 1, 4 and 6 fail; the maximum lowered to 400: 5 fails;
- the condition of the status taken out of the silence of `/health`: 9 fails;
- the warning never written: 2, 10 and 11 fail; the window ignored: 2, 10 and 11 fail;
- `UseRateLimiter` moved before the request log in `Program.cs`: 12 fails;
- the mark not put by `Program.cs`: 15 fails.

### Verification outside the suite

| Criterion | Command | Expected |
|---|---|---|
| The whole suite | `dotnet test MotorcycleRental/MotorcycleRental.sln`, output in `evidence/03-suite.txt` | All pass; write the new counts in the commands table of `CLAUDE.md` |
| The limits of the files | Lower the three values for one run (2,000 bytes, 3 files), start the API built that way with `ASPNETCORE_ENVIRONMENT=Production` and `RateLimit__PermitsPerMinute=0`, send 60 `GET /api/rentals/plans` (it reads nothing from the database), list `logs/`; put the values back | 3 files, the newest holding the last request; list in `evidence/04-log-files.txt`. `git diff` shows the final values |
| Behaviour at the public URL, after the deploy | In one minute, from one machine: `GET /health`, 100 `GET /api/rentals/plans`, then 20 more. Some minutes later, a query of `ContainerAppConsoleLogs_CL` for that minute, as `infra/migrate-database.sh` queries it | The refused ones answer 429 with both headers; the log has one warning (two if the minute crossed a window), no entry for `/health`, and one entry for each served request. The evidence states counts and no address |

### Texts changed in the same pull request

- `docs/diagnosis.md:101` cites `RequestLoggingMiddleware.cs:26`: follow the moved line and run `node docs/issues/001-diagnosis/check-references.mjs`.
- `docs/milestones.md`: one decision row, D121 (the numbers before it are kept for other branches): one entry for each request, the maximum of 500, the warning for each window, the silence of `/health`, the limits of the files.
- `docs/risk-analysis.md`: compared with the register, no row foresaw it. Recommended: a dated note in RK-12, where the cost and its bounds are, saying that the cap of the log loses entries once reached and that since #210 a request writes a bounded amount. No new risk, rating unchanged. Then `node docs/tools/check-artifacts.mjs`.
- `CLAUDE.md`, one pattern: a request writes one entry, decided in `RequestLoggingMiddleware`; an endpoint taken out of the limit of requests also stops writing its 200.
- The roadmap pages, by whoever closes the issue.

After each edit of a source file, `git diff --stat` shows only the lines meant (line endings).

### Criteria and proof

| Criterion | Proof |
|---|---|
| Seen failing before | Tests 1 to 3, `evidence/01-red.txt` |
| A long path cut and marked, a path of the API whole | Tests 1, 4 and 5 |
| Refusals write no entry each, and the limit is told | Tests 2, 10 and 11 |
| A `/health` of 200 writes nothing | Test 3 |
| Served and failed requests in the log with the status received | Tests 7, 8 and 9 |
| Identifier and time header on every answer | Test 12 |
| Limits of the files in the code | `Program.cs:32` and `evidence/04-log-files.txt` |

## Decisions for the owner

**The entry "Incoming request" ends.** The issue asks to stop it for refusals and for `/health`; the plan stops it for every request. What is lost: a request that never ends, or that is running when the process dies, leaves no trace in the request log.

- Option A, recommended and planned: one entry at the end. Smallest change, half the entries.
- Option B: keep both entries for a served request, with a second middleware after the limiter. More code, and a served request goes on writing twice.

## Answers to the doubts

The plan was written with no library to read. The researcher answered before the implementation; nothing was run by them.

1. Serilog.Sinks.File 6.0.0 (`MotorcycleRental.Api.csproj`): the defaults are 1 GB for a file, `rollOnFileSizeLimit` false (entries are lost until the next day) and 31 files; the three argument names are right. With the values of this plan a full file is followed by one of the same day with the suffix `_NNN`; the retention counts all files of the pattern, the current one included: 7 files, not 7 days. The size is approximate. Not checked: how the size of an existing file is counted when the process starts again on the same day. Source: tag v6.0.0 of `serilog/serilog-sinks-file`, `FileLoggerConfigurationExtensions.cs`, `FileSink.cs`, `RollingFileSink.cs`. Difference: "70 MB at most" is now "about".
2. Serilog 4.4.2: a sink registered with `WriteTo` runs inside a try/catch (`SafeAggregateSink`); its error goes to `SelfLog` and reaches neither the request nor the other sink. No `AuditTo` in the project. A file that cannot be created at the start becomes a `NullSink`. `SelfLog` is not turned on, so entries lost by a full disk are lost in silence. Source: `serilog/serilog` at commit 4591c03, `SafeAggregateSink.cs` and `LoggerConfiguration.cs`. No difference.
3. The largest request line and headers: not answered. The plan does not depend on it.
4. The endpoint is known when the request log runs: proven by test 3.
5. A client that leaves while its 429 is written raises nothing (`ErrorAnswer.WriteAsync`; `WriteAsJsonAsync` with no token swallows the cancellation). A client that has already left when the limiter runs, over the limit, is another case: the framework returns with no status and no `OnRejected`, so the status stays 200 and each one would be written as served. Source: tag v10.0.0 of `dotnet/aspnetcore`, `HttpResponseJsonExtensions.cs`, `RateLimitingMiddleware.cs`; `dotnet/runtime`, `PartitionedRateLimiter.T.cs`. Difference, in cycle 4:
   - `Program.cs:91` marks, on the same line and right after `UseRateLimiter`, the request that passed the limiter.
   - A request with status 200, cancelled and with no mark is a refusal by the limit: it counts for the warning of the window, which states 429. The mark is what keeps a served request whose client left in the log.
   - Test 13 (unit, `RequestLogEntriesTests`): cancelled and not marked, one warning and no "Request completed"; cancelled and marked, one "Request completed".
   - Test 14 (integration, real web server, `UseKestrel(0)`): the connection is aborted before the limiter; over the limit no entry of "Request completed" is written, and one warning.
   - Test 15 (integration, real web server, added after the review): under the limit, the connection is aborted while the action runs; one "Request completed" with status 200 and no warning. It proves that `Program.cs` puts the mark.
6. A preflight is answered 204 by `CorsMiddleware` before the limiter, also for an origin that is not allowed. Source: `Program.cs`, `appsettings.json`; tag v10.0.0 of `dotnet/aspnetcore`, `CorsMiddleware.cs`, `CorsService.cs`. Added to the weaknesses accepted; the separate issue is still to be created.
