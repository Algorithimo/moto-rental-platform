# Issue #188: result

## What was done

- The change of plate, the delete of a motorcycle and the creation of a rental read the motorcycle with a lock of its row (`SELECT ... FOR UPDATE`) inside one transaction that covers the read, the check and the save: `IMotorcycleRepository.WithLockedAsync`. The check of BR-05 then runs on what the other request committed and answers the sequential refusal by itself.
- A wait for a lock ends after 3 seconds (`SET LOCAL lock_timeout`) and answers 409, "changed or deleted by another request. Read it again and repeat the operation"; before, a held row ended in 500 after retries of 30 seconds.
- The defect is there since the first commit of the code (db8dadf, `evidence/01-origin.txt`); #64 did not list this rule. In `main` the change of plate waited at its `UPDATE` for the rental being inserted and then saved with the check it had made before.
- The decision is ADR 0011 (ADR 0006 is not edited after its acceptance).

## Answers that changed

| Case | Before | Now |
|---|---|---|
| A change of plate saved while a rental of the motorcycle is being stored | 200, the new plate stored | 409, "Cannot update plate while motorcycle has active rentals", the old plate stays |
| A change of plate or a delete that meets another delete | 409, "changed or deleted by another request" | 404, as in sequence |
| A delete whose answer of the commit is lost, repeated | 409 | 404 (the motorcycle is gone) |
| The row of the motorcycle held by another transaction for more than 3 seconds | 500 after long retries | 409 after 3 seconds |

Nothing changes for requests in sequence (characterization identical).

## Proof

| Criterion | Proof |
|---|---|
| A rental created between the read and the save of a change of plate: refused as in sequence, old plate stored | `PlateChangeRaceTests.A_plate_changed_while_a_rental_is_being_stored_is_refused_as_in_sequence_and_the_old_plate_stays` and `A_change_of_plate_that_arrives_after_a_rental_read_the_motorcycle_waits_and_is_refused`; red on the code of `main` in `evidence/02-red.txt`, reproduced by the reviewer |
| A change of plate before the rental succeeds, and the rental too | `A_rental_asked_while_the_plate_is_being_changed_waits_and_both_are_done` |
| Fired together: sequential answers, no 500, nothing left waiting | `ConcurrencyTests` (30 rounds with plate and rental, 30 with the delete too), the tests of the timeout; five runs in a row by the coder, five by the reviewer, 30 of 30 each |
| No concurrent rental: as before | `In_sequence_the_plate_changes_before_and_after_a_rental_and_not_during_it`; characterization |
| Verified at the public URL (the sequential case) | `evidence/07-public-url.txt`, after the deploy |

What the test of requests fired together cannot prove: the order of each round is chance, and the rental keeps no plate, so "both succeeded" is a valid order. The forced cases are what holds the rule.

Whole suite, run by the orchestrator after the rebase: 412 unit and 298 integration pass (baseline 412 and 285). With `FOR NO KEY UPDATE` in place of `FOR UPDATE`, put by the orchestrator, the test of the defect failed. Characterization identical to `main`. No migration.

## Review

Approved at the first reading. The reviewer restored the service of `main` and saw the defect, tried each interleaving by hand in `psql`, and read each changed test: no scenario was dropped (four tests were renamed, with their new answers).

## Differences from the plan

- Tests of #163, #181 and #73 that injected a whole request between the read and the save were rewritten with a transaction held until the other request is seen waiting in the database: under the lock they would wait for themselves.
- Two log lines of the delete were removed (one of them would state success before the commit).

## Risk register

RK-31 is new, "not foreseen": a rule that spans two tables under concurrent requests. RK-06 is two rentals and RK-07 two returns; no row described it.

## Cost, measured locally (not the measurement of NFR-16)

The creation of a rental goes from 3 to 7 round trips to the database (two of them savepoints that nothing uses); median 4.8 ms to about 7 ms, 95th percentile about 7 ms to 8.6 ms (`evidence/06-response-time-local.md`). It is the endpoint that already misses the target at the public URL (#138).

## Found by the work and left for #192

Coder and reviewer showed, by removing it and by the lock conflicts of PostgreSQL, that BR-05 holds without the lock in the creation of a rental: the insert of the rental takes a key-share lock on the motorcycle through the foreign key, which conflicts with the `FOR UPDATE` of the other two operations. The lock was kept as decided. The options (remove it there and keep only the limit of the wait; keep it and turn off the automatic savepoints, 5 round trips; keep as it is) are decided with a measurement in #192 (open point PA-42).

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-32 (404 in place of 409, changed by this issue: to confirm), PA-42 (the lock in the creation of a rental), PA-43 (the sentence of the timeout, the stored answer of an idempotency key, many waits on one motorcycle).
