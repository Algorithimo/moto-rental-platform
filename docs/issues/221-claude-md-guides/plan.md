# Plan of #221: split CLAUDE.md into guides by area

Approach: verification

Written by the orchestrator, without the planner: the issue is small and has no code with logic.

## Practice

Documentation by reader need. The reader is a session or an agent that starts one task. What it needs whatever the task stays in the page it is given; what it needs for one kind of task is one step away, and the page says which task takes that step.

## Alternatives considered

- **Leave the page as it is.** No risk of a missed hurdle, and 57 KB sent again at each step of each agent.
- **Cut only the hurdles.** Less text moves, but the commands and patterns of the cloud stay for a task that changes a validator.
- **A `CLAUDE.md` in each folder.** The tool loads it when a file of that folder is read, so nobody has to remember. The areas are not folders here: the hurdles of the tests are met in `docs/`, `perf/` and `MotorcycleRental/`, and a rule would be repeated in several of them.
- **Summarise the rows.** A shorter page, and the detail that solves the hurdle is what goes first.

Chosen by the owner on 2026-12-27, with the text shown side by side: move the rows whole, to three guides.

## Verification list

| # | Criterion | Command | Expected |
|---|---|---|---|
| V1 | Every row and item is in exactly one page, with the same words | `node docs/issues/221-claude-md-guides/check-move.mjs` | the counts of before equal the sum of the four pages; 0 problems |
| V2 | The check can fail | the same, with a row removed, a row repeated, a word changed and a link broken, one at a time | exit 1 each time, naming the row or the link |
| V3 | `CLAUDE.md` has at most 32 KB, and its links and the ones of the guides resolve | the same | size printed, 0 problems |
| V4 | Each guide is named with the tasks that need it | read "Read before you start" against the rows of each guide | no row that a task meets without its guide being named |
| V5 | The setup page and the planner agree with the structure, and nothing else points at a section that moved | search for `Known hurdles`, `"Patterns"` and `"Commands"` outside `docs/issues/` | each place read |
| V6 | The other checks pass as before | `check-artifacts.mjs`, `check-plan.mjs` on this plan, the Node tests of the checkers and of the guard | 0 problems, 0 failures |
| V7 | An agent opens the guide of its task with nothing in its prompt about it | the reviewer of this issue, and the next issues | the report says which guide was read |
