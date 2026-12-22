# Issue #80: result

## What was done

[docs/requirements-specification.md](../../requirements-specification.md), version 1.0: 34 functional requirements (11 met, 6 partial, 17 planned), 15 non-functional and 5 data requirements, each traced to a use case, a rule or a stated constraint, and to the place in the code or the issues that deliver it; the findings against the backlog; a traceability table.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every use case has a requirement; every requirement traces to a use case or a stated constraint | `evidence/01-coverage.txt`: 15 of 15 use cases; the script fails on a functional requirement with no use case. Non-functional ones have the column "Comes from" |
| Every open issue traces to a requirement or is listed as not traced with the reason | Same file: 60 of 76 traced; 16 listed (#1, #51, #76 to #89: about the project, not the product). `evidence/03-issues-on-github.txt`: the list used equals GitHub |
| Traceability table with counts that match | `evidence/01-coverage.txt` and `evidence/02-artifact-check.txt`: BR 22, UC 15, FR 34, NFR 15, DR 5, 0 problems |
| No invented number | The page says why it has no volume or response time |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` |

Code references: `evidence/04-references.txt`, 16 references, 0 broken, each read against its row.

## What changed from the plan

Nothing. The split of the backlog matched the requirements more closely than expected: no requirement was left without an issue.

## Findings for the owner (LCO gate)

1. Add the registration of the same plate at the same moment to the scope of #64 (FR-02).
2. The identifier of a motorcycle stays non-unique: no requirement (decision D12).
3. #5 fixes by test that plans of 30, 45 and 50 days have no early-return penalty.

## Decisions taken under the standing instruction

- D12: no requirement of uniqueness for the identifier of a motorcycle.
- D13: screens are functional requirements (FR-32, FR-33) and not one requirement per screen; the screens are detailed by the prototype (#87).
- D14: what the monitoring shows is a functional requirement of the operator (FR-34); instrumenting the code has no separate non-functional requirement.

## What was learned

- Tracing in both directions is where the value was: requirement to issue showed nothing missing, and issue to requirement separated the 16 issues that are about the project itself.
- The trace check of the artifact tool (every FR points to a UC or a BR) ran for the first time on real content, after the fix of #79.
