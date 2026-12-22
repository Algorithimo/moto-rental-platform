# Issue #64: plan

## Triage

Label `bdd+tdd`: what a client perceives changes (who gets the rental, what the loser is told), with several cases. Scenarios first; the first test is the one that reproduces the defect.

## Behaviour (BDD)

Every scenario: **given** the API against a real PostgreSQL, and 12 requests sent at the same moment.

| # | Scenario | Today (`evidence/01-defect-reproduced.txt`) |
|---|---|---|
| 1 | **Given** one motorcycle and 12 drivers, **when** all ask to rent it, **then** exactly one rental exists and the other 11 are told "Motorcycle is not available" | 12 rentals, 12 answers of success |
| 2 | **Given** one driver and 12 motorcycles, **when** the driver asks for all, **then** exactly one rental exists and the others are told "Driver already has an active rental" | 10 to 12 rentals |
| 3 | **Given** one active rental, **when** it is returned 12 times with different dates, **then** exactly one return is accepted, the stored amount is the one of that answer, and the others are told "Rental is not active" | 12 accepted, 12 different final amounts (210.00 to 760.00); the row keeps one of them |
| 4 | **When** one plate is registered 12 times, **then** one motorcycle exists and the others are told the plate already exists | Already so: the retry of the service runs the check again and finds the plate |
| 5 | **When** one company number, or one licence number, is signed up 12 times, **then** one driver exists and the others are told it already exists | One driver (the unique index holds), but most losers get "An error occurred while creating the driver" |

## Options for the fix (the owner chooses; then an ADR)

**Rental creation: one active rental per motorcycle and per driver**

| Option | What it guarantees | What the loser sees | Cost | More than one API instance |
|---|---|---|---|---|
| A. Partial unique index (`Rentals` by motorcycle where active; the same by driver) | The data itself: no code path can store a second active rental | A unique violation at commit, translated by index name into the two existing messages | One migration, two indexes, one place that translates the violation | Holds: the rule is in the database |
| B. Atomic statement (insert only if no active rental exists) | **Not enough alone in PostgreSQL:** two statements running together do not see each other's uncommitted row, and both insert | – | Raw SQL outside the entity | – |
| C. Row lock (`SELECT ... FOR UPDATE` on the driver and the motorcycle, in a transaction) | Requests for the same motorcycle or driver run one after the other, for the code that takes the lock | The existing check answers, with the existing message; no translation | A transaction and raw SQL in the service; a fixed order of locks to avoid deadlock; a waiting request holds a connection | Holds: the lock is in the database |
| D. Optimistic concurrency (version on driver and motorcycle) | The second writer is refused, if every rental also writes to both rows | A concurrency error, translated | No new column with PostgreSQL (`xmin`), but an artificial write to two rows on every rental | Holds |

**Return: one completion per rental**

| Option | What it guarantees | What the loser sees | Cost |
|---|---|---|---|
| D. Optimistic concurrency on the rental row (`xmin` as version) | The second writer of the same row is refused | A concurrency error, translated into "Rental is not active" | A mapping and one place that translates; the entity keeps the rule |
| B. Atomic statement (update where still active) | The same | Zero rows changed, answered as "Rental is not active" | The update leaves the entity: the calculation would be written twice or moved |
| C. Row lock on the rental | The same | The existing check answers | A transaction and raw SQL |

**Registrations (plate, company number, licence):** the unique indexes already protect the data. Only the answer changes: the violation is translated, by index name, into the message the sequential refusal already gives.

**Recommended:** A for the creation (the only one where the rule cannot be bypassed by code written later), D for the return (the row being changed is the one that must be protected, and the calculation stays in the entity), and the translation of unique violations for the registrations. One open detail of wording: the issue says "already registered"; the API already answers "Plate already exists", "CNPJ already exists" and "CNH already exists" when the requests come one after the other. Recommended: keep the existing messages, so one cause has one message.

## Test plan (TDD)

Integration tests in `ConcurrencyTests`, already written and red for scenarios 1, 2, 3 and 5; scenario 4 is green and stays as a guard. After the choice: one scenario at a time, red to green, then the ADR, the divergence table of `docs/process.md` and the risk register (RK-06, RK-07, RK-26).
