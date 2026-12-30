# Result of #86: functional test cases

2026-12-29. Practice: derived artifact with traceability, by the [plan](plan.md).

## What was done

[`docs/functional-test-cases.md`](../../functional-test-cases.md), version 1.0: 118 cases, one for each flow of the 15 detailed system use cases, checked against the code at `4e197fc`, with #27 in it. Of them 46 are automated, 40 in part, 2 have no test, 26 are planned by an open issue, 1 is checked by a script and 3 in part by a script; 97 tests are pointed to. A [script](evidence/check-test-cases.mjs) compares the page with its sources. No code of the product changed, so no request can show anything and nothing was checked on the Compose stack. The .NET suite was not run here: the pipeline runs it on the pull request.

## Acceptance criteria

| # | Criterion | State | Proof |
|---|---|---|---|
| 1 | Every detailed system use case has at least one case per flow | Met | 118 of 118 flows: 15 main, 45 alternative, 58 exceptions ([01](evidence/01-check.txt)) |
| 2 | Every case traces to a requirement | Met | 118 of 118, each to one of its use case; 29 requirements have a case and 5 are listed with none, because their use case is not detailed ([01](evidence/01-check.txt)) |
| 3 | The document ends with a traceability table and its counts match | Met | Section 10, compared by the script ([01](evidence/01-check.txt)); `check-artifacts.mjs` prints `FT 118` and 0 problems ([07](evidence/07-checkers.txt)) |
| 4 | No invented usage number; estimates are labelled | Met | Every number with a unit is a rule, a setting or data of a case ([04](evidence/04-numbers.txt)) |
| 5 | The owner approved the document, recorded in `docs/milestones.md` | Met in part | Registered as pending under LCA ([06](evidence/06-approval-and-issues.txt)); the owner looks at #84 to #88 together after the prototype (PA-90) |

## Verification list of the plan

| Check | Result |
|---|---|
| V1 to V4 | 0 differences ([01](evidence/01-check.txt)) |
| V5 | 18 deliberate breaks, the 14 of the plan and four more, each refused and named; the untouched page exits 0 ([02](evidence/02-deliberate-breaks.txt), [script](evidence/deliberate-breaks.mjs)) |
| V6 | Table of the writer ([03](evidence/03-cases-against-tests.md)); to be checked by the reviewer |
| V7 | For the reviewer |
| V8 | The open choices named in the page: [05](evidence/05-open-choices.txt); to be read by the reviewer |
| V9, V10, V11 | [04](evidence/04-numbers.txt), [06](evidence/06-approval-and-issues.txt) |
| V12 | Every checker with 0 ([07](evidence/07-checkers.txt)) |
| V13 | Rendered on GitHub: [the shared data](evidence/08-v13-data.png), [SUC-12](evidence/08-v13-suc-12.png), [the tests](evidence/08-v13-tests.png), [traceability](evidence/08-v13-traceability.png) |
| V14 | Only the files of the plan changed; the changed pages are valid UTF-8; no path of the machine in the evidence |
| V15 | The required checks of the pull request |

## What differs from the plan

- **SUC-10 A1 is partly automated**, and not with no test: the test of the examples of the document sends two photos to one driver.
- **More cases are in part than the plan foresaw.** It listed the traps it had found. Reading each test against the whole row found others, mostly "nothing is stored" that no test reads. The table of V6 says each.
- **Four breaks more** (o to r): the script also refuses a case that its screen does not receive and nobody lists, a case in part that is not among the missing tests, a case called checked whose flow is still open, and a script that does not exist.
- **#27 entered `main` before this.** As the plan foresaw, FT-001, FT-002, FT-006 and FT-010 no longer wait for it and its row left section 9, so 17 issues receive cases. They are proved by scripts of #27 and not by .NET tests: three of them only in part, and three of them by a script that a person runs. The state "partly checked by" was not in the plan, which had only "checked by".
- **RK-53, which the plan did not foresee**, came with #27: the medium and low risks of section 10 are 12 and not 11. Its case is FT-022, and the start of the stack itself is asked by the smoke test.
- **Section 7 scrolls a little to the side** on a window of 1600 pixels, as section 8 does: the names of the tests are long and do not break. The tables of the cases fit.

## What the review found

The first version, `1f43975`, was refused for two reasons, both corrected here.

- **Three cases called automated promised a field that no test reads**: FT-019, FT-029 and FT-054. The same mistake was searched in the others and found in FT-038 and FT-061. The table of V6 says what changed in each ([03](evidence/03-cases-against-tests.md)).
- **PA-95 and PA-96 recommended something else than the plan, with no reason given.** They say again what the plan recommends; what was written before is one of the other options.

## Found in a source

SUC-10 E6 of the [system use cases](../../system-use-cases.md) says that a photo is refused with 409 when another request changed the driver. The code refuses it only when the driver was removed: `Driver` has no version of the row, so of two photos sent together the last one stays. The page was not changed here. It is an observation of the [progress page](../roadmap-andamento.md), for #24. FT-048 says what is proved.

## What was learned about the practice

- Reading the assertions against the whole row is what showed the gaps: the name of a test promises more than its assertions read.
- The script proves that a test exists and has the sentence. It does not prove that the test asks for the rest of the row: that was read, case by case.

## Open

- PA-95: the missing tests of what exists. Recommended: one new issue for all of them, starting with FT-070 and FT-104, the process that stops after saving.
- PA-96: which cases enter which issues. Recommended: one line in each issue, with the link of the page and the names of its cases.
- The sentences of the answers 405 and 415 have no test (section 7).
- When an issue of the page closes, the script fails on "planned (#n)" until the cases say what exists. That is meant.
