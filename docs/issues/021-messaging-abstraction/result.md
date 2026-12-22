# Issue #21: result

## What was done

- The rule of the notification left the RabbitMQ consumer: `MotorcycleCreatedHandler`, in the application, with no type of a broker. The consumer reads the message, opens a scope and calls it.
- The cutoff year is the setting `Notifications:CutoffYear` (2024 when absent).
- The same event is stored once. A notification keeps the id of its event in a new column with a unique index (one migration); the handler checks before storing and treats the refusal of the index as "already handled".

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The handler has unit tests with no broker | `MotorcycleCreatedHandlerTests`: 8 cases with the fakes of the unit tests |
| The existing RabbitMQ integration tests still pass | The two tests of #8 pass unchanged |
| Delivering the same event twice stores one notification | `The_same_event_delivered_twice_stores_one_notification`, through the real broker; seen failing first (`evidence/01-defect-reproduced.txt`) |

Suite: 130 unit and 46 integration pass. The characterization differs only by the new column and its index (`evidence/02-after.txt`).

## What changed from the plan

- A test of many deliveries at the same moment against the real database was added. It showed that the check alone is not enough: with the translation of the index removed, the database refused eleven of twelve rows and the error went out raw.
- A notification is now stored in one write, already marked as processed. Before, it was stored and then updated; the stored row is the same.

## What was learned about the practice

Writing the scenarios first showed a case the issue does not name: two deliveries at the same moment. The pattern for it existed (ADR 0006), so it cost one index and one line.

## Risk register

RK-25 (the cutoff year is fixed in code): mitigation delivered; to re-rate at the review of the milestone. RK-08-like risks of the event being lost are unchanged (#56).

## Requirements and process

FR-07 is met (18 met, 3 partial, 13 planned). Divergence 8 of the process model is resolved, and the diagram of the registration was rebuilt.

## For the owner (nothing changed)

- The name of the queue still has "2024" in it (`motorcycle.created.2024`). It is a setting; renaming it leaves messages in the old queue, so it was not touched.
- A message that is not a valid event is logged and acknowledged, as before. Whether it should go to the dead-letter queue is a question for #23, where the transport changes.
- Rows stored before this change have no event id, so an old event delivered again would be stored again. Only a development database has such rows.
