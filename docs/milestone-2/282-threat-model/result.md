# Result of #282: the threat model of the system in the repository

State: the page and its records are committed on the branch. Not pushed: the second reading comes first.

## Done

- [docs/threat-model.md](../../threat-model.md), from the draft of the security agent, brought to `main` at f01b212: 56 threats (23 treated, 5 accepted, 28 open), 18 questions for the sign-in, and the drawing.
- Three issues for open weaknesses of the register that had none: #302 and #303 (Milestone 2) and #304 (Milestone 1). Their numbers are in RK-21, RK-32 and RK-12.
- D173 to D175, PA-84, PA-85, the progress page of Milestone 2, the row in "Read before you start" of `CLAUDE.md`, and the roadmap pages. RK-51 was not used.

## What changed from the plan

- `main` was merged at f01b212: the deploy and the Azure sign-in check are started by hand only. Section 1 of the page says the environment is turned off until the migration, as the workflows say, and the actors and the legend of the drawing follow.
- The plan expected `main` to name Keycloak and to leave the published provider as waiting for a decision. No page of `main` and no issue says it yet. The page names Keycloak from the plan, and the draft's "#26 records it" became "its decision record is the work of #26".

## Verification

| # | State | Evidence |
|---|---|---|
| V1 | passed | [01](evidence/01-sections.txt) |
| V2, V3, V4, V8 | passed; each seen failing once on a copy outside the repository (V4 and V8 fail by what they print, with exit code 0) | [02](evidence/02-states-risks-files.txt), [03](evidence/03-open-and-accepted.txt), [04](evidence/04-seen-failing.txt) |
| V5 | passed: no name missing, no resource, service or issue without an answer | [05](evidence/05-drawing.txt) |
| V6 | pending: after the first push | |
| V7 | passed | [07](evidence/07-checkers.txt) |
| V9 | passed | [09](evidence/09-working-rules.txt) |
| V10 | passed: each line left has its reason | [10](evidence/10-pending-lines.txt) |
| V11 | pending: the second security agent | |
| V12 | pending: both columns are empty | [12](evidence/12-statements.md) |
| V13 | pending: the history is saved outside the repository and is read before the first push | |
| V14 | pending: after the pull request | |
| V15 | pending: what was told to the owner is recorded by who told him | |
| V16 | pending: the pipeline. No code changed | |

## Pending

- The approval of Milestone 1, the confirmation of its list of decisions and the start of Milestone 2 wait for the owner. None of the lines marked [conditional] in the plan was changed, and the progress page of Milestone 2 says nothing about the start.
- No request to the public URL can show a document.
