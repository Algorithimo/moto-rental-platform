# Plan of #276: run the checkers in the pipeline, and check the roadmap against GitHub

Approach: tdd

## Practice

TDD, with Node's own test runner, as the other checkers. The new checker is code with logic and no business scenario, so there is no BDD section. Its logic is functions that take the text of the pages and the answers of GitHub; only a thin command line touches the disk and the network. The steps of the pipeline cannot be unit tested: each one is seen failing once, in a sample pull request that is closed and never merged.

How it is today, read at adb7ff9:

- `ci.yml` runs `check-plan.test.mjs`, `planner-guard.test.mjs` and the form of the plans a pull request adds. It does not run `check-artifacts.mjs`, its test, `check-references.mjs` or `perf/outbox-baseline.test.mjs`. `perf/report.test.mjs` runs only in `response-time.yml`.
- `check-references.mjs` has no test, and reads one page at a time.
- `docs/roadmap.html` holds `var REPO`, `var ISSUES` (JSON, one line) and `var SNAPSHOT` (one line, not JSON; its `closed` is a list of numbers). `docs/roadmap-andamento.md` holds the table under `## Tasks` (`| T1 | #158 ...`) and sections `## T1 - #158`.
- Compared by reading with the state of GitHub measured on 2026-12-29: the 134 entries, their milestones and the 81 saved as closed agree; T1 to T50 have no gap and no repetition. Nothing to correct is expected on `main`; the checker has the last word.

## Alternatives considered

| Choice | Chosen, and why | Not chosen |
|---|---|---|
| Practice | TDD | Characterization: there is no behaviour to preserve. Verification alone: which difference fails and which only warns is logic with many cases |
| Where the checks run (D152) | Steps at the end of the job "Build and test", each with `!cancelled()`. The job is already required, so they block a merge with no change of the ruleset and no renamed job | A job of its own, in parallel: it answers sooner, but blocks nothing until the owner applies a new ruleset. The steps take seconds |
| When the full comparison runs (D153) | Weekly (Monday) and by hand, in a workflow of its own | Daily: more red runs for the same news, because every pull request already prints every difference |
| Which pages the references are checked in (D154) | `README.md`, `CLAUDE.md`, `docs/*.md`, `docs/guide/*.md`, `docs/adr/*.md`, found at each run | A fixed list of the three pages that have them today: it goes stale in silence. `docs/issues/**`: they are records of a moment, and a later change of the code would ask to rewrite them; none has a reference today |
| Place of `check-references.mjs` | It stays in `docs/issues/001-diagnosis/`, with its test beside it: `CLAUDE.md` and closed issues cite that path | Moving it to `docs/tools/` |
| How the test files are found | `git ls-files '*.test.mjs'`: a new one runs with nobody remembering it, which is the fault this issue is about | Names written in the workflow; a glob given to `node --test`, which depends on the version of Node |
| What the base of a pull request is | The first parent of the merge commit that GitHub checks out (`HEAD^1`, with `fetch-depth: 2`) | The newest `main`, fetched during the run: when `main` moved, what others changed would look changed by this pull request, and it would go red for it |
| How the closed issues are known | The body of the pull request read from GitHub during the run, by the words GitHub accepts | The body in the event: running the job again would read the old text. GraphQL (`closingIssuesReferences`): exact, but one more kind of query and of answer to imitate in the tests |

## Design

**`docs/tools/check-roadmap.mjs`**, three modes, exit code 0 or 1:

| Command | Does | Used by |
|---|---|---|
| no option | Part 1, no network | pull request and push to `main` |
| `--against-github --base <roadmap.html of the base> --pull <number>` | Part 2 for a pull request: fails for what it changes, warns about the rest | pull request only |
| `--against-github` | Full comparison: fails for any difference | `roadmap.yml` |

`--base` and `--pull` go together; one without the other is refused with exit 1. `--api <url>` replaces the address of GitHub (default `https://api.github.com`), for the tests and the samples. The token comes from `GITHUB_TOKEN`, and is optional. The repository is the `REPO` of the page.

Functions, all pure except the last:

- `readRoadmap(html)`: `{ repo, issues, closed }`. A line that is missing, is not a list or is empty is an error that names it, never an empty list.
- `readProgress(markdown)`: rows of `## Tasks` and headings `## Tn - #n`. No row at all is a problem.
- `checkPages(roadmap, progress)`: the problems of part 1.
- `closedBy(body, repo)`: numbers after close, closes, closed, fix, fixes, fixed, resolve, resolves, resolved, in any case, with an optional colon, as `#N` or `owner/repo#N` of this repository.
- `compare(roadmap, github, closing)`: list of `{ issue, text }`.
- `touchedBy(base, head)`: numbers whose entry was added, removed or changed, or that entered or left `closed`. Only a change of position in the list is not a change of the entry.
- `readGitHub({ fetch, api, repo, pull, token })`: issues with `state=all&sort=created&direction=asc&per_page=100`, page after page until one has fewer than 100, without the pull requests; and the body of the pull request. Oldest first, so an issue created meanwhile moves no other to a page already read.

**Differences of part 2**, each with the number of the issue: in a milestone and not in the list; in the list under another milestone, or with none on GitHub; in the list and not an issue of GitHub; saved as closed and open; closed and not saved. The `m` of an entry is the number in the title of the milestone ("Milestone 1: ..."), not its id on GitHub, which is one more. An issue with no milestone and not in the list is no difference.

**What is printed.** One line for each finding, `PROBLEM: #277 is saved as closed and is open on GitHub` or `WARNING: ...`, and a last line with the counts. On GitHub Actions, also one annotation (`::error::` or `::warning::`) with all the numbers together, because the annotations of a step are limited. No text that comes from GitHub (title, body) is printed. The problem of an issue saved as closed adds: "if this pull request closes it, write Closes #N in its body and run the job again".

**The network is a mechanism that fails.** One time limit of 30 seconds covers all the requests together, with no retry. Any failure to read (time limit, connection, any status that is not 200, a body that is not the expected JSON, no issue at all) gives one result, "not compared", with its reason. What was read before the failure is thrown away. An error of the program is not one of these: it ends with exit 1.

**`check-references.mjs`** gains an exported function over many pages. With no page given it reads the set of D154, instead of the diagnosis alone, and prints the count of each page that has references. No reference in the whole set is a failure: the form changed and nothing was read. The path a loose "line N" belongs to is forgotten between pages. The line after the last one of a file that ends with a newline is accepted today; it does not exist, and becomes broken.

**`ci.yml`**, job "Build and test" (same name): `fetch-depth: 2` in the checkout; permissions of the job `contents: read`, `issues: read`, `pull-requests: read`; the step of the two tests is replaced by the first below, and the others are added. `GITHUB_TOKEN` is given to the last one only.

| Step | Command | When |
|---|---|---|
| Tests of the checkers and of the reports | `git ls-files -z '*.test.mjs' \| xargs -0 node --test`, in `bash` | always |
| Identifiers and counts of the artifacts | `node docs/tools/check-artifacts.mjs` | always |
| Code references of the pages | `node docs/issues/001-diagnosis/check-references.mjs` | always |
| The roadmap pages by themselves | `node docs/tools/check-roadmap.mjs` | always |
| The roadmap against GitHub, for what the pull request changes | `git show HEAD^1:docs/roadmap.html > "$RUNNER_TEMP/base.html"`, then the second mode | pull request |

The number of the pull request reaches the script by an environment variable, as `BASE_REF` does today. The push to `main` runs the first four; the deploy waits for them as it waits for the rest of CI, and they were green on the same content. The step of `response-time.yml` stays: it protects a measurement started by hand.

**`roadmap.yml`**, new: `schedule` (Monday) and `workflow_dispatch`; `contents: read` and `issues: read`; one job, "Roadmap against GitHub", limit of 5 minutes, one command. It is not in `main.json`. The deploy starts only from the workflow named CI (`deploy.yml`, `workflow_run`), so it does not see this one.

## Test plan (TDD)

One at a time, red, green, refactor, in this order. No test uses the internet: the functions receive `fetch` made for the test, and the tests of the command use a server on the loopback address, with the child process started without blocking (`spawn`, not `spawnSync`, or the server of the test could not answer).

`docs/tools/check-roadmap.test.mjs`, part 1 (unit):

1. A correct pair of pages has no problem.
2. An issue listed twice is named; so is one saved as closed twice.
3. A saved status for an issue that is not in the list is named.
4. A task id used by two rows is named with its two issues.
5. A task id missing from the sequence is named.
6. A task section with no row for its issue is named: no row at all, and a row with that issue under another id.
7. A row of another table (`| T4 #161 |`) is not a task; a put-off task with no section is not a problem.
8. A page with no `ISSUES`, no `SNAPSHOT`, an empty list or no row of tasks fails and says what could not be read.
9. Every problem is told, not only the first.

Part 2, comparison (unit):

10. The same state on both sides has no difference, also with closed issues and with an issue that has no milestone and is not listed.
11. An issue of a milestone that is not in the list is named.
12. An issue in another milestone is named with both; with no milestone on GitHub too.
13. A saved status that is not the real one is named, in both directions.
14. An entry whose number is not an issue of GitHub is named; a number that is a pull request counts as that.
15. The closing words: each form, in any case; not `#12` alone, not `encloses #12`, not an issue of another repository; an empty body closes nothing.
16. An issue the pull request closes counts as closed: saved as closed there is no difference; not saved, there is one.

Part 2, what fails and what warns (unit):

17. An issue opened, closed or moved on GitHub that the pull request does not touch is a warning that names it, exit 0.
18. A wrong entry added by the pull request is a problem, exit 1.
19. A false status saved by the pull request is a problem, in both directions; so is an entry it removes while the issue is in a milestone.
20. A pull request that corrects an old difference has no problem.
21. A list only put in another order touches no issue.
22. A problem and a warning together: both are told, exit 1.
23. With no base (full comparison), every difference is a problem.

Reading GitHub (unit, `fetch` of the test):

24. Two pages are read to the end, and pull requests are left out; exactly 100 items ask for one more page.
25. It never answers: at the time limit (short in the test), "not compared", with the reason.
26. The first page answers and the second fails: "not compared", with no difference told from the half that was read.
27. The issues answer and the body of the pull request does not: "not compared". Otherwise a pull request that closes its issue would fail for no fault.
28. 401, 403 (limit of requests), 404, 500, a page of HTML with status 200 and a list with no issue: "not compared", with the status or the reason.
29. The token is sent when there is one, and its value is in no output.

The command (process, server on the loopback address):

30. For a pull request with GitHub not answering: exit 0, prints "not compared", and does not print "0 differences".
31. The full comparison with GitHub not answering: exit 1, the reason, and not "0 differences".
32. Full comparison with three differences: exit 1 and the three numbers; with none, exit 0. Run twice, it says the same: it only reads.
33. Pull request mode with a base that cannot be read, or with only one of `--base` and `--pull`: exit 1, saying which. Never "nothing changed".
34. On GitHub Actions there is one annotation with every number; outside it there is none.

`docs/issues/001-diagnosis/check-references.test.mjs` (unit; 35, 36 and 40 start green, because the behaviour exists, and are then seen failing by a change made on purpose):

35. A reference to a line that exists passes, and "lines N and M" after it is read against the same file.
36. A missing file and a line beyond the end are told.
37. The line after the final newline is broken.
38. Many pages: each problem names its page, and a loose "line N" at the start of a page does not take the file of the page before.
39. With no page given, the set of D154 is read, `docs/issues` is not, and no reference at all fails.
40. The command exits 1 when a reference is broken and 0 when none is.

If test 37 shows a reference of today as broken, the page is corrected here ("what they found corrected").

## Failures seen on purpose, and proofs

Before the first push, each command runs locally with its exact text, from Git Bash. The samples are pushed after the pull request of the issue is green. None is merged; each is closed and its branches deleted.

| # | What | Expected | Evidence |
|---|---|---|---|
| V1 | The four commands of "always" on the branch | exit 0; 7 test files run; time of each, a few seconds | `01-local.txt` |
| V2 | The pull request of #276, which says `Closes #276` and saves 276 as closed while it is open | The five steps green, "Build and test" green | `02-pull-request.txt` |
| V3 | Sample A, pull request to `main`, one fault for each step: an expected value changed in each of the 7 test files; a stated count of an artifact; a reference to line 99999; a listed issue and a task id repeated; an entry for issue 99999 and #277 saved as closed | Each of the five steps red for its own fault, read in the log: the 7 files named, #99999 and #277 named; the steps of .NET green | `03-each-step-red.txt` |
| V4 | Sample B, from `sample/276-head` to `sample/276-base`. The base has #26 saved as closed, #30 under Milestone 1 and #51 left out. The head changes one line of another page and gives `roadmap.yml` a `push` for that branch | Pull request: green, with a warning naming #26, #30, #51 (and #276, still open). Full comparison of the same commit: red, naming the same | `04-warnings-and-full.txt` |
| V5 | Sample B, one more commit, with `--api http://127.0.0.1:9` in both workflows | Pull request: green, "not compared". Full comparison: red, with the reason | `05-not-compared.txt` |
| V6 | `gh api repos/<owner>/<repo>/rules/branches/main`, and the runs of `deploy.yml` during the samples | The six checks of the file, the full comparison not among them; no run of the deploy | `06-no-merge-no-deploy.txt` |
| V7 | `git diff origin/main -- .github` | No `name:` of a job changed; `main.json` untouched | `06-no-merge-no-deploy.txt` |
| V8 | After the merge, by the session that merges: CI on `main` green, and `gh workflow run roadmap.yml --ref main` | Both green once #276 is closed; told in a comment on the issue | the comment |

A new workflow can be started by hand only once it is in `main`, so before the merge the full comparison is started by the `push` of sample B. That `push` never enters the branch of the issue. The samples do not reach the deploy: `deploy.yml` takes only a run of CI on `main` whose event is a push, theirs is `pull_request`, and `roadmap.yml` is not CI. No request to the public URL can show this change; `result.md` says so.

Sample B uses a base of its own, so no real issue is closed or moved to be seen as a difference.

## Records in the same pull request

- `docs/roadmap.html`: 276 in `SNAPSHOT.closed`, and the date. `docs/roadmap.md`: a row of the timeline. `docs/roadmap-andamento.md`: row and section of the task, the state of #276 in "Issues of 2026-12-29", and proposal 5 as resolved.
- The task id is T51 only if the other session did not take it. The second pull request to be updated with `main` takes the next id; the new check goes red if both keep it.
- `docs/milestones.md`: D152, D153, D154, and #276 in the table of the open issues.
- `docs/risk-analysis.md`: the mitigation of RK-23 gains that the checkers and their tests run on every pull request. Section 6 says they run by hand only: it is a dated record, so it gets a note, not a rewrite. No new risk (RK-44 is not used), so the count stays at 39.
- Open points. PA-70: when reading GitHub is refused for good (a permission removed), pull requests stay green with only the warning "not compared"; the weekly run is what goes red, and it does not read the body of a pull request. PA-71: the row of issues of each phase in `roadmap.md`, and the number of issues in the `aria-label` of `roadmap.html`, are still typed by hand and not checked, because the issue does not ask for it.
- `docs/guide/pages.md`: the command that runs every test in place of its two rows, the command of the roadmap and how to read its answer. `docs/guide/cloud.md`: `roadmap.yml`, started by hand. `CLAUDE.md`: the row of the references (no page given reads them all) and the hurdle about `roadmap.html`, which now has a check; it was close to its size limit, so it must not grow by more than a line.
- `docs/readme-claude-setup.md`: the new checker and workflow in the list of files and in "Copy the files".
- `perf/README.md` and `docs/guide/testing.md` keep their commands, which still work.

## Not confirmed

About GitHub, GitHub Actions and git; nothing here was read in the code. V2 to V5 prove those marked with one of them.

1. The checkout of a pull request is a merge commit whose first parent is the base it was made with, and `fetch-depth: 2` brings that parent (V2, V4).
2. The later `git fetch --depth=1` of the step of the plans still works after a checkout of depth 2 (V2).
3. `issues: read` and `pull-requests: read` are enough for the two readings, also in a pull request from a fork (V2; the fork is not tried).
4. The closing words and the forms GitHub accepts are the ones listed. A word inside a code block or a comment of the body would be counted here and not by GitHub.
5. A step shows at most about ten annotations of each kind.
6. A new workflow runs on the `push` of a branch that is not `main`, and cannot be started by hand before it is in `main` (V4).
7. The version of Node on `ubuntu-24.04` has `fetch` and `AbortSignal.timeout`; `perf/outbox-baseline.test.mjs` and `check-artifacts.test.mjs` were never run on Linux in the pipeline (V2).
8. GitHub turns off the schedule of a public repository with no activity for about 60 days, and tells the owner of a scheduled run that failed.
9. The list of issues, asked right after an issue is closed, already says closed.
