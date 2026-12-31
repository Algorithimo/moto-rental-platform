# Plan of #41: OpenTelemetry traces and metrics for HTTP and database

Approach: tdd

Issue: [#41](https://github.com/Algorithimo/moto-rental-platform/issues/41). It depends on #17, which is closed. BDD is skipped: this is startup code, a filter and the text of a log line, and no rule of the business changes.

## Practice

Red, green, refactor, one test at a time. What is particular here is the point of observation: the tests that matter read **the bytes that leave the process**. A small web server of the test (`Support/RealWebServer.StartAsync`) takes the place of the dashboard and keeps every body it receives. Text is written as it is in the format of OTLP, so "this company number is not there" is proved over everything sent, whatever library wrote it and in whatever field.

Each of those tests first proves that something was sent (it looks for `INSERT INTO "Drivers"`, for example): an empty body has no personal data either.

## How it is today

| Subject | Today | File |
|---|---|---|
| Traces and metrics | None. No package of OpenTelemetry | `MotorcycleRental/src/MotorcycleRental.Api/MotorcycleRental.Api.csproj` |
| Identifier of a request | A Guid made at each request, in the header `X-Request-ID` and in the entry of the log | `MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs` |
| Identifier in a refusal | `traceId`, the whole `Activity.Current.Id` (`00-<trace>-<span>-<flags>`), which is in no line of the log. ADR 0007 says that it finds the request in the log, and it does not | `MotorcycleRental/src/MotorcycleRental.Api/Errors/ErrorAnswer.cs` |
| Log of the API | Serilog, console and file, in the default format, with no trace id | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs` |
| Log of the worker | The one of the host; nothing it writes belongs to a trace yet | `MotorcycleRental/src/MotorcycleRental.Worker/WorkerHost.cs` |
| Outgoing calls | Keycloak and the photos (API), the payment provider (worker) | `TokenAuthentication.cs`, `BlobStorageService.cs`, `HttpPaymentProvider.cs` |

## Design

### Parts

- `Infrastructure/Telemetry`: `AddTelemetry(services, configuration, serviceName, moreTraces)`. The API and the worker call it. It is there because the worker may hold no other type (principle 7 of ADR 0005) and must not get ASP.NET Core: its image has the plain runtime (`MotorcycleRental/Dockerfile`).
- The API adds what is only its own, the instrumentation of ASP.NET Core, through `moreTraces`.
- Setting `Telemetry:OtlpEndpoint`. Absent or empty: nothing is registered and nothing is sent, so tests, scripts and the templates of `infra/` do not change. A value that is not an absolute `http` or `https` address stops the start with the name of the setting, as the other settings do.
- Sent as OTLP over HTTP, in batches, by a thread of its own, where a failure stays. The code writes `/v1/traces` and `/v1/metrics` after the address, because the exporter adds no path to an address given by code. Each attempt has a limit of 2 seconds, and a batch that failed is not tried again (the default; nobody sets `OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY`).
- Service names: `moto-rental-api` and `moto-rental-worker`.

### Packages

Three, all 1.22.0, with no known advisory:

| Package | Project |
|---|---|
| `OpenTelemetry.Extensions.Hosting` | Infrastructure |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | Infrastructure |
| `OpenTelemetry.Instrumentation.AspNetCore` | Api only: it brings `Microsoft.AspNetCore.App`, which the image of the worker does not have |

An older advisory of the third (GHSA-6xq4-gr25-qg2x, high, fixed in 1.20.2) is only on the page of its repository, so the audit of the restore may not see one of this family. The page of advisories of the repository is read when the version is chosen, and `docs/guide/cloud.md` says so.

HttpClient, Npgsql and the runtime already publish their own sources and meters, so they are named and need no package: sources `System.Net.Http` and `Npgsql`; meters `Microsoft.AspNetCore.Hosting`, `Microsoft.AspNetCore.Server.Kestrel`, `System.Net.Http`, `System.Runtime` and `Npgsql`.

### What may leave (D261)

Nothing leaves because a library decided to write it. One processor, registered before the exporter, does this to each span:

| Of a span | What is done |
|---|---|
| Attributes | Only the ones of a list stay: `http.request.method`, `http.route`, `http.response.status_code`, `url.scheme`, `server.address`, `server.port`, `error.type`, `db.system.name`, `db.namespace`, `db.operation.name`, `db.collection.name`, `db.stored_procedure.name`, `db.query.text`, `db.response.status_code` |
| `url.path`, `url.query`, `url.full`, user agent, client address | Not in the list. The libraries hide the values of a query and send the path whole. The route says `/api/drivers/{id}`; the path is in the log, under the same trace id |
| `db.npgsql.data_source` | Not in the list: it is the name of the pool, which by default is the connection string without `Password` (host, user and the rest stay) |
| Text of the SQL (`db.query.text`) | Stays. It is the text of the command as written, every command of the platform sends its values as parameters, and Npgsql puts them in no attribute |
| Exceptions recorded in a span | The type stays; message and stack are left out. A message of PostgreSQL may quote a value (`invalid input syntax for type uuid: "..."`), and its detail quotes the document of a driver |
| Description of the status | Cleared: Npgsql writes there the message of an exception that is not of PostgreSQL |

For the exceptions, an `ActivityListener` with an `ExceptionRecorder` fills message and stack with an empty text; the default is written only when the name is not there yet. It listens to `Npgsql` and `System.Net.Http`, the two sources that record exceptions by `Activity.AddException`; the instrumentation of ASP.NET Core records none by default. A source added later has to be named there too. Events cannot be taken from a span that ended, which is why it is done before.

Metrics of `Npgsql`, HTTP and Kestrel keep only the tags of a list too, because `db.client.connection.pool.name` has the same connection string. The meter of the runtime has no text of ours and is left whole: taking a tag from an observed instrument would mix its series.

### What is not recorded

- Any address under `/health`, asked without end by programs.
- The span of a request refused by the limit (429), as #210 did for the log. The processor takes its "recorded" mark off, which works because it runs before the one that exports. The metric counts it.
- A command of the database that no request or call started: the worker looks at the outbox each second, and each look would be a trace. The rule is a sampler, which is told only the name and the kind of a span, not its source: with no parent, a trace begins when the kind is `Server` or the name is `System.Net.Http.HttpRequestOut`, and with anything else it does not (`postgresql` and `CONNECT <database>`, of Npgsql). With a parent, it follows the parent. #42 adds the kind of the consumer.

### The identifier of a request (D262)

- One text in three places: the trace id, 32 hexadecimal digits, in `X-Request-ID`, in every line of the log of that request and in the `traceId` of a refusal. The header keeps its name, so who reads it does not change. The entry says `TraceId: ` where it said `RequestId: `.
- It exists with telemetry off too: ASP.NET Core makes the activity by itself. With none, `HttpContext.TraceIdentifier` is used, as `ErrorAnswer` does today.
- The API begins its own trace and does not take the `traceparent`, `tracestate` or `baggage` of a client. The Guid of today is never chosen by the client; with the trace id taken from outside, a client could give two requests one identifier, or ask that its own be not recorded. Two things do it. The API registers a `DistributedContextPropagator` that reads nothing, and ASP.NET Core takes it from the services. And `AddTelemetry` sets the default propagator of the SDK to `TraceContextPropagator`, because with any other the instrumentation reads the header again. That second one is static for the process: every host sets the same value, so the order of the tests does not matter, but the red of test 3 with telemetry on is seen by running it alone. For #42 it means that a message carries the trace and no baggage. What goes out by HTTP is not changed.
- An answer replayed by an `Idempotency-Key` keeps the `traceId` of the first request in its body, as today, and has its own `X-Request-ID`.
- Every line of Serilog, console and file, gets `{TraceId}` in its format, with no fixed text around it, which would appear also in a line with no trace. A line outside a request has none.

### Compose

- Service `telemetry`: the Aspire Dashboard, `mcr.microsoft.com/aspire/dashboard:17.0.1` (MIT), in `motorcycle_rental_network` only. Its page is published on `127.0.0.1:18888`, with a token to sign in (`Dashboard__Frontend__BrowserToken`, from `TELEMETRY_DASHBOARD_TOKEN`, written by `init-env.sh`). The port that receives, 18890, is not published and asks for no key, which is its default: only containers of that network reach it. `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS` is not used, because it opens the page too.
- `ASPIRE_DASHBOARD_TELEMETRY_OPTOUT: "true"`: since 17.0 the dashboard sends its own usage data out by default.
- What it receives is in a temporary file inside the container and is lost when it stops; no volume. The image has no shell, so it has no health check, and `up --wait` proves only that it runs.
- `api` and `worker` get `Telemetry__OtlpEndpoint: http://telemetry:18890` and do **not** wait for it. They also get `stop_grace_period: 30s` (F7).
- The smoke test names the services it starts, and `telemetry` is not one of them. So the pipeline proves at each pull request that the API and the worker start and serve with an address configured and nobody there. Nothing in `.github/` changes.
- The smoke test gains three cheap checks: the address in `api` and in `worker` is the name of a service of the file, with the port 18890 (two places that have to agree); `telemetry` shares no network with the client agent (the check of the simulator, with one more name); a line of the log of the API that is not the entry of the request itself has the `X-Request-ID` of an answer.
- No line `image: postgres:` is added, so `run.sh` and `run-guide.sh` of `docs/` still find one.

### Decisions

| # | Decision | Not chosen, and why |
|---|---|---|
| D260 | OTLP over HTTP, only when `Telemetry:OtlpEndpoint` is set; the Aspire Dashboard in the Compose file; three packages, and the sources that .NET and Npgsql already have | See "Alternatives considered" |
| D261 | What leaves in a span or metric is a list of allowed names; no path, query, message or stack | A list of what is forbidden: a new version of a library that adds an attribute would leak until somebody noticed |
| D262 | The trace id takes the place of the Guid in `X-Request-ID`, in the log and in `traceId`; the API begins its own trace | A new header; the whole `traceparent` in the answer; keeping both identifiers, which the issue rules out |

No ADR: the receiver and the exporter are changed by a setting and one class, and no boundary between modules moves. The principle that changes is the second of ADR 0005, whose list of forbidden names gains `OpenTelemetry`.

## Alternatives considered

**Of the practice**

| Option | Why not |
|---|---|
| Verification only, looking at the dashboard | It shows the traces once. It does not stop a later update from sending a document, which is the risk here. It is used at the end, for the first criterion on the stack |
| Tests on spans in memory only | Does not see what the exporter adds. Used where a test asks about the shape of a trace, through a processor of the test; the absence of personal data is asked of the bytes |

**Of the design**

| Option | Why not |
|---|---|
| Jaeger, or Grafana with Tempo and Prometheus | Jaeger shows no metrics; the other is three or more containers. The local plan foresees one dashboard |
| Instrumentation of EF Core | One more package, and two spans for each command, one of EF Core and one of Npgsql. Npgsql also sees what does not pass through EF Core |
| Sending the logs by OTLP too | The issue asks to correlate them. They hold the path and the `sub`, so it would be a second channel to clean |
| Sampling a part of the requests | With one user, a rental would be missing when it is looked for. Volume is a question of the cloud (#308) |
| Trying a failed batch again | Holds memory and repeats spans, for data whose loss harms nobody |

## Test plan (TDD)

`Receiver` is the web server of the test. A provider of traces listens to the whole process, so a test looks for its own trace id and never counts all the spans.

### Order

| # | Test | Level | First red |
|---|---|---|---|
| 1 | `ErrorAnswerTests.The_trace_id_of_a_refusal_is_the_one_of_the_activity_and_nothing_else`: 32 digits; with no activity, the identifier of the context | Unit | The whole `00-...` |
| 2 | `RequestLogTests.One_identifier_is_in_the_header_in_the_entry_and_in_the_refusal`: a 404 with `X-Request-ID` equal to `traceId` and in the entry | Integration | Three texts |
| 3 | `RequestLogTests.An_identifier_sent_by_a_client_is_not_taken`: two requests with one `traceparent`, flag "not recorded", and a `baggage`; two new identifiers. A theory: telemetry off and on, because the instrumentation reads the header again by itself | Integration | The one sent |
| 4 | `LogLineTests.A_line_inside_a_request_has_its_trace_id_and_one_outside_has_none`: the logger of the API writes through the real sinks, the console (its output captured) and a file in a temporary folder, because each has a formatter of its own | Unit | No id |
| 5 | `TelemetrySettingTests`: absent and empty mean off; `http://telemetry:18890` is read; `telemetry:18890`, `ftp://x` and `/v1` stop the start naming the setting | Unit | No class |
| 6 | `TelemetryTests.A_rental_is_one_trace_with_the_request_and_its_commands`: `POST /api/rentals`; one span of the server with its route and 201, the two commands of `RentalCreationTripsTests` (`SELECT`, `INSERT INTO "Rentals"`) as its children, found by `db.query.text` because a new connection leaves a span too, trace id equal to `X-Request-ID`; and the Receiver got it. **First criterion** | Integration | Nothing received |
| 7 | `TelemetryTests.With_no_address_nothing_is_registered`: no provider of traces or metrics in the host | Integration | Starts green; seen failing by taking the condition out |
| 8 | `TelemetryPrivacyTests.No_personal_data_and_no_secret_leaves` (below) | Integration | Path, user agent |
| 9 | `TelemetryPrivacyTests.An_exception_of_the_database_leaves_its_type_and_no_value` (below) | Integration | The document, in the message and the detail |
| 10 | `TelemetryTests.Health_and_refusals_by_the_limit_leave_no_span`: `/health`, `/HEALTH`, `/health/ready`, a 429, then a request that is received; only that one is there | Integration | All are there |
| 11 | `TraceStartTests`: with no parent, a request received and an HTTP call begin a trace and a command of the database does not; with a recorded parent all are recorded; with one not recorded, none | Unit | No class |
| 12 | `TelemetryTests.The_metrics_tell_requests_calls_commands_and_the_runtime`: after a flush, one instrument of each meter; no `Username=` and no `Host=` | Integration | Nothing; then the name of the pool |
| 13 | `WorkerTelemetryTests.A_charge_is_a_trace_and_an_idle_look_at_the_database_is_not`: a worker with a provider of the test; one span with the method, the server and 201; no `OutboxMessages`; not the secret of the charges nor the id of the rental | Integration, broker | Nothing received |
| 14 | F1 to F9 (below) | Integration | See the table |
| 15 | `ArchitectureTests`, second principle: `OpenTelemetry` among the forbidden names | Unit | Seen failing with a use on purpose |

What stays green and is not edited: the other tests of `RequestLogTests`, which read the header and look for its text in the entry; `RentalCreationTripsTests` (telemetry adds no trip); `Refusals`.

### Tests 8 and 9: how the absence is proved

Test 8 does, in one host with the Receiver, everything that touches personal data, and then disposes the host so that the last batch leaves:

- a sign-up, with a name, a company number and a licence number found nowhere else in the suite, and a second one refused for the same document;
- the photo sent, replaced and read, so that the storage is called to write, list, read and remove;
- the driver read by id and by identifier; the motorcycles filtered by `?plate=`; a rental and its return, with an `Idempotency-Key`;
- an address that does not exist, with the company number in the path and an e-mail in the query;
- a `User-Agent`, a `baggage` and a `tracestate` with an e-mail; a token with name and e-mail; an expired token;
- the first token of the host, so that the keys are read from the provider;
- an event of payment signed, and one with a wrong signature.

Then, over all the bytes of traces and metrics: none has the name, the company number (with and without punctuation), the licence number, the e-mail, the plate, the `Idempotency-Key`, `eyJ` (how a token begins), the key of the storage, the password of the database, the secret of the events, `Username=` (the connection string), the name of a photo or the id of the driver. And they do have `INSERT INTO "Drivers"`, the route `api/drivers/{id}` and a call to the storage.

The calls to Keycloak and to the storage are in this test; the one to the payment provider is of the worker, in test 13.

Test 9 uses a connection with `Include Error Detail=true`, the worst case:

- a sign-up with `AnotherRequestBeforeTheSave`, so that the unique index refuses it: PostgreSQL writes the document in the detail. The client gets the 409 of today;
- during a request, a command that converts the company number to `uuid`: PostgreSQL quotes it in the message.

The bytes have `Npgsql.PostgresException` and not the number. Each rule of the processor is then taken out once, to see the test that keeps it fail.

### Failures of what the plan adds

The mechanism is a queue in memory, emptied by a thread that calls a receiver with a time limit. In every row **the client gets what it gets today**, with the same status and body.

| # | Failure | What the client is answered | What is stored | Test |
|---|---|---|---|---|
| F1 | Nobody at the address when the process starts (closed port, unknown name) | The API starts; `/health/ready` 200; a rental 201 | The rental. The spans are lost | `With_nobody_at_the_address_the_API_starts_and_a_rental_is_created`; the smoke test for both processes, by the name |
| F2 | The receiver takes the call and never answers | 201, while the Receiver still holds the export: no request waits for it | The rental. The batch is given up in 2 s and lost | `A_silent_receiver_holds_no_request` |
| F3 | The queue is full while the receiver is silent | Each request is answered; none waits for a place | The records of each request. New spans are dropped; memory does not grow past the queue | `With_the_queue_full_requests_are_answered`, with `OTEL_BSP_MAX_QUEUE_SIZE` and `OTEL_BSP_MAX_EXPORT_BATCH_SIZE` at 1 in the settings of the host (the defaults, 2048 and 512, are kept in production) |
| F4 | It fails half way: the receiver takes the traces and answers 503 to the metrics, or closes the connection in the middle | 201 | The rental, and the traces that were taken | `A_receiver_that_refuses_the_metrics_still_gets_the_traces` |
| F5 | The answer is lost after the receiver stored the batch | 201 | The rental. The batch is not sent again, so the span is there once | `A_batch_whose_answer_was_lost_is_not_sent_again`: a second request leaves, and the first span came once |
| F6 | The receiver comes back | The next requests as usual | What is asked after it is received with no restart; what was lost stays lost | `A_receiver_that_comes_back_gets_the_next_trace` |
| F7 | The process stops while the receiver is silent | A request that was running is answered before the stop, as today | What was committed. The last spans are lost. The process ends by itself, at most about 10 s later than today (see below) | `With_a_silent_receiver_the_host_stops_in_time`, API and worker: less than 15 s, with spans waiting; and C5 |
| F8 | The worker with nobody at the address | No client. The notification of a motorcycle and the charge of a return are made | The notification, and the charge accepted | `With_nobody_at_the_address_the_worker_stores_the_notification_and_asks_for_the_charge` |
| F9 | The client repeats a request with its `Idempotency-Key` while the receiver is down | The first answer, 201 | One rental | Part of F1 |

**What guarantees F7.** The library waits at its end at most 5 s for the traces and 5 s for the metrics, one after the other. Docker kills after 10 s by default, so the worst case would be killed at the limit. The 2 s of each attempt make it shorter in general, but several batches may wait, so they guarantee nothing. The guarantee is the pair: the 10 s of the library, and the `stop_grace_period` of 30 s in the Compose file. Where that file is not used, a kill at that point loses only telemetry: the host had already stopped its work, and what was committed stays.

The export is not traced by itself: in F6 the Receiver gets no span of a call to its own address.

### On the stack, before the merge

A disposable copy of the stack; outputs and screenshots go to `evidence/`.

| # | Check | Expected |
|---|---|---|
| C1 | One rental by the API; the trace opened at `http://localhost:18888/traces/detail/<X-Request-ID of its answer>` | The request and its commands of SQL. **First criterion** |
| C2 | `docker compose logs api`, looking for that id | The lines of that request and no other. **Second criterion** |
| C3 | The metrics page | Requests, connections of the database and runtime, for both services |
| C4 | The documents of the test driver looked for in the dashboard | Not found |
| C5 | `docker compose stop telemetry`, a rental, `start`, another; then `pause telemetry`, a rental, and `stop api worker` | All 201; the second is there; with the receiver paused, neither container ends with 137 (killed) |
| C6 | `bash MotorcycleRental/smoke-test.sh`, and once with a wrong name in the address of the worker | Passes; the second fails with the sentence of the check |
| C7 | The local command of `perf/README.md`, with telemetry off and on, three runs each | The two tables side by side. A local number is not a result of NFR-16 |
| C8 | `dotnet restore ... --force -p:AuditAsError=true`, and the advisories of the repository of OpenTelemetry .NET read | Exit 0 with the new packages, and none for 1.22.0. It is the first step of the work |
| C9 | The whole suite and every checker of the guides | Green |

### Commits

About eleven, each with a green build: the identifier (tests 1 to 3); the format of the log (4); the setting and the traces (5 to 7, 15); what may leave (8, 9); what is not recorded (10, 11); metrics (12); worker (13); failures (14); Compose, `init-env.sh` and smoke test; pages; result and evidence.

### Files

- **Code:** `Infrastructure/Telemetry/` (new), the `.csproj` of Infrastructure and Api, `Program.cs`, `RequestLoggingMiddleware.cs`, `ErrorAnswer.cs`, one small class of the API for the identifier and one for the format of the log, `WorkerHost.cs`. Tests in the two projects, with `Support/Receiver.cs`.
- **Stack:** `docker-compose.yml`, `init-env.sh`, `smoke-test.sh`. `infra/` and `.github/` are not touched.
- **Scripts that copy the stack:** `local-copy.sh` of #27 and of #28 get the port 18888 (as 15672, a port of five digits), or a copy would collide with the real stack.
- **Pages:** `README.md` (setting, address of the page); `docs/architecture.md` (the part, `telemetry` in the table, 13 services, "planned (#42, #43)"); `docs/threat-model.md` (drawing, TB-9, TM-55 treated, counts); `docs/risk-analysis.md` (RK-76); `docs/adr/0005-architecture-principles.md` (principle 2); `docs/requirements-specification.md` (FR-34 still planned, by #42 and #43); `docs/system-use-cases.md`, `docs/collaborations.md`, `docs/functional-test-cases.md`, `docs/ui-test-cases.md`, `docs/prototype/README.md` where they name #41 as open; `docs/milestones.md`, the roadmap pages; `docs/guide/testing.md`, `docs/guide/cloud.md` (the advisories) and `CLAUDE.md`. `Program.cs` and `RequestLoggingMiddleware.cs` move, so the checker of references is run and its lines read.

**RK-76 (new, security):** personal data or a secret leaves in the telemetry, because a library adds or renames an attribute. Kept by the list and by tests 8, 9 and 13. The other side of the same change, an attribute renamed and lost, is seen by test 6.

### Out of this issue

- The trace through RabbitMQ, the span of the consumer and the trace id in the log of the worker, whose lines belong to no trace until then: #42.
- The page that explains how to follow a rental, and who may open the view when published (TM-56): #43.
- Azure Monitor and the limit of volume: Milestone 5.

## Decisions for the owner

Both are planned with the recommended option and stop nothing.

- **PA-134. The API does not continue a trace begun by who calls it.** Recommended: keep it so; today no caller sends one on purpose. The cost: when the page of the front end has traces of its own, they will not join those of the API. The other option is to take the identifier of the caller, who could then repeat or choose it.
- **PA-135. The text of the SQL stays in the trace, with no value.** Recommended: keep it, because it is what shows which command took the time. It tells the names of tables and columns to who opens the dashboard, which asks for a token and answers on this machine only. The other option keeps the operation alone. To look at again before the view is published (#43, #308).

## Not confirmed

What this page says of the libraries and of the image was read on 2026-12-30 in the code at the tag of each version and in the official documentation. Nothing was run. Still open, with what answers each:

1. A real restore with the three packages at 1.22.0: they ask for `Microsoft.Extensions.*` 10.0.0 or newer and `System.Diagnostics.DiagnosticSource` 11.0.0 or newer, and the project resolves 11.0.1. Answered by C8, before any code.
2. The exact tags of the meters of ASP.NET Core on .NET 10, for the list of the metrics. Test 12.
3. Whether `http.client.*` counts the calls of the exporter itself. If it does, `result.md` says so: it is one more server in the metric, with no harm. Test 12.
4. Whether the size of a batch has to go down together with a queue of 1. Test F3.
5. That the format of the console sink 6.1.2, which is not the one of the Serilog library, writes `{TraceId}` in the same way. Test 4 and the smoke test.
