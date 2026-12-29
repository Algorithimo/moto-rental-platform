# Issue #21: plan

Approach of the issue: **bdd+tdd**, kept by the owner at the start of Milestone 1.

## How it is today, and after

| | Today | After |
|---|---|---|
| The rule "store a notification for a motorcycle of the cutoff year" | Inside the RabbitMQ consumer, between the code that reads the queue and the code that retries | A handler of the application with no type of a broker; the consumer reads the message and calls it |
| The cutoff year | 2024, written in the consumer | The setting `Notifications:CutoffYear`, 2024 when absent |
| The same event delivered twice | Two notifications (reproduced: `evidence/01-defect-reproduced.txt`) | One: the notification keeps the id of the event, and a unique index refuses a second row |

## Behaviour

1. **A motorcycle of the cutoff year.** Given the cutoff year 2024, when the platform hears that a motorcycle of 2024 was registered, then one notification is stored with the motorcycle, the year and the id of the event.
2. **Another year.** Given the cutoff year 2024, when the motorcycle is of 2023 or 2025, then nothing is stored.
3. **The same event twice.** Given an event already handled, when it is delivered again, then no second notification is stored and the delivery is accepted.
4. **Two motorcycles.** Given two motorcycles of the cutoff year, then two notifications.
5. **The cutoff year changes.** Given the setting 2025, then a motorcycle of 2025 produces a notification and one of 2024 does not.
6. **Two deliveries at the same moment.** Given the same event handled by many at once, then exactly one notification is stored and the others are answered as already handled.

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `The_same_event_delivered_twice_stores_one_notification` (through the real broker) | Integration | Red, against the code of today |
| 2 | `MotorcycleCreatedHandlerTests` (scenarios 1 to 5, and the refusal of the database answered as already handled) | Unit, fakes, no broker | Red (the handler does not exist) |
| 3 | `The_cutoff_year_of_the_notifications_comes_from_the_settings` | Integration, a host of its own | Red |
| 4 | `One_event_handled_many_times_at_the_same_moment_is_stored_exactly_once` | Integration, real database | Green; shown failing without the translation of the index |
| 5 | The two tests of #8 with the real broker | Integration | Green, unchanged |

## Options

| Option | Cost | Chosen |
|---|---|---|
| One handler for this event, called by the consumer | Small; a second event gets a second handler | Yes |
| A general dispatcher (event type to handlers) | More code and a registry, for one event | No |
| Idempotency by the id of the motorcycle | No new column, but two different events about one motorcycle would become one | No: the issue says by event id |
