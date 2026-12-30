# Result of #88: UI test cases

2026-12-29. Practice: derived artifact with traceability, by the [plan](plan.md).

## What was done

[`docs/ui-test-cases.md`](../../ui-test-cases.md): 106 cases, one for each of the 104 states of the prototype and one for the menu of each role, with what the person does and sees and the issue that writes the test. A [script](evidence/check-ui-cases.mjs) compares the page with the states and walks of the prototype, the functional test cases and the roadmap. No code of the product changed, so no request can show anything and nothing was checked on the Compose stack. The .NET suite was not run here: the pipeline runs it on the pull request.

The review refused the first version; what it found is in "Causes of refusal" of the [progress page](../roadmap-andamento.md), and each row was then read against its functional case. 99 cases are component tests, 21 are on the end-to-end path (some are both) and 6 are not automated: the refusal of the identity provider on its own page (`signin-refused`), two states of option A of PA-92 and three of option B of PA-93.

## Acceptance criteria

| # | Criterion | State | Proof |
|---|---|---|---|
| 1 | Every screen and every state of the prototype README has a case | Met | 104 states in the README and in the prototype, each with one case ([01](evidence/01-check.txt)) |
| 2 | The document ends with a traceability table, and the counts match the content | Met | Section 7; `check-artifacts.mjs` reads the count of `UT` and the script the others ([01](evidence/01-check.txt), [03](evidence/03-checkers.txt)) |
| 3 | No invented usage number | Met | The page states counts of cases and the data of the prototype, and no usage |
| 4 | The owner approved the document, recorded in `docs/milestones.md` | Met in part | Registered as pending under LCA; the owner looks at #84, #85, #86 and #88 together (PA-90) |

## What the script proves, and what it does not

It proves that each state has one case, and that each sentence between quotes and each amount of a case is drawn in its state; that a functional case given as the answer agrees with at least one amount of the row; that each step of a walk is in the steps of the next case; and that the pointers, the issues and the tables agree. It does not prove that the steps are the right ones, or that a `FT` pointer is the right case: that is read by a person. 19 deliberate breaks are refused and named ([02](evidence/02-deliberate-breaks.txt)).

## What was found in other artifacts

Nothing was corrected.

- The prototype draws no unexpected error (500) on the screens that write (PA-102).
- The order of the roadmap puts #70, which extends the end-to-end test, before #38, which creates it (PA-101).
- The text of the screen issues asks for less than the cases: #32, #34, and the list of rentals, which no issue names (PA-101).
- The prototype still draws the identifier in the states of the sign-up and of the registration other than `signup-form-b`, as its README says.

## What was learned about the practice

- A state with a name and an address made the derivation checkable: the script reads the drawing itself and not only the list of states.
- Comparing each walk with the steps of the cases made "each navigation" something to verify, with no case for each button.

## What changed because of #28

#28 was merged into `main` before this pull request, and `main` was merged into the branch.

- UT-005 says the status that was open: 500 when the API cannot read the keys of the provider (D202).
- UT-007 says the tolerance of 30 seconds after the end of a token.
- The section of `available` says that the plans are public and the motorcycles ask for a sign-in (D198).
- The prototype: only its notes and its README, in eight states, mark as decided what #28 decided, and two choices it closed left the list of the open ones. No screen that is drawn changed, and the script of #87 did not change.

## Open

PA-90 (approval), PA-101 and PA-102, in the [progress page](../roadmap-andamento.md).
