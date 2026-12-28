# Result of #221: split CLAUDE.md into guides by area

## What was done

- `CLAUDE.md` went from 57 KB to 32 KB. The rows that serve one area are in `docs/guide/cloud.md`, `docs/guide/testing.md` and `docs/guide/pages.md`, moved whole.
- "Read before you start" says which guide a task opens. When to open a guide is written there only; the guide points back to it.
- "This file evolves" says where a new hurdle, pattern or command goes, and the checklist before merging points to it.
- The planner opens the guide of the task and says in its report which one it read. `docs/readme-claude-setup.md` describes the structure.

## Proof

| Criterion | Proof |
|---|---|
| Nothing lost, repeated or reworded | `evidence/01-move.txt`: 29 commands, 36 patterns and 47 hurdles before, the same after, 0 problems. `evidence/02-check-fails.txt`: the check fails for a row removed, repeated or reworded and for a broken link |
| At most 32 KB, links resolve | `evidence/01-move.txt` |
| Each guide named with its tasks | `evidence/04-review.md`: the first review refused the table, and what was changed |
| Setup page and planner agree; other checks pass | `evidence/03-checks.txt` |

## What changed from the plan

The review read each row of the guides and asked which common task meets it. Rejected once: a change of the pipeline, the close of a milestone, a change of a checker and a new package had no guide named, and two hurdles of any task (an exit code hidden by a pipe, files left broken by a shutdown) had left `CLAUDE.md`. The table was completed, and those two rows and the one about a value that starts with a slash went back.

## What was learned about the practice

- "Which area is this row about" is the wrong question; "which task meets it" is the right one. A hurdle found in the pipeline, the exit code hidden by a pipe, is met by whoever runs a test.
- The guide of the tests is needed by most tasks of code, so a task of code reads about 43 KB and not 32.
- Not proved here: that an agent opens the guide without being told. The report of the planner now says which one it read; the next issues show it.
