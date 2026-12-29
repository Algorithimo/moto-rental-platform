# Issue #188: a change of plate and a rental of the same motorcycle at the same moment

## Practice

BDD with TDD, the approach of the issue: one rule (BR-05) and several orders in which two requests can meet. Each order
is a scenario. The guard was chosen by the owner on 2026-12-26: the change of plate, the delete and the creation of a
rental read the motorcycle with a lock of its row, inside one transaction.

## The defect

`MotorcycleService.UpdatePlateAsync` reads the motorcycle with its rentals, checks, and saves. A rental stored between
the read and the save is not seen: 200, the new plate stored, and an active rental. The origin is in
`evidence/01-origin.txt`.

## What the lock does to "between the read and the save"

The test written first by the review of #181 plays a whole rental between the read and the save of the change. With the
lock that moment no longer exists for another request: a rental sent there waits for the change of plate, and a test that
waited for the rental before saving would wait for itself. So the order is forced in another way, that is true with and
without the lock: **the rental is written first and its commit is held** until the change of plate is seen waiting in the
database (`pg_stat_activity`), and then it is committed.

- Without the guard, the change has already read "no rental" when it waits, at its `UPDATE`; it then saves: 200. The rental
  was committed between its read and its save. This is the defect, in every run.
- With the guard, the change waits at the lock, before reading; it then reads the rental and is refused.

The other order (the change of plate has the lock, the rental waits) ends with both done, and that is valid: changing
the plate and then renting. The rental keeps no plate.

## Scenarios

| # | Given | When | Then | Criterion |
|---|---|---|---|---|
| S1 | A rental of the motorcycle written and not yet committed | Its plate is changed, waits, and the rental commits | 409 "Cannot update plate while motorcycle has active rentals"; the old plate is stored | (a); **red on `main`** |
| S2 | A request that creates a rental has read the motorcycle and has not saved | A change of plate arrives | It waits; the rental is created, the change is refused as in S1 | (a), both sides through the API |
| S3 | A change of plate has read the motorcycle and has not saved | A rental is asked | It waits; the plate is changed and the rental is created | (b) |
| S4 | A motorcycle | Its plate is changed, and then it is rented; a second change is asked; it is returned and the change is asked again | 200, 201, 409 with the sentence of S1, 200 | (b), (d), the sequential answers |
| S5 | A motorcycle and a driver, 30 times | The change of plate and the rental are sent together | The rental is always created; the change answers 200 or the refusal of S1; 200 only when it was saved before the rental | (c) |
| S6 | The same, 30 times | A change of plate, a rental and a delete are sent together | Every answer is one of the sequential ones and the rows agree with the answers | (c), with the delete |
| S7 | Another transaction keeps the row of the motorcycle and does not end | A change of plate, a delete and a rental are asked | Each gives up after the limit of the wait: 409 "The motorcycle was changed or deleted by another request. Read it again and repeat the operation"; nothing is stored | no request waits for ever, never a 500 |
| S8 | Another transaction keeps the new plate, or the driver, in an index | The change, or the rental, is saved | The same 409 | the wait can also be at the save |
| S9 | A delete written and not yet committed | A change of plate, another delete, a rental | They wait, and answer "Motorcycle not found", as in sequence | the second sees what the first did |
| S10 | A rental written and not yet committed | The motorcycle is deleted | 409 "Motorcycle cannot be deleted because it has rental records" | the delete: is there a gap? |
| S11 | The commit of a change of plate, or of a delete, is done and its answer is lost | The retry runs | The change: 200. The delete: 404, and the motorcycle is gone | the retry repeats the whole transaction |
| S12 | One connection in the pool | A rental is created with an `Idempotency-Key`, twice | 201 and the same answer | the key and the lock share the connection |

### What S5 and S6 can and cannot prove

"Both succeeded" is a valid result, so counting answers proves nothing about the rule. Each row keeps the time of its
save (`UpdatedAt` of the motorcycle, `CreatedAt` of the rental), taken by one clock in one process just before the row is
written, so S5 asks more: a change answered 200 was saved before the rental. That is a real check of the order, but
the interleaving is a matter of luck: a green run does not prove that the bad order was tried. S1, S2 and S3 prove the
rule; S5 and S6 prove that nothing answers 500, blocks for ever or leaves the rows in disagreement with the answers.

## Design

- One method of the repository of motorcycles, `WithLockedAsync(id, work)`, like `WithPendingAsync` of the outbox: begins a
  transaction, locks the row, reads it in a statement of its own, calls the work, commits. An exception rolls back. The lock
  cannot be taken outside a transaction, because nothing else exposes it.
- The lock and the read are two statements. In read committed each statement has its own snapshot: a read joined to the
  lock would show the rentals as they were before the wait.
- The mode is `FOR UPDATE`. `FOR NO KEY UPDATE` is the weakest mode that conflicts with itself, but it does not conflict
  with the `FOR KEY SHARE` that the foreign key takes when a rental is inserted; S1, where the rental does not take our
  lock, fails with it.
- `SET LOCAL lock_timeout`, three seconds, in the same trip to the database as the lock. The error `55P03` becomes the
  exception of a conflict, in the lock and in the save, so it is not tried again.
- The retry of the change of plate and of the delete repeats the whole transaction, because a transaction that failed
  cannot go on.
- The unique indexes, the version of the rental and their translation stay.

- **A consequence for PA-32** (open point of `docs/roadmap-andamento.md`, recorded there as "keep 409"): a change of plate or
  a delete that meets another delete now answers 404 "Motorcycle not found" (S9). The one that waited reads nothing, as
  a request that comes after the delete does, so 404 is the sequential answer; keeping 409 would need the service to
  remember that the motorcycle existed. The 409 of #181 is left for a wait over the limit.

## Test list, in order

Integration, against the real database, because the subject is the database.

1. S1 (red on the code of `main`), then the lock in the change of plate, with S3, S7 (change), S9 (change), S11 (change), S4.
2. S2 (red), then the lock in the creation of a rental, with S7 and S9 (rental), S12.
3. S10 first on the code of `main`, to know whether the delete has a gap; then the lock in the delete, with S7, S9, S11 (delete).
4. S8 (red), then the translation at the save.
5. S5 and S6, run several times in a row.
6. Deliberate breaks: the lock taken out of each operation, the weaker mode, lock and read in one statement.

Tests of #163 and #181 that play a whole request between the read and the save of an operation that now holds the lock are
rewritten with the same causes and the held transaction.
