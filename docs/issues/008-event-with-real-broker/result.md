# Issue #8: result

## What was done

- A second fixture in the integration project, `ApiWithBrokerFixture`: PostgreSQL and RabbitMQ in containers (the images of the Compose file), the API hosted with its real publisher and its real consumer.
- Two tests of step 2 of the happy path, through the real exchange, queue and binding: a motorcycle of 2024 produces one stored notification; a motorcycle of another year produces none.
- `Eventually`, a small helper that polls with a timeout. No test sleeps a fixed time.
- No production code changed.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Both tests pass against a real broker container | `evidence/03-test-run.txt`: 92 unit and 18 integration pass from the solution; `evidence/02-three-runs.txt`: three runs in a row, all green, 7 to 8 seconds |
| Tests fail if the consumer is not running | `evidence/01-tests-can-fail.txt`, first block: with the registration of the consumer removed, both fail with "Not true after 20 s: one consumer on the queue" |

## How the TDD went

- The plan expected the first test red for lack of the fixture. In practice the fixture and the two tests were written in one step and the first run was green, so no red was seen before the code. The failing was shown afterwards, by four deliberate changes (`evidence/01-tests-can-fail.txt`): no consumer, the year rule widened, the year rule moved, and a routing key that no queue is bound to. Each failed the tests it should, and the widened rule failed only the "another year" test, which shows the sentinel does its job.
- One commit, because no production code was involved.

## What changed from the plan

- Nothing in the tests. The fixture of #7 gained three hooks so the broker fixture could extend it, and its obsolete constructor call was replaced (the build is back to 13 warnings).

## For the owner (nothing changed)

1. **A motorcycle registered before the consumer is listening leaves no notification.** The exchange drops a message that no queue is bound to, and the queue is declared by the consumer when it starts. In the tests this is a wait; in production it is a window at every start of the API. It is close to "the event can be lost" of the diagnosis (#56) and to the separate worker of #22.
2. A failed assertion of a timeout costs 20 seconds per test; a broken consumer makes the suite take about 47 seconds instead of 8.

## Decisions taken under the standing instruction

D32 and D33 in `docs/milestones.md`.

## What was learned about the practice

- With asynchronous work, the hard test is the one of absence. Sending a later message that must be handled turns "wait and hope" into a condition that can be polled.
- A readiness check belongs to the fixture, not to each test: the first version of the idea, without it, would have passed or failed depending on which side started first.
- Writing the fixture and the tests in one step skipped the red. The deliberate changes recovered the proof, but the order matters: next time the test is run before the fixture is complete.
