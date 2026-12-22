# Issue #78: result

## What was done

[docs/business-use-cases.md](../../business-use-cases.md), version 1.0: 15 business use cases in 4 packages, each with actor, goal, main flow, exceptions, rules and how much of it the code does today; an overview; traceability to the steps of the goal and to the processes.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every step of the happy path has a use case | `evidence/01-check.txt`: per goal step 5, 2, 2, 2, 3, 1 |
| Every use case traces to a process and every process has a use case | Same file: P1 6, P2 2, P3 2, P4 2. **Met in part**: 3 use cases (UC-12, UC-13, UC-14) have no as-is process, because the code does not have them; they trace to a step of the goal |
| Traceability table with counts that match | Same file: stated equals found (15 use cases; 5 exist, 5 partial, 5 planned; 40 steps; 26 exceptions; 22 of 22 rules) |
| The check can fail | `evidence/02-check-fails-on-wrong-count.txt` |
| No invented number | The document has no measurement |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` |

## What changed from the plan

- The first version wrote exceptions as one sentence, and the check counted them by guessing at words. Exceptions became a list, so the count is structural.
- The check compared the order of cards with the order of the overview; UC-15 sits in package A and broke it. It now compares sets.
- The run that proves the check can fail showed that the pipe to `tail` hides the exit code; the proof is the reported problem, not the code.

## Decisions taken under the standing instruction

Listed in the document and in `docs/milestones.md` (D6 to D8): planned use cases are included and marked; storing a notification is a use case of the consumer; cancelling a rental is not a use case.

## What was learned about the practice

- The second use was faster because the previous artifact gave identifiers to point to. The check "every rule is used by some use case" is what caught nothing this time, and would catch a rule nobody implements.
- A criterion written before the artifact ("every use case traces to a process") did not fit a project where part of the product is only planned. It is reported as met in part, not bent to pass.
