# Issue #211: plan

Approach: tdd

BDD is skipped: the consumer is an adapter with logic, and the business rule it serves (BR-04) exists already. The label fits.

## How it is today, and after

Read in `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs` on this branch.

| | Today | After |
|---|---|---|
| A failure that can pass (database out) | Three attempts, waits of 1 s and 2 s, then the dead-letter queue | Wait, give the event back to the queue, handle it again when it is delivered; no limit of attempts |
| An event that cannot be handled | Three attempts, then the dead-letter queue | The same |
| Events handled at the same time | No limit: no `BasicQos`, and the `async` handler of `Received` returns at its first `await`, so the next delivery starts | One |
| The worker stops during a wait | The wait does not know of the stop | The wait ends, the event is not acknowledged, and the broker keeps it |
| Sending to the dead-letter queue fails | The log says "requeue", the code calls `BasicNack(requeue: false)`. A message that no queue receives is not even seen as a failure: there is no confirmation, and the original is acknowledged | The event goes back to the queue after a wait, and is tried again |
| The acknowledgement fails | It is inside the `try` of the handling, so it counts as a failed attempt | It is not a failure of the event: it is logged, and the broker delivers the event again |

## Practice

TDD, one test at a time. The first test reproduces the defect against the real broker and the real database. The decision "wait or give up" is a pure function with unit tests, as the issue asks to assess; the containers prove only what depends on the broker, the database or the connection between them.

## Design

1. **The decision** is a static class in `Infrastructure/Messaging`, next to the consumer: given the error and the number of the attempt, it answers *keep in the queue* (`TransientFailures.IsTransient`), *try again* (any other error, attempts 1 and 2) or *dead letter* (any other error, attempt 3).
2. **The wait** is 1 s, doubled at each failure in a row, up to 60 s: the numbers of the outbox. The formula is in `OutboxSettings.WaitAfter`; it moves to one function in `Application/Common` that both call. They are constants, not settings.
3. **To keep an event** the consumer waits and then calls `BasicNack(requeue: true)`. It does not hold the event through the whole outage: one delivery is held for one handling and one wait. The number of failures in a row is a field of the consumer, back to zero when an event leaves the queue. A worker started again begins at 1 s.
4. **One at a time**: `BasicQos(0, 1, false)` before `BasicConsume`, and a semaphore of one around the handling, its wait and its acknowledgement. The first keeps the other events in the broker. The second is for a connection that drops in the middle of a handling: the broker delivers the event again while the old handling still runs.
5. **The stop**: every wait (the delay and the semaphore) takes the stopping token. When the worker is stopping, a failure is not judged: the event is left unacknowledged, and never sent to the dead-letter queue.
6. **The dead-letter send** uses a channel of its own, `mandatory`, with confirmation, as `RabbitMQPublisher` does. When it fails or no queue receives it, the event is kept as in 3. The lines both need become one internal helper in the refactor step.
7. **Nothing escapes the handler of `Received`**: it is `async void`, so an exception that leaves it ends the process. A failed `BasicAck` or `BasicNack` is logged, and the event is left to the broker.
8. **The log**: one warning for each failure that can pass, with the id of the event (`MessageId`), the failures in a row and the wait. The sentence says that the event stays in the queue.

`EventingBasicConsumer` stays, so `DispatchConsumersAsync` is not needed. Keep the log line "Motorcycle Event Consumer started": `perf/outbox-baseline.sh` reads it.

**What waits behind an event that is retried:** all the others, in the queue. The database fails for all of them, and the outbox makes the same choice ([ADR 0008](../../adr/0008-transactional-outbox.md)). Behind an event that cannot be read they wait the 3 s of its attempts.

## Failures of each mechanism

In all of them the client is answered as today: the registration was already answered 201, `GET /api/admin/notifications` answers 200 without the notification until it is stored, and no status changes.

| Mechanism | What goes wrong | What is stored | Test |
|---|---|---|---|
| Wait and give back | The database refuses connections for longer than three attempts | Nothing meanwhile; one notification for each event after it returns; dead-letter queue empty | 1 |
| | The database accepts and never answers | The same: the driver gives up by its time limit, which is a failure that can pass | 1 (second case) |
| | It never ends | The events stay in the queue, with a warning at least once a minute plus the time of the attempt; nothing alerts (#166) | 2, 3: no limit in the decision or in the wait |
| | The answer of the database is lost after the row was stored | One notification: the next attempt finds the id of the event | 7 |
| | The worker stops during the wait, or during the handling | The event is in the queue; one notification after the next start | 8 |
| One at a time | Other events arrive while one is held | They stay in the queue, and are handled after | 6 |
| | The connection to the broker drops while one is handled, so its acknowledgement is lost | The event is delivered again and found as handled: one notification; never two at once; the consumer goes on | 9 |
| Dead-letter send | No queue receives it, or the broker does not confirm in 10 s | The event stays in the main queue, and is tried again with a growing wait; it is in the dead-letter queue when that one is back | 10 |
| | The confirmation is lost after the broker took it | The event can be in the dead-letter queue twice. Accepted: nothing reads that queue, and the other choice loses the event | None: the real broker cannot be made to do it on demand |

## Test plan (TDD)

### Support

In the integration project:

- **A worker of its own for each test**, from `ApiWithBrokerFixture`: `WorkerHost.CreateBuilder` with a RabbitMQ virtual host created for the test (`rabbitmqctl add_vhost` and `set_permissions`, as `perf/outbox-baseline.sh` does). The worker of the suite does not compete for the events, and the dead-letter queue, whose name is fixed in the code, belongs to the test. `OutboxDispatcherService` is taken out of this worker: it would send the events of the API to that virtual host. Events are published with `RabbitMQPublisher` on the same virtual host.
- **A door to the database**: a small TCP forwarder between this worker and PostgreSQL, with the states open, closed (drops the connections it has and each new one) and silent (accepts and forwards nothing). The other hosts and the assertions go straight to the database. The connection string of this worker has `Timeout=1;Command Timeout=1`.
- **A probe around `IMotorcycleCreatedHandler`**: calls the real one, counts the calls and the largest number at the same moment, can hold a call, and can fail once after the real one finished.
- A recording `ILogger<MotorcycleEventConsumer>`, as in `RequestLogTests`.

### Tests, in order

(U) unit, `MotorcycleRental.UnitTests`; (B) real PostgreSQL and real RabbitMQ, a new class `EventQueueTests` in the collection of `ApiWithBrokerFixture`.

| # | Test | Level | Expected at first |
|---|---|---|---|
| 1 | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns`, two cases: closed and silent. One event is handled first, so a session is open; the door shuts; three events are published; it opens after the fourth failed call or the first message in the dead-letter queue, whichever comes first. Asserts: one notification for each event, dead-letter queue empty, and a warning that names the first event and says it stays in the queue | B | **Red**: this is the reproduction. Output in `evidence/01-red.txt`. If it is green, stop: the issue is closed with that evidence |
| 2 | `A_failure_that_can_pass_keeps_the_event_in_the_queue_at_any_attempt` and `Any_other_failure_is_tried_three_times_and_then_set_aside` | U | Red (no class) |
| 3 | `Each_wait_doubles_up_to_one_minute_and_stays_there`, also for a very large number of failures. `OutboxSettingsTests` stays green when the formula moves | U | Red |
| 4 | `TransientFailuresTests`, one more row among the failures that can pass: "a session ended by the restart of the database" (`PostgresException` with 57P01) | U | Unknown, see "Not confirmed". If red, `TransientFailures` learns 57P01, 57P02 and 57P03. The retry of the motorcycle operations in the API then repeats these too, which is the case it was made for |
| | *Implement points 1, 2, 3 and 8 of the design; tests 1 to 4 green* | | |
| 5 | `An_event_that_cannot_be_read_is_set_aside_after_three_attempts_and_the_next_one_is_stored`: a body that is not JSON, then a good event. Asserts: one message in the dead-letter queue with the original body and `Attempts` 3 | B | Green: behaviour of today. Seen red by a deliberate break (a decision that always keeps) |
| 6 | `With_many_events_waiting_one_is_handled_at_a_time`: the probe holds the first of five; the queue still has four ready; released, all five are stored and the largest number at the same moment is 1 | B | Red: today all five are taken |
| 7 | `An_event_whose_answer_was_lost_after_it_was_stored_is_stored_once`: the probe fails once, as a dropped connection, after the real handler finished | B | Probably green. Break: skip the check of the id and the refusal of the unique index |
| 8 | `A_worker_stopped_before_an_event_is_finished_loses_nothing`, two cases: while it waits (door closed) and while it handles (probe held). Stops and disposes the first worker; the queue has one ready event; a second worker with the door open stores it once; dead-letter queue empty | B | Unknown for the code of before. Break: acknowledge when the wait is cancelled |
| 9 | `The_broker_that_drops_while_an_event_is_handled_does_not_make_two_at_once_and_the_consumer_goes_on`: the probe holds the first of two events; the broker stops and starts (`WithTheBrokerStoppedAsync`); wait until the queue has one consumer, one event unacknowledged and one ready; release. Both are stored once, the largest number at the same moment is 1, and a third event published after is stored | B | Red without the semaphore. "One ready" also proves that the limit survives the reconnection |
| 10 | `An_event_that_cannot_be_set_aside_stays_in_the_queue`: the dead-letter queue is deleted, an unreadable event is published, and a warning that it stays in the queue is awaited; the queue is declared and bound again. Asserts: one message in the dead-letter queue, and a good event published after is stored | B | Red: today the event is lost, with a log line that says it was sent |

Every wait of a test is `Eventually`; none sleeps for a fixed time. A test that ran green at first goes to `evidence/02-deliberate-breaks.txt` with its break.

### Checks after the tests

- `dotnet test MotorcycleRental/MotorcycleRental.sln`, whole suite; the time that the new class adds goes in `result.md`.
- `bash MotorcycleRental/smoke-test.sh`, output in `evidence/`.
- `bash perf/outbox-baseline.sh`, once: the consumer goes from no limit to one, and "notified" can move. The numbers go in `result.md`; the recorded baseline is not replaced.
- At the public URL only that the API still answers: no worker is published until #23.

### Acceptance criteria

| Criterion | Proof |
|---|---|
| Seen failing before the change | 1, `evidence/01-red.txt` |
| Stored once after the outage, dead-letter queue empty | 1 |
| Unreadable event set aside, the next ones handled | 5 |
| Never more than the chosen number | 6, 9 |
| Stopped worker loses nothing | 8 |
| The log tells that an event waits | 1 |
| Smoke test | The run in `evidence/` |
| RK-05 and the diagram | The documents below |

## Documents to change

- `docs/risk-analysis.md`: a dated note on RK-05, a line in section 6 (foreseen as RK-05, found by the security audit), and the version. Rating not changed: that is for the review of the milestone.
- `docs/process/build.mjs`, the note of `Task_Store`: tried again without limit while the failure can pass; an event that cannot be handled goes to the dead-letter queue after three attempts. Then `node docs/process/build.mjs`, and the P1 row of `docs/process.md`.
- `README.md`, section "Evento de moto cadastrada": what the consumer does with each kind of failure, and one at a time.
- `docs/test-plan.md`, row RK-05: add #211 and the database out.
- `docs/diagnosis.md`: the references to lines of `MotorcycleEventConsumer.cs` and `RabbitMQPublisher.cs` move. Run `check-references.mjs`. Nothing changes in `DependencyInjection.cs`.
- `CLAUDE.md`: one pattern (what the consumer does with a failure, and that #23 keeps the rule) and the counts of the tests.

**For #23.** The rule must hold there with no limit of attempts. If the managed broker counts deliveries and sets a message aside after some number, giving the event back is not enough by itself: check it when that issue is planned.

## Alternatives considered

| Question | Alternative | Why not |
|---|---|---|
| Practice | Unit tests with a false channel only | The questions are about the broker: what it keeps, what it delivers again, what it drops |
| How to put the database out | An interceptor that throws, as `FirstMarkingFails` | Quick, but the test would choose the error, and which errors a real outage gives is part of the question |
| | Pause or restart the container | A restart changes the port; a pause also stops the other hosts of the suite and never refuses a connection |
| How to keep the event | Hold it, unacknowledged, and retry inside the handler until it works | One less trip to the broker, but a broker that limits the time of an acknowledgement would close the channel in a long outage, and the consumer would stop in silence |
| | A retry queue with a time to live | Not blocked by one event, but one more queue to declare and operate, and every event fails anyway while the database is out |
| How many at once | Five or ten | Faster in a burst, but more connections when the database is weak, and no need measured: the dispatcher sends one at a time. The tests of `MotorcycleNotificationTests` already say "one at a time, in order", which only now becomes true |
| Pace | New settings | Nobody asked to change it; a constant becomes a setting in one line |

## Decisions for the owner

A failure that is neither of the event nor passing: a refused password, a missing table, an error of the program. The issue does not name it.

| Option | Cost |
|---|---|
| **Three attempts and the dead-letter queue, as today (recommended, and planned)** | While such a mistake lasts, good events are set aside, and nothing reads that queue |
| Only an event that cannot be read is set aside; everything else waits | No good event is set aside, but one event that meets an error of the program stops all the others until somebody acts |

It matters more in #23, where the worker signs in to the database with a token: a token that cannot be obtained may not count as a failure that can pass.

## Not confirmed

Answered after the plan by reading the source and the documentation of the versions in use (Npgsql 10.0.4, RabbitMQ.Client 6.8.1, RabbitMQ 3.13.7). Nothing was run: tests 1, 4 and 9 are still the proof.

1. `PostgresException.IsTransient` is true for 57P01, 57P02 and 57P03, and `TransientFailures` asks it. So test 4 should start green, `TransientFailures.cs` does not change, and the test is seen red by a deliberate break.
2. The automatic recovery applies `BasicQos` again before the consumers return. An acknowledgement with a number of the old connection is not sent. While the recovery has not finished, the acknowledgement throws (`AlreadyClosedException`): point 7 of the design.
3. The time limit of an acknowledgement is 30 minutes. The client does not reopen a channel closed for it: the consumer would stop with the process alive. The design never holds an event that long.
4. A classic queue has no limit of deliveries, and a queue declared with no arguments is classic unless its virtual host has another default type: create the virtual host of the tests with no such option. A quorum queue has a limit: see "For #23".
5. `DispatchConsumersAsync` is for `IAsyncBasicConsumer`: not needed here.

What error Npgsql gives in a real outage was not confirmed: test 1 shows.

## Left out

- A channel that the broker closes by itself while the connection lives (the main queue deleted, for example): the consumer stops and the process goes on, as today. The changes here remove one cause, a refused dead-letter send on the channel of the consumer.
- The "Fatal error" line that a normal stop writes today.
- A message whose body is `null`: logged and acknowledged, as decided in #21.
- What the log says of the content of an event that is set aside: #210.
