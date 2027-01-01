# 0008. An event is stored with the fact it tells, and the worker sends it

- Status: accepted under the owner's standing instruction; confirmed by the owner on 2026-12-29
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

- The behaviour was observed, not read: [red first](../milestone-1/056-outbox/evidence/01-red.txt), [deliberate breaks](../milestone-1/056-outbox/evidence/02-deliberate-breaks.txt), and the tests named in the [plan](../milestone-1/056-outbox/plan.md).

## Addition of 2026-12-27: the delay of the outbox can be seen, and the events are still found by polling

Made in #194. The text above is left as it was accepted and still holds: nothing of the decision is replaced, one measure is added to it and the signs that would reopen the question are written down. Added here as [0002](0002-azure-services-and-cost.md) did.

**Polling stays.** The dispatcher asks the table at each interval. The delay it adds is one interval (one second by default) while the worker is healthy, the query is served by a partial index that holds the waiting rows only ([plan of the query](../milestone-1/194-outbox-age/evidence/01-query-plan.txt)), and nothing else has to be operated. Nothing measured says that this is not enough; no measurement under load exists yet.

**The measure.** `GET /health/outbox` answers how many events wait, how many seconds the first of the line has waited and how many times it was tried. The API answers it, so it goes on answering while the worker is stopped, which is when it matters. It is not part of `/health/ready`: the API serves while nothing sends. The worker also writes the age and the attempts at each round in which an event waits. No alert and no threshold: they wait for a worker in the published environment (#23) and for measured values (#166).

What the numbers do not show: the dispatcher stores what it did at the end of its round, so during a round that is still running the events it already sent count as waiting and the attempt being made is not counted.

**Change data capture** (reading the changes of the table from the replication log of PostgreSQL, by logical decoding, instead of asking for them) is not adopted. It would be worth its cost with one of these, each measured:

1. A delay is required that is below the polling interval, and a shorter interval costs too much.
2. The age grows while the worker is healthy, because one dispatcher sending in batches does not keep up, and the limit is how the events are found rather than how they are published. A second dispatcher does not help: one sends at a time, to keep the order.
3. The polling query is among the costly ones of the database, or it keeps the database from idling where idling would save money.
4. Several consumers need the same stream of changes of the database.

What it would add to operate:

- A process that is always on and reads the log. The worker cannot sleep.
- A replication slot, which keeps the log it needs while nobody reads it ("even when there is no connection using them", S1). The storage grows until the reader returns, and the slot itself has to be watched; a limit (`max_slot_wal_keep_size`, unlimited by default, S3) trades the disk for a slot that can no longer be read from.
- Logical replication configured on the server: `wal_level` set to `logical` and at least one replication slot allowed (S2). `wal_level` can only be set at server start, and the level writes more to the log (S4).
- Delivery is still at least once: after a crash a slot may go back and send recent changes again, and the reader has to cope (S1). The consumers keep recognising a repeated event.

Whether the managed server of the published environment allows these settings was not verified.

Before any of it comes a baseline under a small load with polling (#195), so that a later design has something to be compared with. It was recorded on 2026-12-27, with how to run it again, in [the baseline of the outbox](../outbox-baseline.md).

Sources, PostgreSQL 16, read on 2026-12-27:

- S1. [Logical decoding concepts](https://www.postgresql.org/docs/16/logicaldecoding-explanation.html): replication slots, what they retain, and changes sent again after a crash.
- S2. [Logical decoding examples](https://www.postgresql.org/docs/16/logicaldecoding-example.html): the prerequisites.
- S3. [`max_slot_wal_keep_size`](https://www.postgresql.org/docs/16/runtime-config-replication.html).
- S4. [`wal_level`](https://www.postgresql.org/docs/16/runtime-config-wal.html).

## Addition of 2026-12-29: sent events are removed

Made in #268 (D143). The text above is left as it was accepted: its cost "nothing removes them yet" is what this section pays.

- **What:** an event sent `Outbox:RemoveSentAfterDays` ago or more (default 7) is removed, the oldest first, at most 500 in one statement. An event that waits has no `SentAt` and is never removed, however old it is or however often it failed. Seven days leave time to read `Attempts` and `LastError` of an event after a problem.
- **When and where:** by the worker, in a service of its own (`SentEventsRemovalService`), apart from the dispatcher and without its lock: a full round is followed at once by another, otherwise the next is one hour later, and so is the next after a failure. In the local stack that is the worker of the Compose file. In the published environment no worker runs until #23, and no event is sent there, so there is none to remove.
- **A delivery repeated after the removal** is still recognised: the consumer looks for the event in `MotorcycleEvents`, whose rows stay.
- **Left:** removal inside the round of the dispatcher (a slow or failing removal would delay the events and share their transaction); deleting the event when it is sent (loses the attempts, the last error and the time the issue asks for).

## Addition of 2027-01-01: the trace of the request waits with the event

Made in #42 (D275, D276). The decision above does not change: the outbox, the order and the delivery at least once are the same.

- **What:** the row has one more column, `TraceParent`, with the trace of the request that stored the event (the `traceparent` of W3C, 55 characters), or null. The request ended long before the event is sent, by another process, and the row is the only thing that crosses.
- **How it goes on:** the dispatcher publishes each event inside a span whose parent is that text, the publisher writes the current trace in the header `traceparent` of the message, and the consumer handles the delivery inside a child of it. A repeated attempt and a repeated delivery are one more span each, in the same trace.
- **It decides nothing:** an event with no trace, or with one that cannot be read, is sent and handled, in a trace of its own. The body of the message and the event are as before.
- **Left:** the trace inside the event (`Payload`), which would put a technical field in the fact; a link between two traces in place of a child, better when one message serves many requests, which is not the case.
- **Its cost:** with the broker out, the trace of the first event of the line gains one span for each attempt (PA-141). Replaced by the addition of #350 below.

## Addition of 2027-01-01: a failed attempt to send is not in the trace

Made in #350 (D284), by the decision of the owner on 2027-01-01 about PA-141. It replaces one thing of the section above: "a repeated attempt ... is one more span". The outbox, the waits, the order and the delivery at least once are the same.

- **What:** the span of a publication that failed, of any cause, is not exported. The trace of the request shows only the sending that worked, with the handling under it; while nothing can be sent it shows no sending.
- **Where the failures are:** in the row (`Attempts`, `LastError`) and in the warning of the worker, written inside that span and so with the identifier of the trace of the registration.
- **What stays:** a sending repeated after one that worked and was not marked, and a repeated delivery, are still one more span each.
- **Its cost:** when the broker got the message and its confirmation was lost, the handling of that delivery has as parent a span that is not there. How the dashboard draws it is in [the result of #350](../milestone-2/350-clean-trace-and-charge-trace/result.md).

