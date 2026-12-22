# Issue #8: plan

## Triage

Label `tdd`: the behaviour (an event published, a notification stored for the cutoff year) is already described in the process model; what is new is the test against a real broker. BDD is skipped; planning is the test list.

## Test plan (TDD)

Integration level, in the project of #7. A second fixture starts PostgreSQL **and** RabbitMQ in containers (the images of the Compose file) and hosts the API with its real publisher and its real consumer. The fixture of #7, without a broker, stays as it is for the other tests.

| # | Test | Starts |
|---|---|---|
| 1 | A motorcycle of the cutoff year (2024) produces one stored notification, with the motorcycle and the year | **red**: the fixture with a broker does not exist |
| 2 | A motorcycle of another year produces none | green, then shown failing |

No fixed sleeps:

- Before a test acts, it polls the broker until the queue exists and has one consumer. A message published before the consumer has bound its queue would be dropped by the exchange, and the test would fail for the wrong reason.
- Test 1 polls the database until the notification appears, with a timeout.
- Test 2 cannot poll for something that must not happen. It registers the motorcycle of another year and then one of the cutoff year: the single consumer handles messages in order, so when the notification of the second appears, the first has already been handled. Then exactly one notification exists, and it belongs to the second.

Acceptance "tests fail if the consumer is not running": shown by removing the registration of the consumer and running the suite.

## Learning note

- **Practice:** TDD at the integration level, with a real broker in a container.
- **Alternative: a fake broker in memory.** Not chosen: the point of the issue is the path that has never run in a test (exchange, queue, binding, serialization, consumer).
- **Alternative: wait a fixed time and then assert.** Not chosen: slow when it passes and flaky when the machine is slow; the issue forbids it.
- **Alternative: the management API of RabbitMQ to know when the queue is empty.** Not chosen: the sentinel message gives the same certainty with no extra dependency.
