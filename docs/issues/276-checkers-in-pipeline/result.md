# Result of #276: the checkers run in the pipeline, and the roadmap is checked against GitHub

## What was done

- The job "Build and test" ends with five steps: every `*.test.mjs` of the repository (7 files), the checker of the artifacts, the code references of every page of D154, the roadmap pages by themselves and, on a pull request, the roadmap against GitHub. No job changed its name and the ruleset is untouched.
- `docs/tools/check-roadmap.mjs` is new, with its tests. `.github/workflows/roadmap.yml` is new: the whole comparison each Monday and by hand.
- `check-references.mjs` reads many pages, names the page of each problem and refuses the line after the final newline. It has its first tests.
- On `main` there was nothing to correct: 160 references, 0 broken; 134 issues and 50 tasks in agreement with GitHub.
- 44 tests added in Node. No .NET code changed; the suite of .NET ran in the pipeline.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| On a pull request each checker and each test file runs; each step seen failing once | met | `evidence/02-pull-request.txt`, `evidence/03-each-step-red.txt` (7 files named) |
| The tests of the new checker cover every fault of both parts, and a correct page | met | `check-roadmap.test.mjs`, `evidence/00-tdd-log.txt` |
| A difference the pull request does not touch warns, names the issue and stays green | met | `evidence/04-warnings-and-full.txt` |
| A wrong entry or a false saved status fails and names the issue | met | `evidence/03-each-step-red.txt` (#277, #99999) |
| A pull request that closes an issue and saves it as closed passes before the merge | met | `evidence/02-pull-request.txt`: #276 open, saved as closed, 0 problems |
| GitHub not answering: the pull request passes with "not compared", the full comparison fails with the reason | met | `evidence/05-not-compared.txt` |
| The full comparison, red once, names every difference and stops no merge and no deploy | met | `evidence/04-warnings-and-full.txt`, `evidence/06-no-merge-no-deploy.txt` |
| On `main` all pass | in part: proved on the branch; `main` is checked after the merge (V8) | |
| No job changes its name, or the ruleset is updated | met | `evidence/06-no-merge-no-deploy.txt` |

## To do after the merge (V8), by the session that merges

1. Check that CI is green on `main`.
2. Run `gh workflow run roadmap.yml --ref main` once #276 is closed, and check that it is green.
3. Tell both in a comment on the issue, without any address.

No request to the public URL can show this change: it touches no product code.

## What changed from the plan

- `check-references.mjs` has no exported function: its tests run the command in a folder made for them, which proves the same with less code.
- Two tests and one assertion were added: nothing of an answer of GitHub that is not JSON is printed (the message of a parse error quoted it); "not compared" is annotated on GitHub Actions; an annotation names both issues of a finding about two (seen in sample A, where only one of the two was named; `03-each-step-red.txt` holds the output from before this fix).
- Besides 35, 36 and 40, the tests 7, 9, 20, 21 and 22 started green and were then broken on purpose. The tests 26 and 27 were written and made green together.
- An empty saved status is refused, as the design says; the data of some tests was adjusted for it.
- In sample A the check against GitHub also named #276, saved as closed and open, because a sample says no closing word.

## Confirmed in the documentation of GitHub

- The closing words, the colon and the upper case: "Linking a pull request to an issue" (github/docs, `linking-a-pull-request-to-an-issue.md`). They count only when the pull request targets the default branch, and a commit message closes too; the checker reads the body only.
- Annotations: 10 warnings and 10 errors for each step (REST API of check runs, `output.annotations`).
- The schedule of a public repository is turned off after 60 days with no activity, and the notification of a scheduled run goes to who last changed the `cron` line ("Events that trigger workflows").

## Not confirmed

- That the list of issues says closed right after an issue is closed (item 9 of the plan).
- A pull request from a fork was not tried.
- That the new workflow cannot be started by hand before it is in `main` was not tried. It did run on the `push` of a sample branch.
- The schedule itself has not fired yet.

## What was learned about the practice

With the network behind a function that receives `fetch`, every answer of GitHub was a test, and the samples only had to prove the wiring of the workflow. The samples still found one fault of the output that no test asked about.
