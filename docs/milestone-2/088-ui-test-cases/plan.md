# Plan of #88: UI test cases

Approach: verification

The deliverable is a document derived from the approved prototype. No code of the product changes, so there are no scenarios and no unit tests (triage of the `bdd-tdd` skill).

## Practice

**Derived artifact with traceability**, as the issue names: every case comes from a state of [the prototype](../../prototype/README.md) and from the flow it shows, and a script compares the page with those sources.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Given/When/Then scenarios for each screen | The issues of the screens (#33 to #37, #70) write their own in their plans; here they would be written twice |
| Screenshot comparison as the expected result | Visual regression is out of #38, and the real screens will not be a copy of the prototype |
| One case for each walk of a use case | The criterion asks a case for each screen and state; the walks are compared with the steps instead |

## Verification list

| # | Check | Command | Expected |
|---|---|---|---|
| V1 | The page matches its sources: every state of the prototype has one case and no case points to a state that does not exist; flows, sentences, amounts, open points, walks, pointers to functional cases, issues, traceability and stated counts | `node docs/milestone-2/088-ui-test-cases/evidence/check-ui-cases.mjs` | 0 differences |
| V2 | The script refuses a broken page and names what was broken | `node docs/milestone-2/088-ui-test-cases/evidence/deliberate-breaks.mjs` | every break named, the untouched page with 0 |
| V3 | Identifiers and counts of the method | `node docs/tools/check-artifacts.mjs` | 0 problems |
| V4 | Form of this plan | `node docs/tools/check-plan.mjs docs/milestone-2/088-ui-test-cases/plan.md` | 0 problems |
| V5 | Roadmap with #88 closed | `node docs/tools/check-roadmap.mjs` | 0 problems |
| V6 | References of the pages | `node docs/issues/001-diagnosis/check-references.mjs` | 0 broken |
| V7 | The scripts of #86 and #87 still pass | their commands | 0 differences |
| V8 | No path of the machine in the evidence | `grep -rn "Users" docs/milestone-2/088-ui-test-cases/evidence` | only the script's own words, no path |

The fourth criterion, the approval of the owner, is met in part: it is asked with #84, #85 and #86 after this issue (PA-90).
