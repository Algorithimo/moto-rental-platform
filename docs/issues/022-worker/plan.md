# Issue #22: plan

Approach of the issue: **tdd**, kept by the owner at the start of Milestone 1.

## How it is today, and after

| | Today | After |
|---|---|---|
| Who reads the events | A hosted service inside the API | A worker process with no HTTP endpoint, on the same application and infrastructure |
| The API with a broker configured | Publishes and consumes; stops when the broker is unreachable | Only publishes; stays up and says "not ready" |
| Images | One, the API | Two targets of one Dockerfile: the API and the worker |
| Compose | postgres, pgadmin, rabbitmq, api | The same and `worker` |

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `The_API_starts_no_consumer_even_with_a_broker_configured` | Integration (the host of the API with RabbitMQ) | Red (`evidence/01-test-red.txt`) |
| 2 | The notification tests of #8 and #21, with the consumer now in the host of the worker started by the fixture | Integration, real broker and database | Red once the API loses its consumer, green with the worker |
| 3 | `The_worker_refuses_to_start_without_a_broker_to_read_from` | Integration project, no container | Red (the worker does not exist) |
| 4 | `The_worker_knows_nothing_of_the_API_or_of_HTTP` | Structure | Red (the worker does not exist) |
| 5 | `Ready_answers_503_when_the_broker_is_configured_and_unreachable`, without removing the consumer by hand | Integration | Green; the workaround of #15 is deleted |

## Verification outside the tests

| Acceptance criterion | Check |
|---|---|
| With Compose, a motorcycle of the cutoff year produces a notification processed by the worker container | The smoke test registers one and waits for the row; it is shown failing with the worker pointed at a wrong broker |
| The API process no longer opens a consumer connection | Test 1; and with only the API up in Compose, the broker lists no queue and no consumer |
| All tests pass | The whole suite and the pipeline |

## Options

| Option | Cost | Chosen |
|---|---|---|
| A console host (generic host) | No HTTP, small image; no health endpoint | Yes |
| A second web host with a health endpoint | A port and the web runtime for a process that serves no request | No |
| The same image with a switch at start | One image, but the API and the worker could not differ in runtime or scale rule without reading a flag | No |
