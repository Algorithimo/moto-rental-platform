# Issue #56: result

## What was done

- Registering a motorcycle stores the motorcycle and its event (a row of `OutboxMessages`) in one commit, and no longer talks to the broker: it answers 201 with the broker stopped. The API has no publisher and no background work.
- A use case of the application (`OutboxDispatcher`), hosted by the worker next to the consumer, sends the waiting events in order, marks each as sent after the broker confirms it, and tries again for ever with a wait that doubles up to a ceiling. The row keeps the id of the event, so a repeated delivery is one notification.
- One dispatcher sends at a time (an advisory lock of the transaction), so the order is kept; a dispatcher that dies releases its lock.
- The publisher of RabbitMQ connects at the first message, waits for the confirmation of the broker and fails when no queue receives the message.
- Decision in [ADR 0008](../../adr/0008-transactional-outbox.md). One migration, one table.

## Proof

| Criterion | Proof |
|---|---|
| With the broker stopped, a registration succeeds and the notification appears after the broker returns | `MotorcycleNotificationTests.With_the_broker_stopped_a_registration_succeeds_and_its_notification_appears_after_the_broker_returns` (the broker of the test is really stopped and started); the start with no broker of the characterization went from 500 to 201 |
| The motorcycle and its row are saved together or not at all | `OutboxTests` and the tests of the registration (`When_the_event_cannot_be_stored_the_motorcycle_is_not_stored_either`, a save that fails once, a save whose answer is lost), `ConcurrencyTests` (twelve registrations of one plate: one motorcycle, one event) |
| An event published twice produces one notification | `An_event_published_twice_because_marking_it_failed_produces_one_notification` |
| Verified at the public URL | **In part.** After the deploy: the migration applied by the job and a registration answering 201 (`evidence/`). The notification cannot be seen there until a worker is published (#23); the issue stays open for that check |

Whole suite, run by the orchestrator: 296 unit and 190 integration pass (baseline 274 and 179); the asynchronous tests ran five times in a row for the reviewer with no failure. Characterization against `main`: the 35 answers identical; the schema gains the table; the start with no broker answers 201.

The first comparison of the orchestrator showed every date one day apart: the run of the branch was after 21:00 local and the one of `main` before. `main` was run again at the same hour and the answers are identical (a known hurdle since this issue; open point PA-25).

## Review

Approved at the first reading; seven deliberate breaks of the reviewer, each caught. Two costs it found were added to the ADR: the transaction held open while the dispatcher talks to the broker, and what "in order" means for two registrations stored together.

## Differences from the plan

- An advisory lock instead of `FOR UPDATE SKIP LOCKED`: with the second, two dispatchers would send in parallel and the order would be lost.
- One test was removed (`A_publish_that_fails_once_...`): the service no longer publishes; the same id across attempts is now proven by the tests of the outbox. The class `TempMessagePublisher` was removed: nothing called it.
- The smoke test of the image was changed and first ran in the pipeline of the pull request.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-20 (the worker hosts the dispatcher, and what that asks of #23), PA-21 (one dispatcher at a time; a failing event holds the others), PA-22 (sent rows are never removed), PA-23 (`/health/ready` of the API still asks the broker), PA-24 (the transaction open during the publish).
