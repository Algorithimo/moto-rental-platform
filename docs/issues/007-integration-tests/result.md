# Issue #7: result

## What was done

- A project of integration tests, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests`, in the solution: the API runs in memory (`WebApplicationFactory`) against a PostgreSQL container started by the tests (Testcontainers, the image of the Compose file). The fixture applies the EF migrations; nothing calls `EnsureCreated`, because the environment is not `Development`.
- 16 cases from the 10 scenarios of the plan: the database created by migrations, registration of a motorcycle with its event, the repeated plate refused by the service and by the database, sign-up of a driver, the repeated company and licence numbers, the rental, the category B refusal, three simulations and the return with its final amount.
- The broker is replaced by a publisher that records, and no consumer starts; the clock is fixed on 10 June 2030.
- One line of production code: `Infrastructure` now declares the EF Core relational package (see the defect below).

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `dotnet test` runs the suite with Docker available and passes | `evidence/03-test-run.txt`: 92 unit and 16 integration pass, from the solution |
| The suite starts from an empty database created by migrations | `DatabaseTests`: every known migration is applied and none is pending; the model has no change waiting. Removing an index from the model without writing a migration made the whole suite fail (`evidence/02-tests-can-fail.txt`, second block) |
| A rental flow test asserts the final amount returned by the API | `A_return_2_days_late_charges_310_and_completes_the_rental`: 310.00 in the answer, read again through the API and in the stored row |

## A defect found, and how

The first run was red for a reason nobody planned: the fixture could not build the database context, because `Microsoft.EntityFrameworkCore.Relational` 10.0.16 could not be loaded (`evidence/01-first-red-ef-relational-version.txt`). `Infrastructure` compiles against 10.0.16, but that version arrived only through the design package, a private reference; a project that references `Infrastructure` received 10.0.15 through the PostgreSQL provider. The API worked because it references the design package itself. The worker process planned in #22 would have failed in the same way, unless it happened to reference the design package too.

- Cause proven by the resolved versions of both projects, quoted in the evidence. No `git bisect`: the state exists since the packages were set in #4, and the test that reproduces it is the suite itself, which did not exist before.
- Fix: the package is declared where it is used. The API resolves the same versions as before, so its behaviour did not change; the characterization was not run again for this reason.
- Risk register: it is RK-22 happening a second time (something that reads right and fails when run). The row records it. Two occurrences in three issues suggest raising its probability at the review of the milestone.

## How the TDD went

- Scenario 1 came first and was the real red: it forced the fixture, the test host and the fix above.
- Scenarios 2 to 10 describe behaviour that exists, so their tests passed on the first run. They were then shown failing: 8 deliberate changes (a setting of the test host, a mapping, two checks of the services, the publication, three rules), each restored with `git checkout` (`evidence/02-tests-can-fail.txt`). All 8 failed at least one test.
- Two commits: the suite with the fixture and the fix; the nine scenarios.

## What changed from the plan

- Nothing in the scenarios. The entry point of the API needed no change: with .NET 10 the `Program` class of top-level statements is visible to the test project.

## For the owner (nothing changed)

1. **Without the check of the service, a repeated plate reaches the unique index** and the request fails instead of being refused politely. This is the case of two requests at the same moment, already in #64.
2. **With the broker of the settings file left on and no RabbitMQ running**, the test host still answered most requests; only two tests failed. What the API does when the broker is away is #15.
3. **The suite needs Docker.** `dotnet test` on the solution fails on a machine without it; the unit tests alone do not (`dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests`). The pipeline of #9 has Docker.
4. Running the tests writes the log files of the API under `src/MotorcycleRental.Api/logs` (ignored by git).

## Decisions taken under the standing instruction

D29 to D31 in `docs/milestones.md`.

## What was learned about the practice

- Written as "given, when, then" first, the scenarios made it obvious what each test had to assert on both sides: the answer and the row.
- An integration test earns its cost on what unit tests cannot see. Here that was a library version, on the first run, before any assertion.
- EF Core refuses to migrate when the model has a change with no migration, so the fixture itself guards the second acceptance criterion; the explicit test only gives the failure a name.
- The amounts came from the characterization of #4 and #5. The golden master told the truth about today; the scenarios now say which of those answers are intended.
