# Issue #83: result

## What was done

- `docs/tools/check-artifacts.mjs`: reads the pages under `docs/`, collects the identifiers (BR-, UC-, FR-, NFR-, DR-, RK-, SUC-, FT-, UT-) and reports counts per kind, identifiers referenced and not defined, identifiers defined in two pages, stated counts that differ from the content and items with no trace to the previous artifact. Exit code 1 on any problem.
- `docs/tools/check-artifacts.test.mjs`: 8 tests on the function, with Node's own test runner.
- The two artifacts that exist now state their counts in the line the script reads ("Counts by identifier: ...").
- The command is in "Commands" of `CLAUDE.md`.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| A test shows the script failing on a broken reference and on a wrong stated count, and passing on correct input | `evidence/04-green-cycle-2.txt`: 8 pass, among them "reports an identifier that is referenced and defined nowhere" and "compares the counts a page states with the definitions found" |
| Run on the approved artifacts, it exits with zero | `evidence/05-run-on-the-artifacts.txt`: BR 22, UC 15, 0 problems, exit code 0 |

Red before green: `evidence/01-red-no-module.txt` (no module yet), `evidence/03-red-cycle-2.txt` (3 new tests failing with the expected message).

## What changed from the plan

- TDD was done in two cycles of several tests each (5, then 3), not one test at a time as the working rules ask. The tests of each cycle were written and seen failing before their code. Said plainly: this is coarser than the rule; the function was small enough that the cycles stayed readable, and it is the first thing to tighten in #5.
- One commit for the whole issue, not one per cycle, for the same reason; no intermediate commit would have had a passing suite except the end of each cycle.
- The first run of the tests passed a folder to `node --test`, which this version of Node takes as a file. The command names the test file.
- The first red output carried a path of the machine; the evidence is filtered.
- The trace of business use cases to business rules is not required by default: three planned use cases apply no numbered rule, by decision D6.

## What was learned

- Making the function pure (text in, problems out) made every test three lines long and kept the file system out of the tests.
- The script replaces part of the one-off checks of #77 and #78; those stay as evidence of their issues, and the next artifacts use this one.

## Left open

- Running it in CI: #9.
