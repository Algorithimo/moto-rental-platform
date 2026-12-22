# Issue #15: result

## What was done

- **No credential in a versioned file.** The two settings files lost the connection string and the user and password of the broker; the defaults in code (`guest`) became empty. The Compose file reads its three passwords from `MotorcycleRental/.env`, which `init-env.sh` writes with random values and git ignores. The secret of the broker container of the tests is made up at each run.
- **Messaging by a setting.** `Messaging:Provider` is `None` (default) or `RabbitMQ`; an unknown value stops the start with the accepted values in the message.
- **Swagger by a setting**, `Swagger:Enabled`.
- **Migrations in place of `EnsureCreated`**, at start only when `Database:MigrateOnStartup` is on. A failure now stops the start; before, it was logged and the API went on without a schema.
- **Two health endpoints.** `/health` keeps its meaning; `/health/ready` asks the database and the configured broker.
- The API of the Compose file runs as Production. The smoke test, the script of the client agent and the characterization script were adapted.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Searching the repository finds no password or connection string with credentials | `VersionedSettingsTests` and the search in `evidence/02-after.txt` |
| The container starts with messaging set to none and answers /health | The image started alone, with no setting: `/health` 200, still up 25 seconds later (`evidence/02-after.txt`) |
| The readiness check fails when the database is unreachable, and when a configured broker is unreachable; each was seen failing | `Ready_answers_503_when_the_database_is_unreachable_and_live_still_answers_200`, `Ready_answers_503_when_a_configured_broker_is_unreachable`; and the image alone answers 503 |
| Swagger is reachable when the flag is on in a non-Development environment | `Swagger_is_served_outside_Development_only_when_its_flag_is_on`; the image as Production with the flag: 200 |
| Existing tests pass | 122 unit and 43 integration; the nine new ones were seen failing first (`evidence/01-tests-red.txt`) |

The characterization is identical except for the table of the migrations in the schema (`evidence/03-characterization.txt`).

## What changed from the plan

- The broker check was added to the issue by the owner before the work started.
- A comment in Portuguese with an accent stayed in `DependencyInjection.cs` above the new code: the byte-for-byte edit could not match it, and rewriting the line was not worth a change of encoding.
- The old passwords are still in the history of the repository. They were fixed values of local containers (the same on every clone) and protect nothing that is published; removing them would mean rewriting the history. Left as it is; said to the owner.

## What was learned about the practice

- Tests of the start need a host each. One small method in the fixture (`NewHost`) was enough; the tests stayed short.
- A background service that stops the host cannot be in a host whose test is about something else: the test of the unreachable broker takes the consumer out and says why.
- The test that reads the settings files is cheap and would have caught the passwords on the first day.

## Risk register

RK-11 (passwords in versioned settings reach the public environment): mitigation delivered; the row carries the reference, to re-rate at the review of the milestone. RK-04 (the image starts in the cloud): the image now starts with no setting and says it is not ready, instead of answering healthy.

## For the owner

- **One action on your machine.** The local volumes of the database and of the broker were created with the old fixed passwords, so the first `docker compose up` after this change fails to sign in. Once: `docker compose down --volumes` in `MotorcycleRental/` (it deletes the local data of development), then `bash init-env.sh` and start again. I did not delete your volumes.
- With RabbitMQ chosen and unreachable, the API still stops by itself. Unchanged here; it is what #21 and #22 change.
- The broker check opens a connection each time it is asked. Fine for a probe every few seconds; if the platform probes more often, the check can reuse the connection of the publisher.
- The log still goes to a file inside the container, and `UseHttpsRedirection` warns at start when there is no HTTPS port. Both belong to #16.
- Which time zone "today" uses in the cloud (left open in #6) is a setting to decide in #16.
