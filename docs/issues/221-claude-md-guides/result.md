# Result of #221: split CLAUDE.md into guides by area

## What was done

- `CLAUDE.md` went from 57 KB to 31 KB. The rows that serve one area are in `docs/guide/cloud.md`, `docs/guide/testing.md` and `docs/guide/pages.md`, moved whole.
- "Read before you start" says which guide a task opens. When to open a guide is written there only; the guide points back to it.
- "This file evolves" says where a new hurdle, pattern or command goes, and the checklist before merging points to it.
- The planner opens the guide of the task and says in its report which one it read. `docs/readme-claude-setup.md` describes the structure.

## Proof

| Criterion | Proof |
|---|---|
| Nothing lost, repeated or reworded | `evidence/01-move.txt`: 29 commands, 36 patterns and 47 hurdles before, the same after, 0 problems. `evidence/02-check-fails.txt`: the check fails for a row removed, repeated or reworded and for a broken link |
| At most 32 KB, links resolve | `evidence/01-move.txt` |
| Each guide named with its tasks | the table of "Read before you start", read against the rows of each guide by the reviewer |
| Setup page and planner agree; other checks pass | `evidence/03-checks.txt` |

## What changed from the plan

Three hurdles first put in the guide of the pages stayed in `CLAUDE.md`: the references by line that move with any change of source, the issue read by its title, and the roadmap updated when an issue closes. Every task meets them.

## What was learned about the practice

- "Which area is this row about" is the wrong question; "which task meets it" is the right one. The three hurdles above are about pages and are met by every task of code.
- The saving is in what is sent again at each step, and it was measured as small, about 4% of the cost of an issue. The guide of the tests is needed by most tasks of code, so a task of code reads about 43 KB and not 31.
- Not proved here: that an agent opens the guide without being told. The report of each agent now says which one it read; the next issues show it.
