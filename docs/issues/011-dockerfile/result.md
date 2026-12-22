# Issue #11: result

## What was done

- `MotorcycleRental/Dockerfile`: two stages (SDK to publish, ASP.NET runtime to run), the process runs as the user without privileges of the base image (uid 1654), port 8080.
- `MotorcycleRental/.dockerignore`.
- `MotorcycleRental/docker-compose.yml`: the service `api`, built from the Dockerfile, started only after the database and the broker are healthy; the database gained a health check.
- `MotorcycleRental/smoke-test.sh` and the job "Container smoke test" in the pipeline.
- The `docker` ecosystem in Dependabot, for the base images (no major, like the SDK).
- The README says the one command.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `docker compose up` starts the API and its dependencies from a clean clone | `evidence/03-clean-clone.txt`: clone into an empty folder, one command, exit 0, four services running |
| `GET /health` answers 200 from the container | Same file, and `evidence/01-smoke-test-passes.txt` |
| The image does not run as root | `id` inside the container: uid 1654 (`evidence/03-clean-clone.txt`); the smoke test fails when the Dockerfile says root (`evidence/02-smoke-test-can-fail.txt`) |

## Verification list of the plan

| # | Check | Result |
|---|---|---|
| 1 to 3 | Clean clone, health, not root | Done, as above. Swagger answers 200 and a motorcycle was registered through the container |
| 4 | The smoke test passes | Yes, about one minute, nothing left running |
| 5 | The smoke test can fail | Three breaks, three failures with the reason (`evidence/02-smoke-test-can-fail.txt`) |
| 6 | The pipeline runs it | `evidence/05-pull-request-checks.txt` |
| 7 | Nothing else changed | 99 unit and 24 integration pass (`evidence/04-test-run.txt`) |
| 8 | Dependabot reads the Dockerfile | Not verifiable before the merge: Dependabot reads the file on `main`. To look at after the merge |

## What changed from the plan

Nothing in the deliverables. The plan said that the runtime image has no tool for a health check; that was not checked and the sentence was corrected.

## Findings for the owner (nothing changed)

1. **`/health` answers 200 with no database and no broker.** In the three deliberate breaks the health check passed every time; only the registration failed. The endpoint has no checks registered. For the deploy (#16) and the continuous deploy (#17) a health check that looks at the database is needed; it fits the scope of #15 or #16.
2. With a wrong database host the registration answers 400 ("an error occurred"), not 500: a failure of infrastructure is reported as an error of the client. It belongs with the open question of the status codes.
3. The API of the Compose file runs as Development (decision D41), so the schema comes from `EnsureCreated` and not from the migrations. The integration suite uses the migrations; the two paths give the same tables today, but only the tests prove the migrations.
4. The log files and the licence photos are written inside the container and are lost when it is removed. Durable storage is #24; logs to the console already exist.
5. `pgadmin` uses the tag `latest`; it starts with the one command and is the largest download.
6. Container names are fixed in the Compose file, so two copies of the stack cannot run at once on one machine (the smoke test asks for the development stack to be stopped).

## What was learned about the practice (smoke test, first use on a container)

- A smoke test is worth what it can fail on. Written from the acceptance criteria alone (health and user), it would have passed on a stack where nothing could be registered. Breaking the stack on purpose showed which checks carry weight.
- It asks from outside, like a client, and cleans after itself; that made it the same command locally and in the pipeline.
- It is not a test of behaviour: one registration, no assertion on the stored row. The integration suite does that.
