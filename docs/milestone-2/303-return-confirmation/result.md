# Result: who confirms a return (#303)

## What was done

The owner was asked, with the options and their costs, and on 2026-12-30 chose to keep the rule of today ([the question and the answer](evidence/01-owner-decision.md)). It is D245 of [milestones](../../milestones.md): the driver confirms their own return, one registered before its day charges the amount of the declared day, and D136 and what D47 kept stay. The limit is accepted, to look at again before real people use the platform. No issue was created and #37 gained no dependency.

- RK-32 and TM-14 say the limit is accepted, in its two forms: a later date, and the date of today with the motorcycle kept. No rating changes.
- The pages that said the question was open say the answer: the system use cases, the functional and the UI test cases and the collaborations. The prototype only lost its note of "not decided".
- FT-090 is now `automated`: it gained the return on 11 June registered the day before, and the tests already there prove each of its amounts (`ReturnDateFloorTests` and `RentalFlowTests` of the integration suite).

No request can show a change, because no code changed.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| The owner chose, with the options and their costs in front of him | Met | `evidence/01-owner-decision.md` |
| The decision is recorded with its reason and says what happens to D136 | Met | D245 |
| RK-32 says whether the limit is accepted or which issue treats it, and so does the threat model | Met | RK-32, TM-14; `evidence/02-checkers.txt` |
| If the rule changes, the new issue exists and #37 depends on it | Does not apply | The rule did not change |
| FT-090, the case the issue names | Met | [functional test cases](../../functional-test-cases.md) |

## What changed from the plan

Nothing. The integration suite was not run on this machine: its run is the one of the pipeline on the pull request.

## What was learned

The checkers of the functional test cases and of the collaborations read "decided in #n" as an open choice, also in a version note: a note about a closed issue says "answered by" or "as D245 says".
