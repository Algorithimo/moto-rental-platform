# 0008. An event is stored with the fact it tells, and the worker sends it

- Status: accepted under the owner's standing instruction; to be confirmed at the gate of the phase
- Date: 2026-12-24
- Decided by: the recommended options were taken without waiting for the owner; the other options and their cost are below
- Issue: #56

## Context and problem

Registering a motorcycle saved it and then published an event, in two steps. When the second failed, the client got an error, the motorcycle stayed saved, its event never existed, and a second try was refused because of the plate. A rollback of the database cannot undo a message, and no transaction covers both. How does every registered motorcycle produce its event, whatever happens to the broker?

## Decision drivers

- FR-06: the event is not lost when the broker is unavailable.
- The answer to the client does not depend on the broker.
- The transport can change (#23) without touching this.
- The API scales to zero, so it cannot be trusted with work in the background.

## Options considered

1. An outbox: a table written in the same transaction, sent afterwards by the worker.
2. The same table, sent by the API.
3. Publish first, save after.

## Decision

**Option 1.** The registration stores the motorcycle and a row of `OutboxMessages` in one commit. A use case of the application (`OutboxDispatcher`) reads the waiting rows in order, hands each to `IMessagePublisher` and marks it as sent; the worker hosts it. The row keeps the id of the event, so a repeated delivery is recognised by the consumer.

- **One dispatcher at a time**, by an advisory lock of the transaction (`pg_try_advisory_xact_lock`). `FOR UPDATE SKIP LOCKED` was the alternative: it lets two send in parallel, and loses the order.
- **A failing event holds the ones after it**, and is tried again for ever, with a wait that doubles up to a ceiling. The alternative, to skip it, needs a limit of attempts and a place for the abandoned ones.
- **Sent means confirmed**: the publisher waits for the broker to say that the message is in a queue.

### Consequences

- Good: a registration succeeds with the broker stopped, and the notification appears after it returns. Kept by `MotorcycleNotificationTests`.
- Good: the API holds no connection to a broker and has no publisher.
- Good: a worker that dies releases its lock, and what it sent without marking is sent again.
- Bad: delivery is at least once. Every consumer has to recognise a repeated event.
- Bad: where no worker runs, events wait and nobody is notified. That is the published environment until #23.
- Bad: **the worker can no longer wake by the length of the queue alone**, as ADR 0002 planned: nothing enters the queue while it sleeps. #23 has to choose between a scale rule that also looks at the outbox and one replica always on. Neither was tried or priced here.
- Bad: one event that can never be sent stops all the others until somebody acts.
- Bad: the table grows by one row for each event, and nothing removes them yet.
- Bad: up to one polling interval (one second by default) of delay, and a small query at each interval.
- Bad: the dispatcher keeps its transaction open while it talks to the broker, with no time limit of its own: about 30 to 40 seconds with the broker out, and up to some 200 seconds for a batch of 20 with a broker that answers slowly (10 seconds for each confirmation). It holds one connection and delays the cleaning of dead rows; it does not block the writes of the API. Found by the review, not measured.
- Bad: "in order" is the order of the rows the dispatcher can see. Two registrations stored at the same moment may be sent in the other order; none is lost, and the consumer does not depend on the order.
- What it costs: no money today. One migration.

## Pros and cons of the options

### 1. Outbox sent by the worker

- Good: the work in the background is in the process made for it.
- Bad: needs the worker to be running.

### 2. Outbox sent by the API

- Good: works where no worker is deployed, and leaves the scale rule of the worker as planned.
- Bad: stops when the API sleeps: an event waits for the next visitor, or a replica is kept on for it.
- Cost of changing to it later: one line in the start of the API and the publisher registered there; the use case does not change.

### 3. Publish first, save after

- Good: no table.
- Bad: announces motorcycles that may never exist, and the registration depends on the broker again.

## Sources

- The behaviour was observed, not read: [red first](../issues/056-outbox/evidence/01-red.txt), [deliberate breaks](../issues/056-outbox/evidence/02-deliberate-breaks.txt), and the tests named in the [plan](../issues/056-outbox/plan.md).
