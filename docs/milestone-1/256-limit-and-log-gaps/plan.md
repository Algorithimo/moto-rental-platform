# Plan of #256: close the gaps of the request limit and of the log

Approach: bdd+tdd

The label stands. A client perceives two of the changes (what `/health`, the document and its page answer), each with several cases. The third, what an expected refusal writes to the log, has tests and no scenarios, as the issue says.

## Practice

BDD for what a client receives, TDD to build all three. The issue claims three defects read in the code, so the first test of each reproduces it, and its red output is saved before any line of production changes. One that does not fail is recorded in `result.md`, and its code stays as it is. The approvals the skill asks for were not waited for (loop of `CLAUDE.md`): each choice below is the recommended option.

### What the code does today

| Gap | Where |
|---|---|
| `/health` is outside the limit of requests but passes `RequestSizeMiddleware`: a declared length over 64 KB gets 413, and a body with no declared length is read there, before the endpoint. Only the 200 of such an endpoint is silent, so the 413 writes an entry, and a read that fails reaches `ErrorHandlingMiddleware`, which writes the exception | `Limits/RequestSizeMiddleware.cs`, `Middleware/RequestLoggingMiddleware.cs`, `Program.cs` |
| `UseSwagger` and `UseSwaggerUI` are registered before the request log, the error handling and the limiter, and answer without calling them | `Program.cs`, lines 79 to 84 |
| Seven `catch` blocks of expected refusals pass the exception to the logger | `RentalService`, `MotorcycleService`, `DriverService` |

## Alternatives considered

Of the practice: `tdd` alone was not chosen, because the statuses a client receives change in several cases; a script with a burst of requests as the proof was not chosen, because the pipeline does not repeat it.

### A limit in front of the API, in the cloud

The alternative the issue asks to assess: a gateway or a web application firewall before the container app.

- For: it would also stop what is not foreseen here, before it reaches the only replica.
- Against: it is a new Azure resource with a cost of its own, and none is authorized; the local and Compose environments would stay without it; it does not see what the application writes, so the stack of an expected refusal would remain; the address of the container app would have to be closed to any other way in.
- **Not chosen.** It stays the option if many addresses together become the problem, which this issue leaves out of scope. Its price was not looked up.

### `/health` and the body

| Option | Cost | Choice |
|---|---|---|
| The size middleware lets pass, without looking at the body, an endpoint marked `DisableRateLimiting` | One condition. Such an endpoint must never read a body, which a comment and a test say | **Chosen**: one mark tells the three rules (limit, silence, size), and they cannot disagree |
| `ShortCircuit()` on the endpoint | It would answer before the request log, so a failure would not be written, and before the limiter, so a preflight to `/health` would be free again (#232) | Not chosen |
| Hide the 413 of `/health` from the log | A body that cannot be read would still write a stack; the issue refuses it | Not chosen |
| Compare the path | `/health/` and `/HEALTH` are the same endpoint: a second rule to keep equal to the routing | Not chosen |

### The document and its page

| Option | Cost | Choice |
|---|---|---|
| Move the block of `Program.cs` that registers them to right before `MapControllers()`, after the whole pipeline | They also gain the time and identifier headers, the CORS policy, the limit of size and the shape of the errors | **Chosen**: "like any other address", with no new code |
| Move them to right after the limiter | The limit of size would not hold there: one more exception to explain | Not chosen |
| A limit of their own, or an answer kept in memory | A second counter and setting; the second is out of scope | Not chosen |

One opening of the page spends several requests of the 100. That is accepted; the number is measured and written in the result.

### Expected refusals in the log

| Option | Cost | Choice |
|---|---|---|
| In each `catch` of an expected refusal, log the message as a value: `"Business rule violation: {Reason}"` | Seven lines, in place | **Chosen** |
| The entities return the reason instead of throwing (the other option of PA-18) | Changes the domain and its tests for a gain only in the log | Not chosen |
| A filter in the configuration of the log that drops exceptions by type | It would also drop the stack of the delete that the code calls unexpected, which has the same type | Not chosen |

The messages are constants of the domain and of `UniqueViolations`, plus a year the server computes; none holds a value of the request, so `LogValue` is not needed.

What keeps the stack: `ConcurrencyConflictException` everywhere; `EntityNotFoundException` in the creation of a rental (a record deleted at the same moment); `BusinessRuleException` in `MotorcycleService.DeleteAsync`, whose comment says "Not expected under the lock"; everything of `ErrorHandlingMiddleware`.

## Decisions for the owner

**A refusal by a unique index is written as an expected refusal, without the stack.** When two requests pass the same check together, the index refuses one, and `UnitOfWork` turns it into the `BusinessRuleException` of the sequential check, with the same words (ADR 0006). The issue asks for the stack in "a conflict with another request", and this could be read as one.

| Option | Consequence |
|---|---|
| By type (recommended, planned) | The log does not tell whether the check or the index refused. A conflict is what the code already names so, `ConcurrencyConflictException`. An address cannot buy stacks by sending pairs of requests |
| Carry the database error inside the exception and log the stack when it is there | The race is visible in the log; changes `BusinessRuleException`, `UnitOfWork` and the seven `catch` blocks; many requests for one motorcycle write one stack each |

It enters `docs/roadmap-andamento.md` as PA-58.

## Behaviour (BDD)

The limit is 3 requests a minute for each address and the largest JSON body is 65,536 bytes, unless said otherwise. None of these requests stores anything in the database.

### `/health`

1. **A large body.** Given the limit of 3, when one address sends 10 `POST /health` with 65,537 bytes, half with the length declared and half without, then the 10 are answered 200 `Healthy`, the log has no entry of them, and the address still has its 3 requests.
2. **A body that cannot be read.** Given the real web server, when a client sends `POST /health` with `Transfer-Encoding: chunked` and a chunk size that is not a number, then it is answered 200 and nothing is written to the log, with or without a stack.
3. **A client that leaves in the middle of the body.** Given the real web server, when a client sends the first chunk of a body to `/health` and closes the connection, then no entry and no stack is written, and the next `GET /health` is answered 200. The client that left receives nothing more.
4. **No body.** Given an address past its limit, when it asks `GET /health`, then it is answered 200 and nothing is written.
5. **A failure of `/health`.** Given a health service that throws, when `/health` is asked, then it is answered 500 in the shape of the API, and the log has the entry of the request and the exception with its stack.
6. **The other endpoints.** Given a body of 65,537 bytes, when it is sent to each endpoint that takes a body, to `/health/ready`, to `/health/outbox` and to an address with nothing, then each is answered 413 "The request body is too large", and one entry is written for each. The photo keeps its own larger limit.

### The document and its page

7. **Under the limit.** Given the document turned on, when `/swagger/v1/swagger.json` and `/swagger/index.html` are asked once each, then both are answered 200 with their content, `X-Request-ID` and `Server-Timing`, and the log has one entry for each.
8. **Past the limit.** Given an address that asked for the document 3 times, when it asks for the document, for the page and for a file of the page, then each is answered 429 as problem details, "Too many requests. Try again in N seconds", with `Retry-After` N; the log has one warning for the window, not an entry each.
9. **One limit.** Given one address, when it asks for the document, the page and the plans, then the fourth request, to any of the three, is answered 429; and another address is served.
10. **The limit reached while a page opens.** Given an address with 1 request left, when a browser asks for the page and then for its files, then the page is answered 200 and the files 429 with `Retry-After`. The page is incomplete until it is opened again after the window; nothing waits in a queue.
11. **The document cannot be made.** Given a document whose generation throws, when it is asked for, then it is answered 500 in the shape of the API with no internal detail, the request spends the limit, and the log has its entry and the stack.
12. **Turned off.** Given `Swagger:Enabled` false, when the document or the page is asked for, then it is answered 404 "There is nothing at this address".
13. **A browser.** Given the default limit of 100, when the page is opened in a browser, then it shows the operations, and no request of it is answered 429.

The limiter takes no lock and has no queue (`QueueLimit = 0`), so a refused request never waits. A client that leaves before or while it is served was settled in #210 and has its tests; from now on the document follows the same rule.

## Test plan (TDD)

PostgreSQL is the container of the suite, and each integration test makes its own host with `ApiFixture.NewHost`. The limiter and its clock are real; no test waits for a window. Two supports are needed:

- integration: `Support/RecordedLog.cs`, a logger factory put in place of the one of the host, which keeps every entry (category, level, text, exception). It sees what the web server and the framework write too, not only one class. The tests look at Information and above, since the versioned settings write nothing lower;
- unit: `Support/RecordingLogger.cs` also keeps the exception of each entry. The text of an entry never holds the stack, so a test that reads only `Lines` proves nothing here.

"Nothing was written" is proven as in `RequestLogTests`: a later request to another address must appear, and only it.

| # | Test | Level | Scenario | Seen red |
|---|---|---|---|---|
| 1 | `RequestLogTests.Health_answers_200_whatever_the_size_of_the_body_and_writes_no_entry` | integration | 1 | Code of today: 413 and an entry each |
| 2 | `RequestLogTests.Health_with_a_body_that_cannot_be_read_answers_200_and_writes_no_stack` (raw socket, `UseKestrel(0)`) | integration | 2 | Code of today |
| 3 | `RequestLogTests.A_client_that_leaves_in_the_middle_of_a_body_to_health_writes_nothing` (raw socket) | integration | 3 | Code of today |
| 4 | `RequestLimitTests.Only_health_is_outside_the_limit_so_no_endpoint_outside_it_reads_a_body`: the marked endpoints of `EndpointDataSource` are exactly `/health`; its message says why | integration | rule of item 2 | Break: mark `/health/outbox` |
| 5 | `RequestLogTests.A_health_that_fails_is_written_with_its_stack` | integration | 5 | Break: silence every status of a marked endpoint |
| 6 | `RequestLimitTests.A_body_over_the_limit_is_refused_by_the_other_health_addresses_and_where_there_is_nothing` | integration | 6 | Break: the size middleware lets every request pass |
| 7 | `RequestLimitTests.The_document_and_its_page_are_refused_past_the_limit_with_Retry_After` | integration | 8 | Code of today: 200 without end |
| 8 | `RequestLogTests.Each_file_of_the_document_served_writes_one_entry_and_the_refused_ones_one_warning` | integration | 7, 8 | Code of today: no entry |
| 9 | `RequestLimitTests.The_document_the_page_and_the_other_addresses_spend_one_limit` | integration | 9, 10 | Break: the block moved back |
| 10 | `ServerTimingTests`: the document and the page join the cases that exist | integration | 7 | Before cycle 7 |
| 11 | `StartupTests.A_document_that_cannot_be_made_is_answered_500_in_the_shape_of_the_API` (a document filter that throws) | integration | 11 | Before cycle 7 |
| 12 | `StartupTests.Swagger_is_served_outside_Development_only_when_its_flag_is_on`: gains the page and the body of the 404 | integration | 12 | Break: the flag ignored |
| 13 | `ExpectedRefusalLogTests.An_expected_refusal_writes_its_message_and_no_exception`, seven cases | unit | item 4 | Code of today, each case |
| 14 | `ExpectedRefusalLogTests.What_nobody_expected_keeps_its_exception`, seven cases | unit | item 4 | Break: the exception removed from each `catch` in turn |
| 15 | `RequestLogTests.An_error_500_writes_its_stack` (database unreachable) | integration | criterion of the 500 | Break: the exception removed from `ErrorHandlingMiddleware` |

Scenario 4 and the 413 of the endpoints that take a body are already proven by `Health_is_never_limited_and_spends_no_limit`, `A_health_that_answers_200_writes_no_entry` and `A_body_over_the_limit_is_answered_413_by_every_endpoint_that_takes_one`. They stay as they are. Scenario 13 is checked by hand.

Cases of test 13, on the fakes of `Support/`; each also asserts the kind and the words of the answer, which are the ones of today:

| Operation | How it is refused |
|---|---|
| Sign-up of a driver | The commit fails with the refusal of a repeated identifier. The service has no reachable refusal by exception before the commit |
| Photo of the licence | The commit fails with a `BusinessRuleException` |
| Registration of a motorcycle | The plate exists |
| Change of plate | The motorcycle has an active rental |
| Creation of a rental | The motorcycle is taken |
| Simulation of a return | The date is before the start |
| Return | The rental was already returned |

Cases of test 14: `ConcurrencyConflictException` at the commit of the photo, the plate, the delete, the rental and the return; `EntityNotFoundException` at the commit of a rental; `BusinessRuleException` at the commit of a delete.

### Order

1. Write tests 1, 2, 3, 7, 8 and 13, run them on the code of today, save the output in `evidence/01-red.txt` (the path of the machine replaced by `<repo>`). Do not commit a red test: each enters the history with its cycle. Note the length of the entry of one expected refusal, with its stack, for the comparison in the result.
2. Cycle of `/health`: tests 1 to 6. In `RequestSizeMiddleware`, an endpoint with `DisableRateLimitingAttribute` goes to `next` before anything looks at the body; the comment says that such an endpoint must not read one.
3. Cycle of the document: tests 7 to 12. In `Program.cs`, move the block.
4. Cycle of the refusals: tests 13 to 15, one service at a time.
5. The deliberate breaks, in `evidence/02-deliberate-breaks.txt`; the whole suite, in `evidence/03-suite.txt`.

### Checks outside the suite

| Check | How | Expected |
|---|---|---|
| Browser, default limit | Run the API locally with the document on, open `/swagger` in a new browser profile, count its "Request completed" entries; open it again | The operations are listed, no 429; both counts in `result.md`, with a screenshot |
| Characterization | Build, then `docs/issues/004-dotnet10/run.sh net10.0 <name>` for `main` and for the branch, from a copy that names disposable PostgreSQL and RabbitMQ containers, as in `docs/issues/212-one-conversion/evidence/06-characterization.txt`. Never on the development containers: it drops the database | `diff` empty for responses, database, schema and start with no broker |
| Smoke test of the image | The pipeline ("Container smoke test") | Passes |
| Moved references | `node docs/issues/001-diagnosis/check-references.mjs`, also for `docs/process.md`; read the printed lines | `docs/diagnosis.md` cites lines 80, 97, 100 and 111 of `Program.cs`, which move |
| Line endings | `git diff --stat` | Only the lines meant |

**After the merge**, by another session:

- the deploy of the merge commit passes its smoke test, which already asks for `/swagger/index.html`, at most one request each 6 seconds, well under the limit;
- at the public URL, `/health`, `/swagger/v1/swagger.json` and `/swagger/index.html` answer 200, the last two now with `Server-Timing`;
- `POST /health` with 65,537 bytes answers 200;
- past 100 requests in a minute from one address, the document answers 429 with `Retry-After`. Spend the limit with `/api/rentals/plans`, not with the document.

### Files to touch

Production, five: `Program.cs`, `Limits/RequestSizeMiddleware.cs`, `Services/RentalService.cs`, `Services/MotorcycleService.cs`, `Services/DriverService.cs`.

Tests: `RequestLogTests.cs`, `RequestLimitTests.cs`, `StartupTests.cs`, `ServerTimingTests.cs` and `Support/RecordedLog.cs` (new) of the integration project; `ExpectedRefusalLogTests.cs` (new) and `Support/RecordingLogger.cs` of the unit project.

Records:

- `docs/risk-analysis.md`: a dated note in RK-12, rating unchanged. RK-38 is not used: the defect is the loss of the log past its cap, which RK-12 already tells since #210.
- `docs/roadmap-andamento.md`: the row and section of the task; PA-18 closed by #256; PA-58, the decision above; PA-59, a body that cannot be read at an endpoint inside the limit still writes a stack, at most as many as the limit allows (left, because the issue asks to keep what nobody expected).
- `docs/adr/0010-response-time-measurement.md`: row 4 of the decision, with a dated note: since #256 the document and its page pass the pipeline and have the header.
- `docs/milestones.md`: D130 (an endpoint outside the limit of requests is outside the limit of size and must not read a body), D131 (the document and its page spend the limit of every address), D132 (an expected refusal is logged by its message, by the type of the exception).
- `README.md`: the row of `RateLimit:PermitsPerMinute` says that the document and its page count.
- `docs/diagnosis.md`: the moved lines. `CLAUDE.md`: the two patterns (health addresses, log) and the test counts. `docs/roadmap.html`: #256 closed.

The records are shared with the session that works in parallel: write them last, after `main` enters the branch.

## Not confirmed

About our code:

- That `ConfigureTestServices` can replace the logger factory that `UseSerilog` registers, so that `RecordedLog` sees every category. If it cannot, record `ILogger<ErrorHandlingMiddleware>` and `ILogger<RequestLoggingMiddleware>`, as `RequestLogTests` does, and say that the web server is not covered.
- That a body with a bad chunk reaches `ErrorHandlingMiddleware` as an exception today. Test 2 answers it.

About a library:

- ASP.NET Core 10, Kestrel: after an answer to a request whose body was not read, the server reads and drops the rest for a limited time and closes the connection when it cannot, and it writes a bad body found there below Warning. If it writes a warning or an error with a stack, the criterion of the body that cannot be read is not met by the chosen design alone: bring the entry back to the plan before changing the level of any category.
- Kestrel has a largest body of its own (30 MB by default) and is expected to apply it only when the body is read, so `/health` would answer 200 there too. Add that size to test 1 on the real web server if it is confirmed.
- Swashbuckle 10.3.1: that both middlewares work when registered late in the pipeline; that the files of the page answer 304 to a browser that kept them (each 304 is one request and one entry); which files one opening asks for.
- Swashbuckle 10.3.1: that a document filter that throws makes the request throw (test 11).

About the database: nothing. No query, lock or transaction changes.
