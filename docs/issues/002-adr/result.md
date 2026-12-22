# Issue #2: result

## What was done

- `docs/adr/`: the template in MADR format, ADR-0001 (the scope of the plan: evolve the challenge API along one happy path until it runs through a public link; what is fiction and what is real; cost as a requirement) and an index.
- `.github/ISSUE_TEMPLATE/issue.md`: the format of this backlog, with the approach first and the sections "Behaviour (BDD)" and "Test plan (TDD)" to delete when there is no business scenario. Blank issues are disabled.
- The README links the roadmap, the scope of the method and the index of decisions.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The template and ADR-0001 exist | `evidence/01-files-and-headings.txt`; every heading of ADR-0001 is a heading of the template |
| New issues opened in the GitHub UI start from the template | Can only be observed after the merge, because GitHub reads templates from the default branch. Checked after the merge: GitHub lists the template (`evidence/03-issue-template-on-github.txt`, added in the pull request of #3). The page itself was not opened in a browser |
| The template has the BDD and TDD sections first, with the option for no business scenario | `evidence/01-files-and-headings.txt`: Approach, Behaviour (BDD), Test plan (TDD), then the rest. "Approach" comes before them because the working rules classify the issue first; the "no business scenario" option is the Verification line and the instruction to delete the two sections |

Links: `evidence/02-links.txt`, 16 relative links, 1 broken. The broken one is in the README and was there before this issue (a link to a diagram with the wrong path); the README is rewritten by #3, where it is fixed.

## What changed from the plan

- The issue asked for a short template with context, decision and consequences. The owner chose MADR on 2026-12-21, which adds the options considered; the template follows that choice.
- ADR-0001 records two things decided after the issue was written: the method adopted on 2026-12-22 and the acceptance, at the LCO gate, of the open interval of the published API.

## What was learned about the practice (architecture decision record)

- Writing the discarded options made the reason of the chosen one concrete: "leave it as delivered" and "start again" each fail a driver that could be named.
- "Bad" consequences are the part that is easy to leave out. The template says so, and ADR-0001 has two.
- A record of scope is an unusual first ADR; it earns its place because every later decision cites its drivers (cost, nothing invented, one happy path).
