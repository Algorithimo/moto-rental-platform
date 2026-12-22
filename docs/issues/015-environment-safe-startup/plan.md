# Issue #15: plan

Approach of the issue: **tdd**. The practice named was kept by the owner at the start of Milestone 1. The owner also added the broker to the readiness check (the issue was edited on 2026-12-22).

## How it is today, and after

| | Today | After |
|---|---|---|
| Credentials | The two settings files carry the connection string and the user and password of the broker; the Compose file carries three passwords | None in a versioned file. The settings files have no credential (a test checks); the Compose file reads the passwords from `.env`, which `init-env.sh` writes with random values and git ignores |
| Messaging | RabbitMQ when `RabbitMQ:HostName` is filled, and the versioned settings fill it with `localhost` | `Messaging:Provider`: `None` (default) or `RabbitMQ`; an unknown value stops the start |
| Swagger | Only in the Development environment | `Swagger:Enabled`, off by default, on in Development |
| Schema | `EnsureCreated` in Development, with its error swallowed | The migrations, at start only when `Database:MigrateOnStartup` is on; a failure stops the start |
| Health | `/health`, with no check: 200 with no database and no broker | `/health` keeps that meaning (live); `/health/ready` asks the database and the configured broker and answers 503 when one does not answer |
| Compose | The API runs as Development | As Production, with the three settings turned on |

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_versioned_settings_file_has_no_password_and_no_connection_string` (two files) | Unit | Red |
| 2 | `Live_and_ready_answer_200_when_the_database_answers` | Integration, the host of the suite | Red (no ready endpoint) |
| 3 | `Ready_answers_503_when_the_database_is_unreachable_and_live_still_answers_200` | Integration, a host of its own | Red |
| 4 | `Ready_answers_503_when_a_configured_broker_is_unreachable` | Integration, a host of its own | Red |
| 5 | `Ready_answers_200_when_the_database_and_the_broker_answer` | Integration, real broker | Red |
| 6 | `Swagger_is_served_outside_Development_only_when_its_flag_is_on` | Integration | Red |
| 7 | `An_unknown_messaging_provider_stops_the_start_and_names_the_accepted_ones` | Integration | Red |
| 8 | `The_schema_is_created_by_the_migrations_at_start_when_asked` (an empty database) | Integration | Red |

Then, outside the test projects: the smoke test of the image, the image started alone with no setting, the search for passwords in the tracked files, the characterization, and the commands of the README run as written.

## Decisions taken (recorded as D48 to D52 in `docs/milestones.md`)

| Decision | Alternative not taken | Why |
|---|---|---|
| Settings, not the environment name | Keep `IsDevelopment()` and run the cloud as Development | The same image must behave the same everywhere |
| `/health` stays live, `/health/ready` is new | Put the checks behind `/health` | A platform restarts a container whose liveness fails; the meaning of the existing address does not change |
| Health check classes written here | The package of health checks for EF Core | Ten lines against a new dependency |
| Migrations at start behind a setting | Always at start; or never | Simple locally; #18 applies them from the pipeline |
| Random passwords in `.env`, no default in the Compose file | Defaults such as `${POSTGRES_PASSWORD:-postgres}` | A default is still a password in the repository |
