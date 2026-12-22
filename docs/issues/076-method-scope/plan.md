# Issue #76: plan

## Practice

Documentation by reader need, the practice named in the issue. The reader is someone who opens the repository and wants to know which method is followed, what was cut and why. No alternative was weighed at length: the deliverable is two pages, and the only other candidate, an architecture decision record, fits a single decision and not a table of forty steps. The decisions inside the page are listed in `docs/milestones.md`.

## Sources

- The roadmap of the method, read on 2026-12-22 (40 steps, two processes, three gates, the role that creates and the one that approves each artifact).
- `docs/diagnosis.md`, `docs/process.md`, `docs/roadmap.md` and the issue list, for the state of each artifact here.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Every one of the 40 steps is covered by a row | Script over the "Steps" column of `docs/scope.md` | Steps 1 to 40, each exactly once |
| 2 | Each row says what exists, with a link, or "Missing", "Partial", "Planned", "Pending" or "Not applicable" | Script over the "State" column | No empty state |
| 3 | Links of the two pages resolve | Script: every relative link points to an existing file | 0 broken |
| 4 | Every issue number cited exists and is open | `gh issue list` against the numbers in the page | All found |
| 5 | `docs/milestones.md` has the three gates and no decision invented | Read | Three gates, all pending |
| 6 | No name or address of the reference software factory | Search | No match |
