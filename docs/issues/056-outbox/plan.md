# Issue #56: plan

Approach of the issue: **bdd+tdd**. Practice: specification by example (the scenarios below) and TDD, as the issue names. The alternatives were weighed by the orchestrator under the owner's standing instruction: fault injection alone would cover the failures and leave the normal path unstated; both are used here, the scenarios say what and an injected failure (a stopped broker, a killed connection, a commit that fails) says when.

## How it is today, and after

| | Today (`main` at `0eae9cf`) | After |
|---|---|---|
| Registering a motorcycle | Saves the motorcycle, then publishes the event to the broker, inside the request | Saves the motorcycle and the event, in one transaction, and answers |
| Broker stopped | 500, the motorcycle stays saved, the event never exists, and a second try is refused by the plate | 201; the event waits in the table `OutboxMessages` |
| Who talks to the broker | The API publishes, the worker consumes | The worker does both; the API has no publisher at all |
| Published means | The bytes were written to a socket | The broker confirmed the message and put it in a queue |
| No worker | The event is in the queue | The event is in the outbox; nobody is notified until a worker runs |

## Behaviour

Each scenario is a test of the name in the last column. (U) unit, (I) integration with a real PostgreSQL, (B) integration with a real PostgreSQL, a real RabbitMQ and the two hosts.

| # | Given | When | Then | Test |
|---|---|---|---|---|
| 1 | the broker is reachable | a motorcycle of the cutoff year is registered | 201, the notification appears and the event is marked as sent | (B) `A_motorcycle_of_the_cutoff_year_produces_one_stored_notification_and_its_event_is_marked_as_sent` |
| 2 | the broker is stopped | a motorcycle is registered | 201, the motorcycle and one waiting event are stored, the attempts and the last error are visible in the row; when the broker returns the notification appears and the event is marked as sent | (B) `With_the_broker_stopped_a_registration_succeeds_and_its_notification_appears_after_the_broker_returns` |
| 3 | no worker runs, and no broker is configured | a motorcycle is registered | 201 and one waiting event with the data of the motorcycle | (I) `A_registered_motorcycle_is_stored_with_its_event_and_can_be_read_back` |
| 4 | a plate already registered | it is registered again | refused, and no second event | (I) `A_second_motorcycle_with_the_same_plate_is_refused_and_leaves_no_event` |
| 5 | the event cannot be stored | a motorcycle is registered | 500, and neither the motorcycle nor the event is stored | (I) `When_the_event_cannot_be_stored_the_motorcycle_is_not_stored_either` |
| 6 | twelve registrations of one plate | they arrive at the same moment | one motorcycle and one event, of that motorcycle | (I) `One_plate_registered_many_times_at_the_same_moment_is_stored_once_and_the_others_are_refused` |
| 7 | the save fails once for a passing reason | a motorcycle is registered | one motorcycle, one event | (I) `A_save_that_fails_once_for_a_passing_reason_stores_one_motorcycle_and_one_event` |
| 8 | the save reaches the server and the client sees a timeout | the retry runs | one motorcycle, one event (what the client is told is PA-3, unchanged) | (I) `A_save_whose_answer_is_lost_stores_one_motorcycle_and_one_event` |
| 9 | an event was published and marking it failed | the dispatcher runs again | the same event, with the same id, is published twice and one notification is stored | (B) `An_event_published_twice_because_marking_it_failed_produces_one_notification` |
| 10 | waiting events | two dispatchers work at the same moment | each event is published once, in the order of registration | (I) `Two_dispatchers_at_once_send_each_event_once_and_in_order` |
| 11 | a dispatcher died while sending | another one works | the events are not locked and all are sent | (I) `The_events_of_a_dispatcher_that_died_are_sent_by_another` |
| 12 | three waiting events, and the second fails | the dispatcher works | the first is sent; the second shows one attempt and the error; the third was not tried; later both go, in order | (U) `An_event_that_fails_keeps_its_place_and_the_ones_after_it_wait` |
| 13 | an event no queue would receive | it is published | the publication fails, so the event keeps waiting | (B) `An_event_that_no_queue_receives_is_not_taken_as_published` |
| 14 | the broker or the database keeps failing | the dispatcher runs | it waits longer each time up to the ceiling, never stops, and goes back to the normal pace when it works | (U) `OutboxDispatcherServiceTests`, `OutboxSettingsTests` |
| 15 | a motorcycle of another year | it is registered | its event is published as any other and the consumer stores nothing | (B) `A_motorcycle_of_another_year_produces_none` |

Scenario 15 is what happens today and is kept: the event is a fact about every motorcycle, and the year is a rule of the consumer (`MotorcycleCreatedHandler`).

How the broker is stopped in scenario 2: `rabbitmqctl stop_app` and `start_app` inside the container. The command returns when the listeners are closed or open, so nothing is guessed about time. Stopping the container was rejected because its published port changes when it starts again; pausing it was rejected because a paused broker accepts the message into its socket and delivers it later, which is scenario 9 and not this one.

## Decisions

Taken in the "recommended" mode of the owner; each is an open point to confirm.

### 1. The event is a row stored with the motorcycle

`OutboxMessages`: the id of the event (primary key), type, payload (`jsonb`), when it happened, position in the line, when it was sent, attempts, last error (at most 500 characters: the type and the message of the exception, on one line).

| Option | Cost | Chosen |
|---|---|---|
| A table written by the same `SaveChanges` | One table; the event leaves up to one polling interval later | Yes |
| Publish first and save after | An event about a motorcycle that may not exist | No |
| Read the log of the database (change data capture) | Another service to run | No |

### 2. The request does not talk to the broker

`IMessagePublisher` left `MotorcycleService`, and only the worker registers it. The publisher that only logged (`TempMessagePublisher`, used with the provider `None`) was removed: with nobody to call it, its one possible effect would be to mark as sent an event that went nowhere.

### 3. The worker sends, not the API

| Option | Cost | Chosen |
|---|---|---|
| The worker, next to the consumer | Where no worker runs, events wait. That is the published environment until #23 | Yes |
| The API | Works with no worker, but the API scales to zero: an event would wait for the next visitor, and a sleeping replica would have to be kept awake to send | No |

**Consequence for #23, found while writing this plan.** ADR 0002 and the target architecture have the worker at zero replicas, woken by the length of the queue. With the dispatcher in the worker that never happens: nothing enters the queue while the worker sleeps. #23 has to wake it by the outbox as well (a scale rule that queries the database, which has no password: not checked here) or keep one replica on. Hosting the dispatcher in the API avoids this and has the cost in the table. No worker is published today, so nothing breaks now; it is an open point for the owner before #23.

What is sent and what a failure does is a use case of the application (`Application/Outbox/OutboxDispatcher`), which knows `IMessagePublisher` only. The loop that calls it is in the infrastructure (`OutboxDispatcherService`) and names no broker; the worker registers it.

### 4. One dispatcher at a time, by a lock of the transaction

The orchestrator asked for `FOR UPDATE SKIP LOCKED` or an equivalent. Chosen: `pg_try_advisory_xact_lock`, taken in the transaction that reads, sends and marks.

| Option | Cost | Chosen |
|---|---|---|
| Advisory lock of the transaction | Two workers do not send faster than one; a number reserved in the code | Yes |
| `FOR UPDATE SKIP LOCKED` | Two workers send in parallel, but the second takes the events after the ones the first still holds: the order is lost, and so is decision 5, because the second does not see that the first is stuck | No |

Both give the rest: the database releases the lock when the holder dies, and an event published but not marked is published again with the same id, which the consumer discards.

### 5. A failing event blocks the ones after it

| Option | Cost | Chosen |
|---|---|---|
| Keep the order: stop at the first failure and try it again later | An event that can never be sent stops all the others until somebody acts. The row and one warning in the log for each attempt say which and why | Yes |
| Skip it and go on | The order is lost; needs a limit of attempts and a place for the abandoned ones | No |

Today almost every failure is the broker, which fails for all of them. With one type of event, one that cannot be read is an error of the program.

### 6. The pace is a setting

`Outbox:PollingIntervalSeconds` (1), `Outbox:BatchSize` (20) and `Outbox:MaxRetryDelaySeconds` (60). After a failure the wait starts at the interval and doubles up to the ceiling. The count is in memory: a worker started again tries at once. The other option was `LISTEN/NOTIFY` of PostgreSQL: no wait, but a connection kept open, and the polling is needed anyway for what was missed.

### 7. Published means confirmed

Found while designing scenario 2: the publisher wrote to a socket and returned. A message lost with the connection, or dropped by the exchange because no queue was bound yet (a known hurdle of this repository), would be marked as sent. The publisher now waits for the confirmation of the broker and fails when no queue receives the message. It also connects at the first publication and not in its constructor, so an unreachable broker is a failed attempt of an event and not an error in building the object.

Cost: one channel and one round trip for each event.

### 8. The outbox is a repository of the domain

By principle 8 of ADR 0005, what stores rows through the unit of work is persistence, an interface of the domain; `IOutboxRepository` is one, and its row is an entity next to `MotorcycleEvent`. The other option, an external service of the application, would need its own way into the transaction of the unit of work.

## The migration

One migration, `OutboxMessages`: one table with its identity column, and one partial index over the waiting events. Nothing that exists changes. The API of the version before works with the table there, so a roll back of the image needs no roll back of the database.

No new grant is needed: `MotorcycleRental/migrator/database-roles.sql` gives the role of the applications select, insert, update and delete on every table of the owner, and has default privileges for tables and sequences created later; an identity column needs no privilege on its sequence. Proven by `migration-check.sh` of this folder: the migrator of `main`, then the one of this branch, then a write as the role of the applications (`evidence/03-migration-grants.txt`). The local test of #162 counted the tables and the migrations, so its numbers went up by one; it passes.

## Out of scope

- **Cleaning the events already sent.** The table grows by one row (well under 1 KB) for each motorcycle registered, for ever. The index holds only the waiting ones, so the dispatcher does not get slower. An open point for the owner.
- `MotorcycleRental/docs/database_model_diagram.svg`, drawn by hand, does not show the new table; the README says so.
- `/health/ready` still asks the broker when one is configured, although the API no longer needs it. An open point.
- The answer of PA-3 (a commit whose answer is lost). The event is no longer lost in that case; the message to the client is #73.
- The public URL: no worker is published yet (#23), so events wait there.
