# Result of #282: the threat model of the system in the repository

State: the page and its records are written, with the corrections of the second reading. What only the pull request can show is in the pull request of this issue.

## Done

- [docs/threat-model.md](../../threat-model.md), from the draft of the security agent, brought to `main` at f01b212: 56 threats (23 treated, 4 accepted, 29 open), 18 questions for the sign-in, and the drawing.
- Four new issues: #302, #303 and #305 (Milestone 2) and #304 (Milestone 1). Their numbers are in RK-21, RK-32, RK-11, RK-29, RK-33 and RK-12.
- D173 to D177, PA-84, PA-85, the progress page of Milestone 2, the row in "Read before you start" of `CLAUDE.md`, and the roadmap pages. RK-51 was not used.

## What changed from the plan

- `main` was merged at f01b212: the deploy and the Azure sign-in check are started by hand only. Section 1 of the page says the environment is turned off until the migration, as the workflows say, and the actors and the legend of the drawing follow.
- The plan expected `main` to name Keycloak and to leave the published provider as waiting for a decision. When the page was written no page of `main` and no issue said it; since #307 the study guide (`docs/Estudos/guia-de-estudo.md`) does. The page names Keycloak from the plan, and the draft's "#26 records it" became "its decision record is the work of #26".

- The second reading found TM-33, TM-35 and TM-37 marked accepted with no acceptance of the owner for what they say: they were opened, with #305. The owner answered on 2026-12-29: TM-35 and TM-37 are accepted (D176, D177), and TM-33 stays open until the return to the cloud (a comment on #305). It also found the sentence of TB-9 wider than the code (now the method and the path of a request) and sources that did not prove TM-11, TM-24 or missed a record for the replaced photo.
- The owner confirmed on 2026-12-29 that the local sign-in uses Keycloak and that the provider of the cloud waits for the migration.

- The plan asked for a column of the reviewer in the table of V12. It is not there: a commit after the review would ask for a new review. His answer, line by line, is a comment on the pull request.

## Verification

| # | State | Evidence |
|---|---|---|
| V1 | passed | [01](evidence/01-sections.txt) |
| V2, V3, V4, V8 | passed; each seen failing once on a copy outside the repository (V4 and V8 fail by what they print, with exit code 0) | [02](evidence/02-states-risks-files.txt), [03](evidence/03-open-and-accepted.txt), [04](evidence/04-seen-failing.txt) |
| V5 | passed: no name missing, no resource, service or issue without an answer | [05](evidence/05-drawing.txt) |
| V6 | passed: GitHub renders the drawing on the branch, in the light theme, with no label cut and the boundaries told apart; it was not split | [06](evidence/06-drawing.png) |
| V7 | passed | [07](evidence/07-checkers.txt) |
| V9 | passed | [09](evidence/09-working-rules.txt) |
| V10 | passed: each line left has its reason | [10](evidence/10-pending-lines.txt) |
| V11 | passed before the first push: no open item teaches how to do it | [11](evidence/11-open-items.txt) |
| V12 | each statement checked by the second agent; the answer of the reviewer, line by line, is a comment on the pull request | [12](evidence/12-statements.md) |
| V13 | passed: the history up to 72f99a8 was read before the first push and nothing sensitive was found | |
| V14 | the bodies of #26 to #30 and the pull request of this issue are the proof | |
| V15 | passed: the owner was told in a private conversation on 2026-12-29 | |
| V16 | the six required checks of the pull request of this issue are the proof; no code changed | |

## Approval of Milestone 1

The owner approved Milestone 1, confirmed the decisions of its list and ordered Milestone 2 to start on 2026-12-29. The records are in `docs/milestones.md`, the progress pages, the roadmap and the pages that said a decision waited. The open points were not confirmed.

## Left out

- No request to the public URL can show a document.
