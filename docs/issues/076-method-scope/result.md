# Issue #76: result

## What was done

- [docs/scope.md](../../scope.md): the 40 steps of the method in 26 rows, each with the complete form, the reduced form used here, the state on 2026-12-22 and the issue; the two deviations; the relation between GitHub milestones and phases; what is kept and what is given up.
- [docs/milestones.md](../../milestones.md): the three gates, all pending, the standing instruction and the list of decisions taken under it (D1 to D4).
- `CLAUDE.md`: the standing instruction of 2026-12-22 recorded in "Method"; the stop at each artifact removed; the first use of a practice no longer stops the loop.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every one of the 40 steps is covered by a row | `evidence/01-scope-check.txt`: 40 of 40, each once |
| Each row says what exists, with a link, or says it is missing | Same file: no empty state, 10 relative links resolve; `evidence/02-issues-cited.txt`: every issue cited exists |
| `docs/milestones.md` has the three gates and no decision invented | The three gates say "pending" |
| The owner approved the page | Accepted under the standing instruction; to be confirmed at the LCO gate |

No name or address of the reference software factory appears: `evidence/03-no-factory-name.txt` (no match).

## What changed from the plan

Nothing in the content. The "complete form" column describes each artifact in general terms and carries no figure from any project of the reference factory, because those are not ours to publish.

## What was learned about the practice (documentation by reader need)

- Naming the reader decided what to cut: someone arriving wants "what is the method, what did you skip, why". That put the two deviations before the table, not after it.
- A table of 40 steps invites a count typed by hand. The check script counts instead, which is the same idea #83 generalises.

## Left open

- The closing page of the memorial (step 39) has no issue; it is proposed at the IOC gate (decision D3).
