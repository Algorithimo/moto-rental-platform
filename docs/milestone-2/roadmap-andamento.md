# Progress: Milestone 2, full stack and differentiators

Mode: recommended &nbsp; Baseline: 598 unit and 540 integration tests &nbsp; Issues: [the list of the milestone](README.md)

The owner started the milestone on 2026-12-29, when he approved Milestone 1 ([milestones](../milestones.md)).

This page is where a session of Milestone 2 resumes from. The handover and the open points of Milestone 1 are in [its progress page](../milestone-1/roadmap-andamento.md) and are not copied here.

## Tasks

| Id | Issue | State | Tests | Open points |
|---|---|---|---|---|
| T58 | #282 put the threat model of the system in the repository | done | none (a document) | PA-84, PA-85 |

## Open points

### PA-84 - Nothing says that a new security risk is missing from the threat model
State: OPEN
Chosen: the [threat model](../threat-model.md) is read again at the moments its section 8 lists.
Other options: a rule in `docs/tools/check-artifacts.mjs`, with its tests.
Where: `docs/threat-model.md`, `docs/tools/check-artifacts.mjs`.
If changed: one rule and its tests.

### PA-85 - The roadmap checker reads the tasks of Milestone 1 only
State: OPEN
Chosen: left as it is; the list of issues and the saved status are still checked.
Other options: read the progress page of every milestone, with its tests.
Where: `docs/tools/check-roadmap.mjs`.
If changed: the path of the page and its tests.
