# 0011. A rule about a motorcycle and its rentals is kept by a lock of its row

- Status: accepted (it adds to [0006](0006-concurrency.md), which stays as it is)
- Date: 2026-12-26
- Decided by: the repository owner (the options were shown with the defect reproduced)
- Issue: #188

## Context and problem

The plate of a motorcycle is not changed while it has an active rental (BR-05). The change read the rentals, checked and saved; a rental stored in between was not seen, and the change answered 200 ([evidence](../milestone-1/188-plate-change-race/evidence/02-red.txt)). The guards of ADR 0006 do not reach it: the change writes `Motorcycles`, the rental writes `Rentals`, so no index is violated and no version changes. How is a rule about two tables kept when the two requests meet?

## Decision drivers

- The rule holds under concurrent requests, with more than one instance of the API.
- The loser gets the refusal of the sequential case.
- A valid order is not refused: the plate changes and then the motorcycle is rented.
- No request waits for ever.

## Options considered

1. A lock of the row of the motorcycle, taken by the change of plate, the delete and the creation of a rental.
2. A version of the motorcycle, which the creation of a rental also writes.
3. Serializable isolation.

## Decision

- **Option 1**, in one method of the repository, `WithLockedAsync`: it begins the transaction, locks, reads, runs the work of the service and commits; an exception undoes everything. The services hold no SQL, and the lock cannot be taken without its transaction.
- **The mode is `FOR UPDATE`.** The weakest mode that conflicts with itself is `FOR NO KEY UPDATE`, and it was not enough: it does not stop `FOR KEY SHARE` [S1], the lock that the foreign key takes on the motorcycle when a rental is inserted. With `FOR UPDATE` a rental written by code that forgets the lock still waits for the change of plate, and the change for it. It costs nothing more here: a `DELETE`, and an `UPDATE` of a column with a unique index such as the plate, take that mode anyway [S1].
- **The lock and the read are two statements.** In read committed each statement sees what was committed when it began [S2]; a read in the same statement as the lock returned the rentals from before the wait, and the test of the defect was red.
- **The wait has a limit**, `SET LOCAL lock_timeout` of three seconds, for each lock of the transaction [S3], also the ones the save takes in a unique index. It answers 409, "The motorcycle was changed or deleted by another request. Read it again and repeat the operation", and is not tried again. The limit ends with the transaction [S4].
- **No deadlock between them:** each operation locks one motorcycle, before it writes anything.
- The indexes, the version of the rental and the foreign keys stay as they are.

### Consequences

- Good: the refusal comes from the check, in the words of the sequential case, with no translation.
- Good: a change of plate or a delete that met another delete now answers "Motorcycle not found" (404), as in sequence, where it answered 409.
- Good: before, a delete that met a row somebody kept waited 30 seconds three times and answered 500.
- Bad: the creation of a rental makes seven trips to the database where it made three, two of them for savepoints that nothing uses, on the endpoint that misses NFR-16 (#138); counted and measured locally in the [evidence](../milestone-1/188-plate-change-race/evidence/06-response-time-local.md).
- Bad: part of that cost buys little. With `FOR UPDATE` in the change of plate and in the delete, the foreign key alone keeps BR-05 when the creation takes no lock (seen in the deliberate breaks: the test of the defect stays green). What the lock in the creation adds is a check on what is stored now, the order from its read on, and the limit of its waits.
- Bad: a request that waits holds a connection, for at most three seconds at each lock.
- Bad: a holder that stops without closing its connection keeps the motorcycle until the database notices; meanwhile the others get the 409. The database ends the transaction of a process that dies; for a network that vanishes it has to give the connection up first.
- Bad: with an `Idempotency-Key` that 409 is kept like any other refusal, so repeating needs a new key ([ADR 0009](0009-idempotency-key.md)).
- Bad: when the answer of a commit is lost, the retry of a delete finds nothing and answers 404, although it was this request that deleted.
- What it costs: no money and no migration.

## Pros and cons of the options

### 1. Row lock

- Good: the second request reads what the first stored, so the existing check decides.
- Good: ADR 0006 held against a lock that it protects only the code that remembers to take it. For an insert of a rental that does not apply, because of the foreign key.
- Bad: a transaction, SQL written by hand in the repository, and a wait.

### 2. A version that the rental also writes

- Good: no wait held by the application; the tool already exists for the return.
- Bad: an artificial write to the motorcycle at each rental; and a rental is refused when the plate changed just before it, which is a valid order.
- A version that the rental does not touch keeps nothing: creating a rental does not change the row of the motorcycle.

### 3. Serializable isolation

- Good: no order of locks to think about; the database refuses any result that no sequence gives.
- Bad: every transaction that takes part has to use the level, and has to be ready to run again after a serialization failure [S5], which the creation of a rental does not do today.

## Sources

PostgreSQL 16, read on 2026-12-26:

- S1. [Row-level locks](https://www.postgresql.org/docs/16/explicit-locking.html#LOCKING-ROWS): the modes, the table of conflicts, and which `UPDATE` takes `FOR UPDATE`.
- S2. [Read committed](https://www.postgresql.org/docs/16/transaction-iso.html#XACT-READ-COMMITTED): it "starts each command with a new snapshot".
- S3. [`lock_timeout`](https://www.postgresql.org/docs/16/runtime-config-client.html): "The time limit applies separately to each lock acquisition attempt."
- S4. [`SET LOCAL`](https://www.postgresql.org/docs/16/sql-set.html): its effects "last only till the end of the current transaction".
- S5. [Serializable](https://www.postgresql.org/docs/16/transaction-iso.html#XACT-SERIALIZABLE): applications "must be prepared to retry transactions due to serialization failures".

The mode and the two statements were also seen here, by changing each and watching the test fail ([deliberate breaks](../milestone-1/188-plate-change-race/evidence/03-deliberate-breaks.txt)).

## Change of 2026-12-26: the creation of a rental takes no lock of its own

Chosen in #192 as the recommended option of open point PA-42, under the standing instruction; not yet confirmed by the owner. The text above is left as it was accepted, and holds for the change of plate and for the delete. Added here as [0002](0002-azure-services-and-cost.md) did, because the decision, a lock of the row, is not replaced: one of the three operations stops taking it.

**Why.** The lock took the creation of a rental from 3 to 7 trips to the database. The API is in North Central US and the database in Central US, and each trip costs about 14 ms (the median that Microsoft publishes, linked in the plan): seven of them are 98 ms, and NFR-16 gives the whole request 100. The consequence "part of that cost buys little" above was measured ([where the time goes](../milestone-1/192-rental-creation-time/evidence/01-where-the-time-goes-main.txt)).

**What keeps BR-05 now.** What already kept it: the insert of a rental takes `FOR KEY SHARE` on the motorcycle through its foreign key, which conflicts with the `FOR UPDATE` of the change of plate and of the delete.

- The rental is inserted first: the change waits for its commit, reads the rental and is refused.
- The change has the lock first: the insert waits in the foreign key, and both are done. The delete has it first: the foreign key refuses the insert, 404 as in sequence.

So `FOR UPDATE` is no longer a protection against code that forgets the lock: it is the guard. Weakening it to `FOR NO KEY UPDATE`, or dropping the foreign key, breaks BR-05, and a test goes red.

**How the wait keeps its limit.** The statement that reads the driver and the motorcycle also calls `set_config('lock_timeout', '3s', false)`, and the connection is kept until the save (`IRentalRepository.WithPartiesAsync`). The insert is one statement and needs no transaction. The setting belongs to the session; the pool clears it when the connection goes back, which a test checks. A pooler in transaction mode, such as PgBouncer, would lose it: none is used.

**What changes for a client.** No answer in sequence. In a race, a change of plate that arrives when a rental has read the motorcycle and not yet written it is now done, and the rental too, the valid order "change, then rent"; it waited and was refused before.

**What it costs.** The rental is created from a motorcycle read before the wait. Of it only the identifier and "has no active rental" are used, and for the second the unique index decides (ADR 0006).

**Options not taken:** keep the lock and turn off the automatic savepoints (5 trips); a transaction only for the limit (5); the limit for every connection of the API (it would change what other operations answer); a timeout of the command (it would not tell a wait from a slow database, and what timed out may have been stored). They are compared in the [plan of #192](../milestone-1/192-rental-creation-time/plan.md).

**Note of 2026-12-28 (#255).** Under the lock there are now two readings. The change of plate reads the motorcycle with its active rental only (`WithLockedAsync`); the removal reads the motorcycle alone and, in the same statement, whether any rental of it exists (`WithLockedForRemovalAsync`). Both are still statements of their own, after the lock. The decision does not change.
