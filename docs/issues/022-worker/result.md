# Issue #22: result

## What was done

- New project `MotorcycleRental.Worker`: a host with no HTTP endpoint that registers the application, the infrastructure and the consumer of events.
- The API no longer registers the consumer. The registration left `AddInfrastructure` for `AddMotorcycleEventConsumer`, which only the worker calls.
- One Dockerfile, two targets: `worker` (plain runtime) and the default (the API). The Compose file has the service `worker`.
- The integration fixture with the broker starts the host of the worker next to the API; the notification tests did not change.
- The smoke test registers a motorcycle of the cutoff year and waits for the worker to store its notification; it also checks the user and the state of the worker.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| With Compose, registering a cutoff-year motorcycle produces a notification processed by the worker container | The smoke test, locally and in the pipeline; it fails when the worker cannot reach the broker (`evidence/02-after.txt`) |
| The API process no longer opens a consumer connection | `The_API_starts_no_consumer_even_with_a_broker_configured`, red before (`evidence/01-test-red.txt`); with only the API up, the broker has no queue and no consumer |
| All tests pass | 130 unit and 49 integration; the pipeline on the pull request |

## What changed from the plan

Nothing in the design. Two things came with it:

- The characterization script starts the worker next to the API, or its scenario would store no notification. Its result is identical to #21 except for the start with no broker: the API used to stop within 90 seconds and now stays up. That difference is the purpose of the issue.
- The workaround of #15 in `StartupTests` (removing the consumer by hand to test an unreachable broker) was deleted.

## What was not verified

- The README tells how to start the worker with `dotnet run`. What ran was the built worker through the characterization script, with the same settings.
- With only the API up, the broker listed no connection at all after one registration request; the publisher connects when first used, and that request was not checked for its answer. The claim proven is the one of the criterion: no queue and no consumer from the API.

## For the owner (nothing changed)

- The worker has no health endpoint. In Compose it is "running or not". How the cloud watches it belongs to the choice of the hosting service (#12) and to #23.
- With the broker unreachable, a registration still answers 500 after the motorcycle is saved (#56).
- ADR 0005 says "four projects"; it is the record of that decision and was left as written. The worker has its own structure test (`WorkerTests`).
