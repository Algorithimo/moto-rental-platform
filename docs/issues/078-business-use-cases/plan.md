# Issue #78: plan

## Practice

Derived artifact with traceability, as named in the issue (second use). The use cases are derived from the business process model v1.0: its actors, processes and business rules. Use cases that only the goal has are derived from the six steps of the goal and from the issue that delivers them.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Every step of the goal has a use case | `node docs/issues/078-business-use-cases/check.mjs` | Steps 1 to 6 each with at least one |
| 2 | Every process has a use case; every use case traces to a process or says why it has none | Same script | P1 to P4 covered; the rest listed as "no as-is process yet" |
| 3 | Every rule cited exists in the process model, and every rule of the model is used | Same script | 22 defined, 22 used |
| 4 | The stated counts match the content | Same script | "stated" equals "found" |
| 5 | The check can fail | Change one stated count and run it | A problem is reported |
| 6 | No screen, endpoint or data format in a use case | Read | None |
