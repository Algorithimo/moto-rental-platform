# Issue #83: plan

## Practice

TDD, the approach of the issue: code with logic and no business scenario. There is no perceived behaviour with several business cases, so no BDD scenarios.

## Design in one paragraph

One pure function, `checkArtifacts(pages, options)`, receives the text of the pages and returns counts per kind of identifier and a list of problems. The command-line part only reads files and prints. Tests call the function with small pages written in the test; no file is read in a test. Node's own test runner is used, so the script and its tests have no dependency.

## Test plan

Level: unit, on the public function. Order:

| # | Test | Cycle |
|---|---|---|
| 1 | Counts the identifiers defined in table rows and headings, per kind | 1 |
| 2 | A heading and an overview row of the same page are one definition | 1 |
| 3 | Reports an identifier referenced and defined nowhere | 1 |
| 4 | Reports an identifier defined in two pages | 1 |
| 5 | Does not confuse SUC- with UC-, nor NFR- with FR- | 1 |
| 6 | Compares the counts a page states with the definitions found | 2 |
| 7 | Reports an item with no trace to the previous artifact, when its kind requires one | 2 |
| 8 | The trace of an item defined by a heading is looked for in its section | 2 |

Then: run on the real artifacts (expected: exit code 0).

## Verification list

| Check | Expected |
|---|---|
| `node --test docs/tools/check-artifacts.test.mjs` | 8 pass |
| `node docs/tools/check-artifacts.mjs` on the approved artifacts | 0 problems, exit code 0 |
