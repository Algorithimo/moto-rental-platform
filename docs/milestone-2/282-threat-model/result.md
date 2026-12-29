# Result of #282: the threat model of the system in the repository

State: the page and its records are committed on the branch, with the corrections of the second reading. Not pushed.

## Done

- [docs/threat-model.md](../../threat-model.md), from the draft of the security agent, brought to `main` at f01b212: 56 threats (23 treated, 2 accepted, 31 open), 18 questions for the sign-in, and the drawing.
- Four new issues: #302, #303 and #305 (Milestone 2) and #304 (Milestone 1). Their numbers are in RK-21, RK-32, RK-11, RK-29, RK-33 and RK-12.
- D173 to D175, PA-84, PA-85, the progress page of Milestone 2, the row in "Read before you start" of `CLAUDE.md`, and the roadmap pages. RK-51 was not used.

## What changed from the plan

- `main` was merged at f01b212: the deploy and the Azure sign-in check are started by hand only. Section 1 of the page says the environment is turned off until the migration, as the workflows say, and the actors and the legend of the drawing follow.
- The plan expected `main` to name Keycloak and to leave the published provider as waiting for a decision. No page of `main` and no issue says it yet. The page names Keycloak from the plan, and the draft's "#26 records it" became "its decision record is the work of #26".

- The second reading found TM-33, TM-35 and TM-37 marked accepted with no acceptance of the owner for what they say: they are open, with #305. It also found the sentence of TB-9 wider than the code (now the method and the path of a request) and sources that did not prove TM-11, TM-24 or missed a record for the replaced photo.
- The owner confirmed on 2026-12-29 that the local sign-in uses Keycloak and that the provider of the cloud waits for the migration.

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
| V11 | passed before the first push: no open item teaches how to do it; the cells changed since are to be read again | [11](evidence/11-open-items.txt) |
| V12 | in part: the column of the second agent is filled, the changed rows are to be read again, the column of the reviewer is empty | [12](evidence/12-statements.md) |
| V13 | in part: the history up to cdd301e was read and nothing sensitive was found; the corrections are to be read | |
| V14 | pending: after the pull request | |
| V15 | pending: what was told to the owner is recorded by who told him | |
| V16 | pending: the pipeline. No code changed | |

## Pending

- The approval of Milestone 1, the confirmation of its list of decisions and the start of Milestone 2 wait for the owner. None of the lines marked [conditional] in the plan was changed, and the progress page of Milestone 2 says nothing about the start.
- No request to the public URL can show a document.
