# Issue #82: result

## What was done

[docs/test-plan.md](../../test-plan.md), version 1.0: the functional pyramid with the issue that introduces each level, the kinds beside it, the four non-functional checks with what is and is not done, the planned tests for the 16 high risks, the order, data and environments, entry and exit criteria, the quality gate, defects, roles, reports and three findings.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every high risk has at least one planned case | `evidence/01-plan-check.txt`: 16 of 16 rows, same order and exposure as the register. One of them (RK-16, the size of the plan) is a review at the gate and not a test, and the page says so |
| Every level of the pyramid names its tool and the issue that introduces it | **Met in part**: each level names its issue; the tool is named only where the backlog already fixed it (containers for the database and the broker, a browser for end to end). The unit test library is chosen in #5, with the options shown to the owner |
| The quality gate is stated as a check that can be run | Section 7: a command before #9, the required checks from #9, the smoke test from #17 |
| Traceability with counts that match | `evidence/01-plan-check.txt`, `evidence/02-artifact-check.txt` |
| No invented number | The page states there is no test today and no response-time target |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` |

## What changed from the plan

Nothing in the checks. The page gained a "Findings" section, because writing the non-functional table showed three things the backlog does not have.

## For the owner at the LCO gate

1. No separate contract test of the API: keep until the screens exist, decide in #84.
2. No response-time target, so no performance test beyond a time limit on the smoke test.
3. End to end in one browser engine: decide in #88.

## Decisions taken under the standing instruction

- D17: the quality gate before the pipeline exists is the local test command with its output saved.
- D18: a failing test is never switched off to pass a gate.
- D19: the test library of each level is chosen in the first issue that needs it, not in this plan.

## What was learned

- Deriving the plan from the register made the order of the first tests follow from the risks and the dependencies: pricing and dates, then database and broker, then concurrency.
- It also exposed the two highest risks whose tests come late (authentication and file storage). The plan cannot fix that; it can only make it visible.
