# Issue #80: plan

## Practice

Derived artifact with traceability, as named in the issue. Functional requirements are derived from the business use cases, one or more per use case; non-functional ones from the constraints of the owner, the goal and the diagnosis; data requirements from the business rules. Each is then set against the backlog, issue by issue.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Every use case has a requirement and every functional requirement traces to a use case | `node docs/issues/080-requirements/check.mjs` | 15 of 15; none loose |
| 2 | Every business rule is cited | Same script | 22 of 22 |
| 3 | A requirement "Met" points to code; any other points to an issue | Same script | No exception |
| 4 | Every issue of the backlog traces to a requirement or is listed as not traced | Same script, with the issue list of the roadmap; the list compared with GitHub | Counts equal to the stated ones |
| 5 | Code references exist and say what the row says | Reference checker, output read | 0 broken, no mismatch |
| 6 | Identifiers, counts and traces of all artifacts | `node docs/tools/check-artifacts.mjs` | 0 problems |
| 7 | No volume, response time or number of users | Read | None |
