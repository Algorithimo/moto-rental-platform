# Issue #7: plan

## Triage

Label `bdd+tdd`: the tests describe what an API client perceives, with more than one case. Planning starts with the scenarios; each becomes a test named after it.

## Behaviour (BDD)

Every scenario starts from: **given** the API running against an empty PostgreSQL database created by the migrations, with no broker, and a clock fixed on 10 June 2030.

| # | Scenario | Criterion |
|---|---|---|
| 1 | **Given** the suite has started, **when** the database is inspected, **then** the migration history lists every migration, none is pending, and the model has no change waiting for a migration | 2 |
| 2 | **When** the administrator registers a motorcycle, **then** the API answers with its data, the motorcycle can be read back, one row exists, and one "motorcycle created" event was handed to the publisher | 1 |
| 3 | **Given** a registered motorcycle, **when** another is registered with the same plate, **then** the API refuses with "Plate already exists" and one row exists | 1 |
| 4 | **When** two motorcycles with one plate are saved without passing through the service, **then** the database refuses the second (unique index) | 1 |
| 5 | **When** a driver signs up, **then** the API answers with the data, the driver can be read back and the birth date is the day sent | 1 |
| 6 | **Given** a driver, **when** another signs up with the same company number, **then** the API refuses; and the database itself refuses a repeated company number or licence number | 1 |
| 7 | **Given** a motorcycle and a driver with category A, **when** the driver rents for 7 days, **then** the rental starts on 11 June, is expected back on 18 June, costs 210.00 and is stored as active | 1, 3 |
| 8 | **Given** a driver with category B, **when** the driver asks to rent, **then** the API refuses and no rental is stored | 1 |
| 9 | **Given** that rental, **when** a return is simulated 3 days early, on the expected day and 2 days late, **then** the amounts are 138.00, 210.00 and 310.00 and nothing is stored | 3 |
| 10 | **Given** that rental, **when** the motorcycle is returned 2 days late, **then** the API answers 310.00 as the final amount, the rental is completed, and the stored row has the same values | 3 |

The amounts and messages are the ones recorded by the characterization of #4 and #5.

## Test plan (TDD)

Integration level: HTTP in memory (`WebApplicationFactory`), EF Core and a real PostgreSQL in a container (Testcontainers, the image of the Compose file). One container for the suite; tables are emptied before each test; tests run in one collection, one at a time.

Order: scenario 1 first, because it builds the fixture and is the one that can be red for a real reason (configuration read before the test can change it, the entry point not visible, a pending model change). Then 2 to 10 in order. The behaviour already exists, so the later tests are expected to start green; each is then shown failing by changing a rule or a mapping on purpose.

Replaced in the tests: the broker (a publisher that records; the host name of RabbitMQ is empty, so no consumer starts) and the clock. Not replaced: controllers, services, validators, repositories, EF Core, PostgreSQL.

## Learning note

- **Practice:** specification by example, then TDD, at the integration level.
- **Alternative: EF Core in memory or SQLite.** Not chosen: neither enforces the unique indexes and types of PostgreSQL, which is the reason of the issue.
- **Alternative: the PostgreSQL of the Compose file.** Not chosen: the suite would depend on something started by hand and on what the last run left behind.
- **Alternative: a new database per test.** Not chosen: slower; emptying the tables gives the same isolation here.
