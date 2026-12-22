# Issue #82: plan

## Practice

Derived artifact with traceability, as named in the issue. The plan is derived from the risk analysis: each high risk gets the tests that mitigate it, and the order of the tests follows the exposure. The kinds of test come from the test process of the method (a functional pyramid, four non-functional kinds, a quality gate that releases the milestone) fitted to what the backlog already plans.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Every high risk has a planned test, in the order of the register | `node docs/issues/082-test-plan/check.mjs` | 16 of 16, same order, same exposure |
| 2 | Every level of the pyramid names its issue | Same script | 4 of 4 |
| 3 | Every issue cited exists in the backlog | Same script | All |
| 4 | The quality gate is a check that can be run | Read section 7 | A command or a required check for each moment |
| 5 | Nothing presented as existing that does not exist | Read | The page says there is no test today |
| 6 | Artifacts still consistent | `node docs/tools/check-artifacts.mjs` | 0 problems |
