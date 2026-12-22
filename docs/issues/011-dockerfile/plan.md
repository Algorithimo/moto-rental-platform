# Issue #11: plan

Approach of the issue: **verification, smoke test**. No scenarios and no unit tests: the deliverable is an image and a Compose file, and the question is "is it usable after one command?".

## How it is today, and after

| | Today | After |
|---|---|---|
| Image of the API | None | `MotorcycleRental/Dockerfile`, two stages, user without privileges |
| `docker compose up` | Database, pgAdmin and broker; the API is started by hand with the SDK | Also builds and starts the API, after the database and the broker are healthy |
| Proof that it works | None | `MotorcycleRental/smoke-test.sh`, run locally and as a job of the pipeline |

## Decisions taken under the standing instruction

1. **The API of the Compose file runs in the Development environment.** Today the schema is only created at start in that environment, and Swagger is only on there. Without it the container would answer `/health` and refuse every request for lack of tables. #15 replaces both conditions (migrations, a setting for Swagger); the line in the Compose file changes then. The alternative, changing the start now, is the scope of #15.
2. **The connection string of the container is written in the Compose file**, with the same local values the file already holds for the database service. Removing credentials from versioned files is out of scope here (the issue says so) and belongs to #15.
3. **The smoke test goes further than the acceptance criteria ask**: it also registers a motorcycle and looks again after 15 seconds, because this API answers `/health` and then stops by itself when it cannot reach the broker (known hurdle of #4). A health check alone would pass on a stack that is not usable.
4. **No health check of the API inside Compose**: whether the runtime image has a tool to ask with was not checked, and a check of `/health` would prove little (see the result). The smoke test asks from outside. A health check in the orchestrator comes with the deploy (#16).

## Verification list

| # | Check | Command | Expected |
|---|---|---|---|
| 1 | The stack starts from a clean clone | clone the branch to an empty folder; `docker compose up -d --build --wait` in `MotorcycleRental/` | exit 0; four services, the API running |
| 2 | Health from the container | `curl -s -o /dev/null -w "%{http_code}" http://localhost:8080/health` | 200 |
| 3 | Not root | `docker compose exec -T api id` | a uid other than 0 |
| 4 | The smoke test passes | `bash MotorcycleRental/smoke-test.sh` | "SMOKE TEST PASSED", exit 0, nothing left running |
| 5 | The smoke test can fail | three deliberate breaks: user root in the Dockerfile; a wrong host for the broker; a wrong host for the database | exit 1 with the reason, each time |
| 6 | The pipeline runs it | job "Container smoke test" on the pull request | pass |
| 7 | Nothing else changed | `dotnet test MotorcycleRental/MotorcycleRental.sln` | 99 unit and 24 integration pass |
| 8 | Dependabot reads the Dockerfile | `docker` ecosystem in `.github/dependabot.yml` | the file is accepted by GitHub |
