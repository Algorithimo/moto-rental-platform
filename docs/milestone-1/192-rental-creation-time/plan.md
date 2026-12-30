# Issue #192: the creation of a rental answers above the target of 100 ms

## Practice

TDD, measurement first, the approach of the issue. No code changes before a number says where the time goes; then one
change at a time, each with its count of trips to the database, its test and its measurement. The answers do not change.

## What is measured, and at which level

| What | How | Where |
|---|---|---|
| Each trip of one `POST /api/rentals` to the database: what travels in it, how long it takes, the rows and bytes that come back, and the time of the application before it | A proxy between the API and PostgreSQL that reads the messages of the protocol (`measure.mjs`), so the binaries measured are the published code with no setting changed | `evidence/01` |
| The first requests of a fresh process, apart from the warm ones | The same, with motorcycles and drivers stored by an earlier process | `evidence/01` |
| The part of the state of the process and the part of the request | The image of the API with a quarter of a CPU and 0.5 GiB (the size of the published one) and 14 ms added to each trip; k6 of `perf/`, two runs in a row on one process | `evidence/02` |
| The number of trips, for good | An integration test with the exact list (`RentalCreationTripsTests`) | the suite |

### What a local measurement cannot tell

Here a trip to the database costs less than a millisecond. At the published API it leaves the region: the application is
in North Central US and the database in Central US (ADR 0002, change of 2026-12-23, for lack of capacity). Microsoft
publishes 14 ms for that round trip (median, 30 days to 2026-07-30,
[table](https://learn.microsoft.com/en-us/azure/networking/azure-network-latency), read on 2026-12-26); #18 measured
about 15 ms more for a request with one query. So the local time says little, and the local proxy of the published time
is the **number of trips**, then the rows read and the work of the processor. The runs with 14 ms and a quarter of a
CPU are a simulation: the processor is another one, and the time of the disk and of the network varies there. **No
number of this folder is a result of NFR-16**; that one comes from `response-time.yml` on `main`.

## Where the time goes

On `main` (f416901), warm: seven trips, about 5 ms of work of the application on a whole processor, and nothing else.
With 14 ms added to each trip the same request takes 118 ms at the median: the trips alone are above the target. Nothing is
read twice, there is no N+1, and the log, the binding and the mapping of the answer are below 2 ms together. What is
waste is in `evidence/01`: two trips for a savepoint, one for the lock, one for the commit, a second read that could
travel with the first, and every past rental of the driver and of the motorcycle, of which the rule needs the active one.

## Options

Trips without an `Idempotency-Key`; with it there are two more, to claim the key and to keep the answer (ADR 0009).

### PA-42: the lock in the creation of a rental

| # | Option | Trips | Good | Bad |
|---|---|---|---|---|
| 1a | No lock; the limit of the waits by `SET LOCAL` in a transaction around the save | 5 | BR-05 stays kept by the foreign key and the `FOR UPDATE` of the other two operations | Costs as much as option 2 and gives less |
| **1b** | **No lock; the limit is set on the connection by the same statement that reads the motorcycle (with change A, both), and the connection is kept until the save** | **3** | As 1a; the save is one statement and needs no transaction | A function call (`set_config`) inside a read, and a session setting: the pool clears it when the connection goes back, and a pooler in transaction mode (PgBouncer; none is used) would break it |
| 1c | No lock; the limit in the connection string | 3 | The simplest code | Limits every operation of the API, whose answers after a long wait would change |
| 1d | No lock; the limit as a timeout of the command | 3 | No SQL | A slow database would be told as "changed by another request", and a save that timed out may have been stored |
| 2 | Keep the lock, turn off the automatic savepoints | 5 | One line; the whole operation in the order of the lock | Two trips (about 28 ms) more than 1b, and two more than before #188 |
| 3 | As it is | 7 | Nothing to do | 98 ms of trips alone |

**Taken: 1b.** The rule for choosing was correctness first: no acceptance criterion of #188 may lose its proof.

| Criterion of #188 | Proof without the lock in the creation |
|---|---|
| A rental created between the read and the save of a change of plate: refused, the old plate stays | The same test, untouched: its rental never took our lock. Next to it, the same with the rental written by the API and held before its commit |
| A change of plate before the rental succeeds, and the rental too | The same test, untouched: the rental now waits in the foreign key |
| Fired together: sequential answers, nothing left waiting, and a change saved after the rental existed was refused | The same rounds. The order was read from the time each request noted before writing, which only meant something under the lock; it is now read from the database: a change that was done began its commit before the insert of the rental ended |
| No concurrent rental: as before | The same test, untouched |

One scenario of #188 changes its outcome: a change of plate that arrives when a rental has **read** the motorcycle and
not yet written. It waited and was refused; now it is done, and so is the rental. That is the order "change, then
rent" of the second criterion. The scenario is kept in both halves: before the insert (both done) and after it (refused).

### Other changes

| # | Change | Saves | Costs or risks | |
|---|---|---|---|---|
| A | Read the driver and the motorcycle in one statement | 1 trip | A repository method that reads two entities; the refusals keep their order, because the service still asks about the driver first | **taken** |
| B | Of the rentals of both, read the active one only | The rows of the past: with 50 past rentals each, about 8 ms of processor on a whole one (`evidence/01`) | An entity with part of its rentals, inside this operation only. Needed by A, or the rows would multiply | **taken with A** |
| C | Lock and read in one trip, for the change of plate and the delete | 1 trip in each | Another operation: not this issue | no |
| D | Savepoints off in the change of plate, the delete and the dispatcher | 2 trips in each | Another operation: not this issue | for the owner |
| E | Drop the check of the application, the index refuses anyway | Nothing: it is in memory | A guard and its order | no |

### Options that change no code, for the owner (listed, not taken)

- **The database and the application in one region.** It takes about 14 ms from every trip of every endpoint, more than any
  change of code here. It was tried in #18 and refused for capacity; it is a migration of the database, and `infra/`.
- A longer warm-up in the reading of D20: the second run on one process is lower than the first (`evidence/02`). Costs more
  records left in the published database.
- More samples: 30 say little about a 95th percentile. The same cost.
- ReadyToRun in the image: less compilation in the first requests. A larger image, and not measured.

## Test list, in order

1. The exact list of trips of a creation, with and without the key (starts green at 7 and 9: it describes what exists).
2. The list at 3 and 5, red; then the creation without the lock. The limit does not stay in the connection that goes back.
   The scenarios of #188 above.
3. The list at 2 and 4, red; then the two reads in one statement. Of the past rentals none is read. The refusals in
   their order: driver not found, driver that cannot rent, motorcycle not found.

## Verification

- [x] The suite: 412 unit and 303 integration; `PlateChangeRaceTests`, `ConcurrencyTests`, `IdempotencyTests` and the list of
  trips five times in a row (`evidence/06`).
- [x] Deliberate breaks: seven, each red (`evidence/05`).
- [x] Characterization identical to `main` (`evidence/06`).
- [x] The versions in turn: the trips one by one (`evidence/01` and `03`), k6 with 100 iterations and two runs each
  (`evidence/04`), and the simulation (`evidence/02`).
- [x] No change in the model; the checkers of artifacts and references (`evidence/06`).
- After the merge, by the orchestrator: `response-time.yml` on `main`, NFR-16 and RK-27, `result.md`.
