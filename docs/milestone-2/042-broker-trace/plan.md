# Plan of #42: one trace from the request to the notification

Approach: tdd

Issue: [#42](https://github.com/Algorithimo/moto-rental-platform/issues/42). It depends on #41, which is closed. BDD is skipped: no rule of the business and no answer of the API changes.

## Practice

Red, green, refactor, one test at a time. The main test crosses the real parts: the API, PostgreSQL, the dispatcher, RabbitMQ and the consumer. It follows the parent of each span, from the insert of the notification back to the request. A shared trace id alone would also pass with a span hung in the wrong place.

The test host runs the API and the worker in one process. That two real processes are joined is proved by the smoke test, on each pull request.

## How it is today

| Subject | Today | File |
|---|---|---|
| Who publishes | Not the request: it stores a row, and the worker publishes it later. The trace of the request has ended by then | `MotorcycleRental/src/MotorcycleRental.Application/Outbox/OutboxDispatcher.cs` |
| The row | Nothing about the request that made it | `MotorcycleRental/src/MotorcycleRental.Domain/Events/OutboxMessage.cs` |
| The message | Id, time and type; no header | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs` |
| The client of RabbitMQ | 6.8.1, and the code writes no span around it | `MotorcycleRental/src/MotorcycleRental.Infrastructure/MotorcycleRental.Infrastructure.csproj` |
| The consumer | No span. Its commands of the database have no parent, so the sampler drops them | `MotorcycleEventConsumer.cs`, `Telemetry/TraceStart.cs` |
| The log of the worker | No line has a trace id | `MotorcycleRental/src/MotorcycleRental.Worker/appsettings.json` |

So the two steps the issue names, inject and extract, are not enough: **the trace has to wait in the outbox with the event.**

## Design

```
request (API)
 ├─ INSERT of the motorcycle and of the event, with the trace in the row
 └─ send MotorcycleCreatedEvent (worker, dispatcher)          one for each attempt
     └─ process MotorcycleCreatedEvent (worker, consumer)     one for each delivery
         └─ INSERT INTO "MotorcycleEvents"
```

- **One small class of the application, `Outbox/EventTrace.cs`**, over `System.Diagnostics` only (principle 2 of ADR 0005 forbids OpenTelemetry there). It has the `ActivitySource` `MotorcycleRental.Events`, the text of the current trace, the start of a span from a stored text, and the mark of a failure. The dispatcher, the publisher and the consumer use it.
- **The text** is the `traceparent` of W3C (55 characters), and only when the current activity has that format; otherwise it is null. No `tracestate` and no baggage (D262).
- **Storing:** `OutboxMessage` gains `TraceParent`, null allowed, at most 55 characters. `ToOutboxMessage()` fills it, so a new event gets it with no extra work. One migration, `OutboxTraceParent`: one column, no default, no index.
- **Sending:** the dispatcher opens a span of kind `Producer` around each publication, with the stored text as its parent, marked as remote: when the library drops a span, it still leaves one that says "not recorded" for a remote parent or for none, and nothing for a local one. It ends before the next event, so each event of a batch stays in its own trace.
- **Injecting:** `ConfirmedPublication` writes the header `traceparent` from the current activity. It is the one place where a message leaves, so the copy in the dead-letter queue has the header too.
- **Extracting:** the consumer reads the header before its first wait and opens a span of kind `Consumer` after its turn came (`_oneAtATime`). It covers the delivery up to the answer to the broker, with the attempts and waits inside.
- **No parent, or one that cannot be read:** the span begins a trace of its own. `TraceStart` gains the kinds `Producer` and `Consumer`. A parent marked as not recorded is followed: nothing is recorded.
- **Names and attributes:** the names of the spans come from our code, never from the message, because the list of D261 does not filter a name. The list gains `messaging.system.name`, `messaging.operation.type` and `messaging.destination.name`, the names of the current semantic conventions, which mark them "Development": they may still change. The destination is written as they say for RabbitMQ: `exchange:routing key`, and `:queue` after it in the consumer, all from our settings. A failure writes `error.type` and the status, never the message of the exception.
- **Log of the worker:** `appsettings.json` names the `simple` formatter of the console and turns on its `IncludeScopes` and `SingleLine`, so each line written inside a span has the trace id next to its text.
- `IMessagePublisher`, the body of the message and every answer of the API stay as they are. No package, nothing in `infra/`, `.github/` or `.claude/`.

### Decisions

| # | Decision | Reason |
|---|---|---|
| D275 | The trace waits in a column of the outbox | The publisher runs in another process, later. The row is the only thing that crosses |
| D276 | The consumer is a child, not a link; one span for each attempt to send and for each delivery | The first criterion asks for a single trace, and the convention allows a child when each message is handled alone, as here. What was repeated is seen as repeated |
| D277 | The lines of the log of the worker carry the trace id, on one line | One identifier finds the request in both logs (D262) |

ADR 0008 gains a dated addition about the column, as it did in #194 and #268. No new ADR: the outbox and the transport are the same.

## Alternatives considered

**Of the practice**

| Option | Why not |
|---|---|
| Verification only, in the dashboard | Shows it once. A change of the consumer could cut the trace later with nothing red |
| Unit tests with a false broker only | The type in which the broker gives a header back is exactly what can be wrong |

**Of the design**

| Option | Why not |
|---|---|
| The trace inside the event (`Payload`) | No migration, but the fact of the business would carry a technical field, in the message too |
| Only the header, with no column | The trace would begin in the worker and not in the request: the criterion fails |
| A link between two traces | Better when one message serves many requests. Here it is one to one, and the criterion asks for one trace |
| `RabbitMQ.Client` 7, which has traces of its own | A major version with another API, and the outbox would still need the column |
| The parent given to `IMessagePublisher` as a parameter | Changes the port and its six test doubles for what the current activity already carries |

## Test plan (TDD)

A provider listens to the whole process, so every test looks for its own trace id and never counts all the spans.

### Order

| # | Test | Level | First red |
|---|---|---|---|
| 1 | `StoredEventsTests.An_event_keeps_the_trace_of_who_stored_it`; with no activity, or one of another format, null | Unit | No property |
| 2 | `TraceStartTests`: rows for `Producer` and `Consumer` with no parent: recorded | Unit | Dropped |
| 3 | `OutboxDispatcherTests.Each_event_is_published_inside_the_trace_it_was_stored_with`: two rows of two traces in one batch; the publisher sees each one, kind `Producer`; after the round no activity is left | Unit | No activity |
| 4 | `OutboxDispatcherTests.A_failed_publication_tells_the_type_of_the_error_and_not_its_message` | Unit | No mark |
| 5 | `OutboxDispatcherTests.An_event_with_no_trace_or_with_one_that_cannot_be_read_is_sent`: null, `not-a-trace`; sent, in a trace of its own | Unit | No activity |
| 6 | `EventTraceTests.A_registration_is_one_trace_up_to_the_insert_of_the_notification` (below). **Both criteria** | Integration, broker | No span after the request |
| 7 | F1 to F8 (below) | Integration, broker | See the table |
| 8 | Smoke test: the line of the consumer in the log of the worker (`Motorcycle created event ... handled`) has the `X-Request-ID` of the registration. It is that line, because one of the dispatcher would have the id with no header in the message | Two processes | No line with the id |

**Test 6.** A host of the API with a `Receiver` and `KeptSpans`, next to the worker of the suite. It registers a motorcycle of 2024 with a plate found nowhere else, and waits for the spans. In `spans.Of(X-Request-ID)`:

- the command that has `INSERT INTO "MotorcycleEvents"` has the `process` span as its parent, that one the `send` span, and that one the request;
- there is one `send` and one `process`, with the three attributes and no `error.type`;
- the trace also has the command that stored the motorcycle, as a child of the request;
- the bytes at the `Receiver` have `INSERT INTO "MotorcycleEvents"`, and not the plate, the id of the motorcycle or the id of the event.

Seen red again on purpose, one at a time: without the column filled, without the header written, without the header read.

What stays green with no edit: `OutboxTests`, `EventQueueTests`, `MotorcycleNotificationTests`, `WorkerTelemetryTests` (an idle look at the database still begins no trace) and `TelemetryPrivacyTests`.

### Failures of what the plan adds

The mechanisms are a column, a header and two spans. In every row **the client was already answered 201 by the registration**, as today, and the trace never decides what happens to an event.

| # | Failure | What is stored | What the trace shows | Test |
|---|---|---|---|---|
| F1 | It waits: the broker is stopped | The motorcycle and the event, with its attempts and last error; after the broker returns, one notification | One `send` with `error.type` for each attempt, then one that worked, its `process` and the insert, all in the trace of the request | `With_the_broker_stopped_the_attempts_and_the_delivery_are_in_the_trace_of_the_request` |
| F2 | It does not end: the handler hangs | The event, in the hands of the consumer; no notification until it goes on | The request and the `send` are already received. `process` appears only when it ends; if the worker dies, that span is lost and the next delivery leaves another | `An_event_still_being_handled_does_not_hold_the_rest_of_its_trace` (`Probe.Hold`, then `Release`) |
| F3 | Half way: published and not marked as sent | One notification; the event marked as sent at the second time | Two `send`, two `process`, one insert, one trace | `An_event_sent_twice_is_one_trace_with_both_attempts` (`FirstMarkingFails`) |
| F4 | The answer is lost after the notification was stored | One notification | Two `process` with the same parent, the first with `error.type`; one insert | `A_delivery_whose_answer_was_lost_is_in_the_trace_twice` (`LoseTheNextAnswer`) |
| F5 | The header is missing, is not text, is not a trace or is 1,000 characters long | The notification | `process` begins a trace of its own. With a header marked as not recorded, none | `A_message_with_no_readable_trace_is_handled` (one worker, five messages) |
| F6 | The event cannot be handled | No notification; the message in the dead-letter queue with its `traceparent` | `process` with `error.type`, and without the text of the message or of the exception | `An_event_set_aside_keeps_its_trace_and_tells_no_content` |
| F7 | Another worker holds the lock of the outbox | The event, sent once by who has the lock | One `send`: who got no lock opens no span | Kept by `OutboxTests.Two_dispatchers_at_once_send_each_event_once_and_in_order`, which stays green |
| F8 | Nobody receives the telemetry, or it is silent | The notification | Lost | `WorkerTelemetryTests`, the two tests of #41, which now have a `process` span waiting |

Of the migration:

| Failure | What happens |
|---|---|
| A row stored before it | `TraceParent` is null: the event is sent and begins a trace at `send`. Test 5 |
| The worker starts before the API has migrated (Compose waits only for the API to start) | The read of the outbox fails, is logged and is tried again, as today on an empty database. The API serves only after migrating. Nothing is lost and no client sees it |
| The code goes back to the version before | The column accepts null, so the old code stores and sends as before |
| The worker has telemetry off | No span and no header: the message is the one of today. The suite runs its own worker like this |
| The API has telemetry off and the worker on | The stored trace says "not recorded", and the worker follows it: no trace, and the notification is stored |

### On the stack, before the merge

In a disposable copy made by a script like `docs/milestone-2/041-opentelemetry/evidence/stack.sh`, with a project name, ports and `.env` of its own. Nothing of the development stack is touched. There is no automatic search for personal data in the dashboard: test 6 and F6 read the bytes that leave.

| # | Check | Expected |
|---|---|---|
| C1 | A motorcycle of 2024 registered by the API; the trace opened in the dashboard by its `X-Request-ID`; screenshot | One trace with both services, from the request to `INSERT INTO "MotorcycleEvents"`. **First criterion** |
| C2 | That id looked for in the logs of `api` and of `worker` | Lines in both |
| C3 | `rabbitmq` stopped, a registration, two attempts, `rabbitmq` started | 201; one notification; one trace, with the failed attempts |
| C4 | `bash MotorcycleRental/smoke-test.sh`, and once with the header not written | Passes; the second fails with the sentence of the new check |
| C5 | `bash docs/milestone-1/162-migration-identity/local-transition-test.sh`, with 14 migrations in the history in place of 13 | Passes |
| C6 | Both test projects, run in parallel; build with `-warnaserror`; `dotnet format`; the checkers of the guides | Green |

C1 to C3 take about a minute after the images are built. C5 takes two to eight minutes, by the guide, and runs next to the suite.

### Commits

Six, each with a green build: the column and the migration (1); the span of the dispatcher (2 to 5); header and consumer (6); failures (7); log of the worker and smoke test (8); pages, result and evidence.

### Files

- **Code:** `Outbox/EventTrace.cs` (new), `StoredEvents.cs`, `OutboxDispatcher.cs`, `OutboxMessage.cs`, `OutboxMessageConfiguration.cs`, the migration and its snapshot, `ConfirmedPublication.cs`, `RabbitMQPublisher.cs` (two attributes), `MotorcycleEventConsumer.cs`, `TelemetryRegistration.cs` (the source), `TraceStart.cs`, `OnlyAllowedNames.cs`, `appsettings.json` of the worker.
- **Tests:** `EventTraceTests.cs` and `StoredEventsTests.cs` (new); `WorkerOfItsOwn.PublishText` takes a header and `OnlyDeadLetter` tells it.
- **Scripts:** `smoke-test.sh`; the count in `local-transition-test.sh`.
- **Pages that name #42 as open:** `README.md`, `CLAUDE.md`, `docs/architecture.md` (also the column, in the table and in the drawing), `docs/business-use-cases.md`, `docs/collaborations.md` (COL-02 and SUC-19), `docs/functional-test-cases.md`, `docs/process.md`, `docs/requirements-specification.md` (FR-34 stays planned, by #43 alone), `docs/system-use-cases.md`, `docs/roadmap.md`, `docs/roadmap.html`, `docs/milestone-2/roadmap-andamento.md`.
- **Other pages:** `docs/adr/0008-transactional-outbox.md` (addition), `docs/threat-model.md` (TM-55: the new names; TB-3: the header, which only who may publish can write, and which changes only the trace), `docs/risk-analysis.md` (RK-76: the new names), `docs/milestones.md` (D275 to D277, PA-141), `docs/guide/testing.md`. `docs/diagnosis.md` is a record and is not changed.

PA-142 and RK-79 are not used. PA-134 and PA-135 stay as they are.

### Out of this issue

- The page that explains how to follow a rental, and who opens the view: #43.
- The charge of a return joined to the request of the return: the issue names the messages only, and the charge is not one.
- Service Bus: #23. It will need its own inject and extract; the column and the spans serve it.

## Decisions for the owner

- **PA-141. During an outage, each attempt to send is one more span in the trace of the request.** Attempts grow apart up to 60 s, so a day without the broker leaves about 1,440 spans in the trace of the first event of the line, and that trace lasts as long as the outage. Recommended, and planned: keep it, because it shows why the notification was late. The other option is to record only the attempt that worked, and leave the failures to the log and to `LastError`. It stops nothing.

## Confirmed before the code was written

Research of 2027-01-01, in the source and the documentation of each library:

- `RabbitMQ.Client` 6.8.1 gives back a text header as `byte[]`. Test 6 crosses it too.
- OpenTelemetry 1.22.0, when its sampler drops a span, leaves one marked "not recorded" when there is no parent or a remote one, and none when the parent is local. With nobody listening to the source there is never one. The main branch of the library already differs in that line: read it again when the package is updated.
- With telemetry off, ASP.NET Core makes the activity of a request and marks it "not recorded".
- `Host.CreateApplicationBuilder` puts the trace id in the scopes of the log. The console writes them only when `FormatterName` is named too: found on the stack (C2), after this plan.
- PostgreSQL 16 does not rewrite the table for this column. `ALTER TABLE` takes an `ACCESS EXCLUSIVE` lock for a moment.
- `messaging.system` was replaced by `messaging.system.name` in the semantic conventions 1.45.0.

## Not confirmed

1. The insert of the motorcycle and the one of the event leave in one span of Npgsql or in two, and with which text. Test 6 asks only for a command with `INSERT INTO "Motorcycles"`.
2. Whether the dashboard shows a trace whose parts arrive minutes apart as one. Answered by C3.
