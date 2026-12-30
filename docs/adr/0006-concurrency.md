# 0006. Rules that must hold under concurrent requests are kept by the database

- Status: accepted
- Date: 2026-12-22
- Decided by: the repository owner (the options were shown with the defect reproduced; the recommended combination was chosen on 2026-12-22)
- Issue: #64

## Context and problem

Creating a rental read the driver and the motorcycle, checked in memory that neither had an active rental, and then saved. Returning a rental read it, checked that it was active, and saved. Nothing tied the check to the write. With 12 requests sent together against a real PostgreSQL, one motorcycle got 12 active rentals, one driver got 10 to 12, and one rental was returned 12 times with 12 different final amounts ([evidence](../issues/064-concurrency/evidence/01-defect-reproduced.txt)). A repeated company or licence number was stopped by its unique index, but most losers were told only that "an error occurred". How are these rules kept when requests arrive at the same moment, and what is the loser told?

## Decision drivers

- The rule must hold whatever code writes the row, today and later, and with more than one instance of the API (the published environment scales).
- The loser must get the same business refusal as when the requests come one after the other.
- The calculation of a return stays in the entity.
- Small cost in code and in the database.

## Options considered

1. A partial unique index on the active rentals (one per motorcycle, one per driver).
2. One atomic statement that checks and writes.
3. A row lock (`SELECT ... FOR UPDATE`) inside a transaction.
4. Optimistic concurrency: a version of the row, checked when saving.

## Decision

- **Creating a rental: option 1.** Two partial unique indexes on `Rentals`, by motorcycle and by driver, where the status is active.
- **Returning a rental: option 4.** The rental has a version (the `xmin` system column of PostgreSQL, so no new column); a save fails when the row changed after it was read.
- **Registrations (plate, company number, licence number):** the unique indexes already existed; only the answer changes.
- **One place translates.** `UnitOfWork.CommitAsync` turns a unique violation into a business refusal chosen by the name of the index, with the message the sequential check already gives ("Motorcycle is not available", "Driver already has an active rental", "Plate already exists", "CNPJ already exists", "CNH already exists"), and a version conflict into a conflict that the return answers as "Rental is not active". The issue suggested "already registered" for the registrations; the existing messages were kept so that one cause has one message.

### Consequences

- Good: with 12 requests together, exactly one rental per motorcycle and per driver, exactly one return, one registration; every loser gets its business message. Kept by `ConcurrencyTests` in the integration suite, which was red before the change.
- Good: the answers of the API to requests in turn did not change (characterization identical; the schema gained the two indexes).
- Bad: the refusal now has two sources, the check in the service and the index, and their messages are written in two places (`RentalService` and `UniqueViolations`). A test compares them only through the concurrency scenarios.
- Bad: the loser spends a write that the database refuses, instead of being stopped before.
- Bad: the version works because PostgreSQL has `xmin`; another database would need a column.
- What it costs: no money. Three migrations (two indexes; the version adds nothing to the schema).

### Note of 2026-12-30 (#24)

The driver has a version too, the same `xmin`. A photo that is saved removes the ones before it, so two photos of one driver saved together would let one remove the photo that the driver has. One is stored and the other is refused with the sentence that exists, "The driver was changed or deleted by another request. Read it again and repeat the operation". A return, or a rental, of that driver at the same moment does not meet it, because neither writes the row of the driver.

## Pros and cons of the options

### 1. Partial unique index

- Good: the data itself refuses a second active rental; no code path can bypass it; holds with any number of instances.
- Bad: the refusal arrives as an exception at commit and must be translated.

### 2. Atomic statement

- Good for an update: "set completed where still active" changes zero rows for the loser.
- Bad for an insert: in PostgreSQL two statements running together do not see each other's uncommitted row, so both insert. Not enough alone for the creation.
- Bad: the statement leaves the entity, so the calculation of the return would be written twice or moved.

### 3. Row lock

- Good: the loser waits and then meets the existing check, with its existing message; no translation.
- Bad: a transaction and SQL written by hand in the service, a fixed order of locks to avoid deadlock, and a waiting request holds a connection.
- Bad: protects only the code that remembers to take the lock.

### 4. Optimistic concurrency

- Good for the return: the row being changed is the one protected, and the entity keeps the rule.
- Bad for the creation: every rental would have to write to the driver and the motorcycle rows only to change their version.

## Sources

- The behaviour of each mechanism chosen was observed, not read: the tests of `ConcurrencyTests` against PostgreSQL 16 in a container, red before and green after ([cycles](../issues/064-concurrency/evidence/02-red-to-green-cycles.txt)).
- That an insert guarded only by "not exists" lets two concurrent inserts through was not run here; it follows from the default isolation level of PostgreSQL (read committed) and is the reason option 2 was not tried alone.
