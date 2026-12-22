# Issue #79: plan

## Practice

Derived artifact with traceability, as named in the issue. The points are derived from the business use cases v1.0: the steps and exceptions of each use case are its transactions. The alternative, function point analysis, needs the data model and the screens, which the method only produces in Elaboration.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | The calculation can be redone from the tables of the page | `node docs/issues/079-use-case-points/check.mjs` recomputes weights, sums, factors and the result | "stated" equals "recomputed" |
| 2 | Steps and exceptions of each use case equal the ones of the business use cases | Same script | No difference |
| 3 | The hours of the backlog are the ones on GitHub | Sum of the size labels read with `gh` | Equal to the page |
| 4 | Every weight and factor has a reason | Read the tables | No empty reason |
| 5 | The page calls the result an estimate | Read | In the first paragraph |
| 6 | Identifiers and counts of all artifacts still check | `node docs/tools/check-artifacts.mjs` | 0 problems |
