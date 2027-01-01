# Result of #42: one trace from the request to the notification

## What was done

- **The trace waits in the outbox with the event** (D275): the column `TraceParent`, null allowed, with one migration. `ToOutboxMessage()` fills it, so a new event gets it with no extra work.
- **The worker goes on with it** (D276): a span for each attempt to send, the header `traceparent` in the message, and a child span for each delivery, up to the answer to the broker. A failure tells its type and never its message.
- **Nothing depends on it:** an event with no trace, or with one that cannot be read, is sent and handled. The body of the message and every answer of the API are as before.
- **The log of the worker has the trace id** in each line written inside a span, on one line (D277). The smoke test asks for it on each pull request.

## Acceptance criteria

The tests are in `MotorcycleRental/tests`; the run on the local stack is [stack.txt](evidence/stack.txt), made by [stack.sh](evidence/stack.sh), and the pictures by [pictures.mjs](evidence/pictures.mjs).

| Criterion | State | Proof |
|---|---|---|
| 1. On the local Compose stack, registering a motorcycle of the cutoff year shows a single trace from the HTTP request to the insert of the notification | Met | C1: [the trace, with both services](evidence/c1-registration-trace.png), and [its last command, `INSERT INTO "MotorcycleEvents"`](evidence/c1-notification-insert.png) |
| 2. The test passes for the RabbitMQ transport | Met | `EventTraceTests.A_registration_is_one_trace_up_to_the_insert_of_the_notification`, through PostgreSQL and RabbitMQ in containers |

The whole suite: 878 unit and 881 integration tests before, 887 and 889 after, none failing ([suite.txt](evidence/suite.txt)). The runs that were red before the code are in [red-runs.txt](evidence/red-runs.txt), the rules broken on purpose in [breaks.txt](evidence/breaks.txt), and the checkers in [checkers.txt](evidence/checkers.txt).

## The checks on the stack

| # | Result |
|---|---|
| C1 | Pass: one trace of nine spans, five of the API and four of the worker |
| C2 | Pass: lines with the identifier in the logs of both. The first run failed: see the next section |
| C3 | Pass: 201 with the broker stopped, one notification after it returned, and [one trace](evidence/c3-outage-trace.png) of 32 s with the five attempts that failed, the one that worked and the delivery |
| C4 | Pass. With the log of the worker as it was, and with the header not written, it fails with the sentence of the new check |
| C5 | Pass: [the script of the migrator](evidence/migration.txt) applies the 13 migrations of the branch, also in an empty database, and counts 14 with the one it invents |
| C6 | Pass: the suite, the build with `-warnaserror`, `dotnet format` and the checkers |

## What changed from the plan

- **The formatter of the console is named in `appsettings.json`.** With `IncludeScopes` and `SingleLine` alone the log of the worker did not change: with no `FormatterName` .NET overwrites them with its old options. C2 found it, and no test of the suite reads the format of the console; the smoke test does.
- **One test more than the plan,** for a failure that its table did not have: the event is handled while the broker is out, so the consumer cannot answer. The delivery is marked as failed and comes again (`A_delivery_handled_while_the_broker_is_out_is_marked_and_comes_again`).
- **`messaging.system.name`** in place of `messaging.system`, and the destination written as the conventions say for RabbitMQ. Both were put in the plan before the code.
- **The tests of the trace wait for the parent of every span.** One failed in a run of the breaks for a reason of its own: the consumer finished before the sending had its confirmation, so the span of the sending was not kept yet.
- F1, F2, F3 and F5 were green from the start, because test 6 had asked for what they need. Each was then seen red with a rule broken on purpose. Test 5 too.
- `docs/diagnosis.md` has the numbers of the lines it cites moved, and no sentence changed. The plan said that it would not change.
- `OnlyDeadLetter` gained an overload in place of a third value, so `EventQueueTests` has no edit.
- The testing guide gained two hurdles: the formatter of the console, and the ports that Windows reserves.

## What was not checked

- The characterization (`docs/issues/004-dotnet10/run.sh`) was not run. By reading: the schema it writes gains the column, and no answer changes.
- Nothing was checked in the cloud, which is off and has no broker. Service Bus needs its own two steps, to write and to read the trace (#23).
- No search for personal data was made in the dashboard. Test 6 and F6 read the bytes that leave, and look for the plate, the ids of the motorcycle and of the event, and the text of a message that cannot be read.
- A trace that lasts for hours was not tried: C3 is of 32 s. Whether the dashboard still shows it whole depends on what it keeps.

## What was learned about the practice

- **Following the parent of each span proves more than the shared id.** With the header not read, every id of the trace up to the sending is right, and only the chain shows where it was cut.
- **A test of the shape of a trace depends on the order in which spans end**, which is not the order in which they begin. Waiting for the last step is not enough when two processes overlap.
- **The real stack found what a test level above it did not:** the setting of the log was right by the documentation and did nothing in the container.

## Open points

- PA-141: during an outage each attempt to send is one more span in the trace of the request.
