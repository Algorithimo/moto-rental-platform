# Issue #79: result

## What was done

- [docs/use-case-points.md](../../use-case-points.md), version 1.0: 5 actors (UAW 11), 15 use cases (UUCW 130), 13 technical and 8 environment factors each with its reason, the calculation (128.6 points), the comparison with the hours of the backlog and the limits of the estimate.
- The technical and commercial proposal is recorded as not applicable (in the page, in `docs/scope.md` and as decision D2).
- A defect of the artifact checker of #83 was found and fixed here (below).

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every weight and factor has a stated reason | The tables of sections 2, 4 and 5 |
| The calculation can be redone from the tables and gives the same number | `evidence/01-recompute.txt`: recomputed TCF 0.96, ECF 0.95, UCP 128.6, equal to the stated ones |
| The page calls the result an estimate | Section "Result" |
| Traceability with counts that match | `evidence/01-recompute.txt` (steps and exceptions equal the business use cases); `evidence/02-backlog-hours-from-github.txt` (189h); `evidence/03-artifact-check.txt` (0 problems) |
| No invented number | The only hours are upper bounds of the backlog and Karner's published 20 hours per point, named as such; no productivity is claimed |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` |

## Defect found: the artifact checker counted a reference as a definition

- **Symptom:** run with this page, the checker of #83 reported the 15 use cases as "defined in two pages". The table of weights opens each row with the identifier of a use case, which is how a reference table is naturally written.
- **Cause:** the rule "an identifier is defined where it opens a table row" did not say in which page. Traceability tables of every later artifact would have hit it.
- **Reproduced first:** `evidence/04-defect-of-the-checker-reproduced.txt`, the test "a row that opens with an identifier of a kind the page does not own is a reference" failing.
- **Fix:** a page owns a kind of identifier when it states its count ("Counts by identifier: UC 15"); only there a row or heading defines. Two pages owning one kind is reported. `evidence/05-checker-fixed.txt`: 9 pass.
- **About one test:** "reports a kind owned by two pages" first expected one message; the fix also reports the identifier left undefined in the second page, which is correct, and the expectation was widened to both messages.
- No risk register exists yet (#81); this defect is carried there as an example of "a check that passes on the first two inputs and fails on the third".

## Decisions taken under the standing instruction

- D9: the notification consumer is not counted as an actor of the points, because it is part of the system being sized.
- D10: a transaction is a step of the main flow or an exception of the business use case; the count is redone if the system use cases change a weight.
- D11: no productivity figure (hours per point) is claimed until an issue of code has a real time to compare.

## What was learned

- The estimate is far from the backlog (about 1.5 hours per point against the 20 of the method), and the honest answer is to say why they are not comparable, not to adjust ratings until they meet.
- The checker written one issue ago failed on its third input. Its tests had only pages shaped like the first two artifacts.
