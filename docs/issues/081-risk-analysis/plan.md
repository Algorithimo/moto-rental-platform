# Issue #81: plan

## Practice

Derived artifact with traceability, as named in the issue, with risk-based testing as the reason the artifact exists: the register decides the order and depth of the tests in the test plan. Each risk is derived from a requirement that is not met or only partly met, from a divergence of the process model, or from a constraint (cost, secrets, public text).

A failure mode and effects analysis was the alternative considered: it adds a third factor (how hard the failure is to detect). With one person and no production use there is no data to rate detection, so the two-factor form is used.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Exposure is probability times impact, the level follows the scale, the register is ordered | `node docs/issues/081-risk-analysis/check.mjs` | No problem |
| 2 | Every risk points to a requirement and has a mitigation | Same script; trace check of `docs/tools/check-artifacts.mjs` | 26 of 26 |
| 3 | Every divergence of the process model is a risk or is explained | Same script | 9 risks, 1 explained |
| 4 | Stated counts (levels, categories) match | Same script | Equal |
| 5 | No probability presented as measured | Read | The method section says they are judgements |
