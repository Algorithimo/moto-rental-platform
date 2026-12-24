# Issue #160: result

## What was done

- The retry tries again only a failure that can pass. A classifier in the infrastructure (`TransientFailures`) knows the types of Npgsql and of RabbitMQ; a refusal of a business rule or of the domain is thrown at the first attempt. The wait between attempts is asked of the `TimeProvider`, so the unit tests do not wait.
- In `MotorcycleService`: the plate is checked once, outside the retried block; a retried save starts clean (`IUnitOfWork.DiscardChanges`); the event is built once, before the first attempt to publish; an invalid new plate is refused at once with the reason of the domain.
- RK-05 and RK-17 in `docs/risk-analysis.md` carry a dated note; ratings unchanged. The README says what is retried.
- The scenario of the characterization masks the generated name of the licence photo: since #158 that name is random, and two runs of the same code differed in it.

## Proof

| Criterion | Proof |
|---|---|
| A repeated plate is refused without waiting for a retry | `A_repeated_plate_is_refused_without_waiting_for_a_retry` (integration, real PostgreSQL, bound of 800 ms) and `A_repeated_plate_is_refused_after_one_check` (unit) |
| An invalid new plate is refused at once with the reason | `An_invalid_new_plate_is_refused_at_once_with_the_reason` (integration) and its unit test |
| A save that fails once for a passing reason stores one motorcycle | `A_save_that_fails_once_for_a_passing_reason_stores_one_motorcycle` (integration: an interceptor fails the first INSERT with a transient error) |
| All attempts to publish one event carry the same id | `A_publish_that_fails_once_for_a_passing_reason_is_tried_again_with_the_same_event` (unit) |
| Verified at the public URL | `evidence/07-public-url.txt`, after the deploy |

Red first: `evidence/01-red.txt`. Whole suite on the branch rebased on `main`, run by the orchestrator: 220 unit and 77 integration pass (`evidence/02-suite.txt`; baseline 196 and 74). A reviewing agent reverted four fixes, one at a time, and each made its tests fail (the refusal of a repeated plate took 2066 ms again). Characterization against `main`: identical (`evidence/06-characterization.txt`).

## Differences from the plan

- The practice was TDD with fault injection, chosen by the owner on 2026-12-24 in place of the BDD + TDD of the label: the cases are behaviour of infrastructure, not scenarios of the business.
- The coding agent was stopped before its last check; the evidence of the whole suite was written by the orchestrator at the integration.

## Open points for the owner

- **A commit that reaches the server while the client sees a timeout.** The new attempt builds another entity with the same plate; the unique index refuses it and the client is told "Plate already exists" although the motorcycle was stored. Behaviour that existed before; it belongs to #56 and #73.
- **The classifier is a little wide.** `OperationInterruptedException` also covers a channel closed for a lasting reason, and `IOException` covers a missing file. The effect is three attempts, about two seconds, before the same failure as today. Chosen: keep, because narrowing it needs the reply codes of the broker and #23 changes the transport.
- **A message changed in the change of a plate.** When two changes to the same plate race, the refusal of the unique index now answers "Plate already exists" in place of "An error occurred while updating the plate". It follows ADR 0006 and has no test of its own; #132 reviews every message.

## What was learned about the practice

Fault injection needs a seam that production already has: the interceptor of the database commands made the first INSERT fail without changing the code under test. The classifier is the part worth a table of cases; the rest follows from it.
