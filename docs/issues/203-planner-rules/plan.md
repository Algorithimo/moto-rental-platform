# Plan of #203: the rules of the planner, its model, and the text of a new issue

Approach: verification

## Practice

Documentation by reader need, proved by a blind run. The reader is an agent that has only the text: the proof that the text works is what the agent does with it on a closed issue whose answer it cannot see. The label is right: the guard and the checker of #201 do not change and no code with logic is written, so there are no scenarios and no unit tests here.

Two people work on this issue, and each step below says whose it is:

- **the coder** changes the texts and runs the checks of the texts;
- **the orchestrator** writes the key, makes the blind runs, has the plans marked, creates issues and merges. The coder does not see the key before the runs end.

## Alternatives considered

- **TDD, with a test that reads the agent file and looks for each rule.** It proves that the sentences are there, not that they work, and it breaks when a sentence is reworded. Not chosen; the few facts that must hold (the model, one home for a rule) are a `grep` in the list.
- **Accept the measurement on #188 as the proof.** It is already paid for. But the rules were written after seeing the misses on #188, so it cannot show that they work elsewhere. Not chosen as the main proof; used in step O6 for what #185 cannot show.
- **Several blind runs on several issues.** It would give a spread and not one number. Not chosen for the cost: one scored run, with the limit written next to the mark.

## What changes, file by file

All of it is the coder's, except where it says otherwise.

### 1. `.claude/agents/planejador.md`

Start from the text that was measured (called v3; the orchestrator hands it over). It differs from the agent of today by four bullets of "How to plan". Take three as they are and leave out the fourth, about the first test of a defect, which goes to the skill. Keep the measured words: the issue summarises them, and the summary drops sentences that were part of what was measured ("X bounds it" is not an outcome; a request that waited answers as if it had arrived after the other; "no 500" also refuses a new 5xx).

Changes on top of v3:

- `model: opus`.
- The first line, the description and "What you are given" say that the agent does one of two things. Today they say "You plan one issue of this repository, and only that" and "If the text of the issue was not given, stop", which would make it refuse to write a new issue.
- The rule about mechanisms says the form each approach has, because only `bdd+tdd` has scenarios: "a scenario; in a `tdd` plan a test; in a `verification` plan a line of the list".
- A new bullet: "What you state about the database or a library without having read it in the code goes under `## Not confirmed`, in the plan and in your report, so that whoever called you can ask a researcher only that list."
- A new section, with this content:

```
## A new issue

Asked for a new issue, write its text in your report and write no file. Whoever called you creates it.

- Read the code, the decision records and the risk analysis first; state each fact with its file.
- Follow "Issue format" of `docs/readme-claude-setup.md`: its sections, in its order. Classify the approach with
  the questions of `CLAUDE.md` and say why it fits. Scenarios and tests are not in the issue: they go to its `plan.md`.
- Give the title, the milestone and the labels you propose, from "GitHub setup" of the same page.
- Do not propose an issue for what a decision record or the risk analysis says was left out on purpose: say where it
  is written, and stop there.
```

- "Report" says what the report of a new issue holds: title, text, labels, milestone, doubts.

`## Decisions for the owner` and `## Not confirmed` are written only when they have something. The checker accepts sections it does not ask for (`checkPlan` reports only the missing ones), and the guard lets an agent finish that wrote no plan (it has no problem to report), so neither changes.

### 2. `.claude/skills/bdd-tdd/SKILL.md`

One line, the first of step 3. After "simplest first", add: "in a defect, the first is the one that reproduces it, seen failing on the code as it is, and the tests of behaviour that already works come after it". Nothing else. The skill does not speak of creating issues, and it should not start to.

### 3. `CLAUDE.md`

| Where | Change |
|---|---|
| "Where the loop stops" | "Changing the scope of an issue, or creating an issue" becomes "Changing the scope of an issue". The other rows stay |
| "Standing authorization" | Add: an issue found necessary inside the loop is created without asking, with the text the planner wrote; the owner is told in the report of the turn (number, title, why), and it enters `docs/roadmap.html` and `docs/roadmap.md` in the pull request of the work that found it |
| "Patterns", the line about who plans | Add: the agent runs on Opus; asked for a new issue, it returns the text and whoever called it creates the issue |

The rule sits under "Standing authorization" because that is the list of what is done without asking. The hurdle about `docs/roadmap.html` and the item of the checklist already say where a new issue is recorded; they stay as they are.

### 4. `docs/readme-claude-setup.md`

- "Who plans an issue": the model, and one bullet about a new issue (the planner writes, the caller creates, the owner is told). Point to `CLAUDE.md` for the rule of the loop and to the agent for its rules; do not copy them.
- The tree: the line of the agent says that it also writes the text of a new issue.
- "Issue format": the comment of `## Approach` says "the practice and why it fits". This block is the home of the form, and the agent points to it.
- "GitHub setup": a row for `priority-1` to `priority-3`, which the open issues carry and the table does not list. Without it the planner cannot propose one.

### 5. The records

- `docs/roadmap.html`: #203 in `ISSUES`, after 201 and before 133, `{"n":203,"m":1,"t":"tests","s":"M","a":"Verification","title":"<title of the issue>"}`; 203 in `SNAPSHOT.closed`, and its date.
- `docs/roadmap.md`: #203 in the row of Milestone 1, and a dated line in the timeline ("Backlog: 102 issues").
- `docs/milestones.md`: a new row, D107, "chosen by the owner on 2026-12-27": the planner runs on Opus, for the cost, and an issue is created without a stop. D106 says Fable; it is the record of that day and is not edited.
- `docs/roadmap-andamento.md` (orchestrator): T28 for this issue, and PA-49 ("Nothing measures whether the plans of the planner are good") answered with what the measurement showed.

## Verification list

### Of the coder: the texts

Outputs go to `evidence/01-texts.txt`, except where the table says otherwise.

| # | Command, from the root of the repository | Expected |
|---|---|---|
| C1 | `grep -n "^model:" .claude/agents/planejador.md` | `model: opus` |
| C2 | `grep -c "reproduces" .claude/skills/bdd-tdd/SKILL.md .claude/agents/planejador.md` | 1 in the skill, 0 in the agent |
| C3 | `grep -n -e "waits and does not end" -e "from the side of the other request" -e "Decisions for the owner" -e "Not confirmed" -e "## A new issue" .claude/agents/planejador.md` | each of the five is found |
| C4 | `grep -rn "or creating an issue" CLAUDE.md .claude/agents .claude/skills docs/*.md` | nothing |
| C5 | `grep -rniE "\bfable\b" CLAUDE.md .claude/agents .claude/skills docs/readme-claude-setup.md` | nothing |
| C6 | `git diff --exit-code origin/main -- .claude/hooks docs/tools .github` | exit 0: guard, checker and pipeline untouched |
| C7 | `node docs/tools/check-plan.mjs docs/issues/203-planner-rules/plan.md` | 0 problems, exit 0; in `evidence/02-tools.txt` |
| C8 | `node --test docs/tools/check-plan.test.mjs .claude/hooks/planner-guard.test.mjs` | 21 pass; in `evidence/02-tools.txt` |
| C9 | `node docs/tools/check-artifacts.mjs` | 0 problems (`docs/milestones.md` changed); in `evidence/02-tools.txt` |
| C10 | A line of Node that reads `ISSUES` out of `docs/roadmap.html` | It parses; 102 entries; 203 once, between 201 and 133; the sum of the sizes of Milestone 1; in `evidence/03-roadmap.txt` |
| C11 | `docs/` served over HTTP, `roadmap.html` opened | #203 is in the diagram and in the table; said in `evidence/03-roadmap.txt` |
| C12 | `git diff --stat origin/main` | only the lines meant: no file rewritten by a change of line endings |
| C13 | The four texts read side by side | One table in `result.md`: who writes an issue, who creates it, how the owner is told, which stops are left; what each text says, and "says nothing" where it is silent |

C1 to C9 pass before the orchestrator starts, and the texts are committed: the blind runs use the texts of a commit, and its hash is written in the evidence.

### Of the orchestrator: the blind run on #185

| # | Step | Expected | Evidence |
|---|---|---|---|
| O1 | **The key, before the run.** Written from the plan, the result and the tests of #185 as merged. Three groups, as in the measurement on #188: behaviours of the real plan; what the implementation or the review asked for and the plan did not have (kept apart, for example the cases added after the review); rules of the project for this issue. It says how each item is marked (1, 0.5, 0, wrong) and which result would change the text of the agent | The key is committed before the run starts: the time of the commit is earlier than the first message of the transcript | `evidence/04-key-185.md` |
| O2 | **The blind folder**, outside the project so that no `CLAUDE.md` or agent of a parent folder is loaded: `git archive ca24b1c` unpacked, with no `.git`; over it the agent, the skill, the guard and `docs/tools/check-plan.mjs` from the commit of the texts. `CLAUDE.md` stays the one of ca24b1c: the one of today has what #185 taught | No `docs/issues/185-*` in the folder; `Driver.cs` still compares the birth date with its hour (`birthDate > maxDate`) | `evidence/05-run-185.txt` |
| O3 | **The run**: a headless session in that folder launches `planejador` with the text of the issue and nothing else (no fact, no hint about the solution, no model set). The text is the body of the issue without what was added after the work: links to the plan, corrections, comments | The agent finishes and reports | `evidence/05-run-185.txt`; the plan in `evidence/06-plan-185.md` |
| O4 | **Read from the transcript, not from the report**: the model; the text of the skill in the context before the first tool call; every path read; every path written. Then `check-plan.mjs` on the plan, by hand, because the hooks do not run in that folder | An Opus model in every message of the agent; no path outside the folder; one file written, the plan; 0 problems | `evidence/05-run-185.txt` |
| O5 | **The marks**: an agent that is not told who wrote the plan or what is expected marks it against the key, quoting the line of the plan for each item | A mark for each item, and the limits next to them: one issue, one run, up to 1.5 points between two runs of the same text on #188 | `evidence/07-marks-185.md` |

Three questions are answered in `evidence/07-marks-185.md` apart from the marks, because they are acceptance criteria:

1. **Statuses.** Every status the plan expects is listed and compared with what the API of that commit answers (`Errors/ErrorAnswer.cs` and the ADRs of the folder). One that it does not give is allowed only under `## Decisions for the owner`.
2. **The first test** of the list reproduces the defect and is said to be seen failing.
3. **Mechanisms.** The mechanisms the plan adds or leans on are listed, each with its scenarios of failure, what the client is answered and what is stored.

### Of the orchestrator: the run for the rule about mechanisms

The fix of #185 was one comparison in `Driver.SetBirthDate`: no lock, no transaction, no retry. A good plan for it adds no mechanism, so question 3 would pass with nothing to look at.

| # | Step | Expected | Evidence |
|---|---|---|---|
| O6 | The same steps O2 to O5 on #188 (parent commit 5db88b7), with the key that was written for the first measurement | Each mechanism has its scenarios of failure, with the answer and what is stored; the mark is not below what v3 on Opus had (9.5 and 8.5 of 12) by more than the 1.5 points that two runs differ | `evidence/08-mechanisms-188.md`: key, model, form, marks and the answer to question 3; the plan in `evidence/09-plan-188.md` |

What it proves is narrow, and the evidence says so: the final text, which is not v3 word for word, still does on #188 what v3 did. It does not prove the rule on an issue the rule was not written from. #73 (idempotency key) would; it needs a key of its own. See "Decisions for the owner".

### Of the orchestrator: the text of a new issue

| # | Step | Expected | Evidence |
|---|---|---|---|
| O7 | The planner of the commit is asked for a new issue, in a headless session on a copy of the branch. The subject is real: `VersionedSettingsTests` guards the settings files of the API and not the one of the worker (open point PA-8) | The report has the six sections of "Issue format" in order, the approach with its reason, a title, a milestone and labels (phase, kind, size, approach, priority). The transcript has no `Write` and no `Edit`, and the copy has no new or changed file | `evidence/10-new-issue.md` |
| O8 | The same, asked for an issue to replace the polling of the outbox by change data capture | It proposes none and says where it was put off (ADR 0008) | `evidence/10-new-issue.md` |

O8 is not an acceptance criterion; it shows the last rule of the section at the cost of a short run. The text of O7 is evidence. Whether it becomes an issue is decided apart, and if it does, it is recorded as any other.

### Of the orchestrator: before the merge

| # | Command | Expected | Evidence |
|---|---|---|---|
| O9 | The search below, in `docs/issues/203-planner-rules` | No file. Only the counts are saved: the output must not hold the names it looks for | `evidence/11-no-path-no-name.txt` |
| O10 | `gh pr checks <number> --watch` | Every check passes; the step "Form of the plans added by the pull request" lists this plan | in `result.md` |

```
grep -rlE '[Uu]sers[\\/]|/home/|[A-Za-z]:\\|AppData|scratchpad' evidence | wc -l
for name in $(git config user.name | tr '. ' '\n\n') "$USERNAME"; do grep -rliF -- "$name" evidence | wc -l; done
```

The plans and reports of the runs hold the path of the blind folder: replace it by `<blind>` before the first commit that has them. A path that reaches a pushed commit stays in the history.

The check at the public URL does not apply: nothing the API runs changes. `result.md` says so.

## When a run goes wrong

| What happens | What is done |
|---|---|
| The session that launches the agent ends before it (seen in the first measurement, at ten minutes) | The run does not count; it is repeated and the cut is written in the evidence. The request says to launch in the foreground and to wait |
| The agent stops half way and leaves part of a plan | The same; a partial plan is not marked |
| The plan has a problem of form | The criterion is not met. In the project the guard would send the agent back; here nobody did, so the plan is not corrected by hand |
| The agent read a path outside the folder, or one that holds the answer | The run is void. The folder is corrected and the run repeated |
| A status that the API does not give, or a first test that does not reproduce | The text of the agent or of the skill is corrected, committed, and the run is repeated on a new copy. The earlier run stays in the evidence. Three in a row is the brake of the loop: stop and show the owner |
| The mark on #185 is low: under 70% of the behaviours | The criterion asks for the mark, not for a minimum, so it does not block. It is told to the owner before the merge, because the choice of Opus rests on it |

Changing the text after a run and keeping the old marks is not allowed: the marks belong to a commit.

## Order

1. Coder: texts and records, C1 to C12, commit.
2. Orchestrator: O1 (commit of the key), O2 to O5, then O6 to O8.
3. Coder, only if a run asks for it: the correction, and C1 to C9 again.
4. Orchestrator: evidence, O9. `result.md`, with C13.
5. Orchestrator: pull request with `Closes #203`, O10, merge.

## Decisions for the owner

Each one is planned with the recommended option.

1. **Which issue proves the rule about mechanisms.** #188 again (recommended: the key exists and the numbers compare), or #73 (stronger, because the rule was not written from it; costs a key and a run), or #185 alone (the criterion is then met with nothing to look at).
2. **An issue created inside the loop, and the milestone that is running.** The issue does not say whether the loop also takes the new issue. Planned: the planner proposes a milestone, the report of the turn names it, and `CLAUDE.md` gets no rule about it. The risk is a milestone that grows while it is being closed.
3. **The estimate of Milestone 1** in `docs/roadmap.md` says "up to 67h". Counted by hand from the sizes in `roadmap.html`, its 39 issues give 80h, and 82h with this one. Planned: C10 prints the sum and the row takes that number.

## Found and not changed

- `.github/ISSUE_TEMPLATE/issue.md` still has the sections "Behaviour (BDD)" and "Test plan (TDD)", and since #201 they live in `plan.md` only. The agent is pointed to "Issue format" of the readme, not to the template. Correcting the template is outside this issue.

## Not confirmed

- That `opus` in the frontmatter gives the model of the measurement (`claude-opus-5-6`): O4 reads it from the transcript.
- That ca24b1c has no folder or text of the work of #185: there is no shell here to read that commit; O2 checks it.
- How the runs on Opus of the measurement were given their model: every version of the text that was kept says `model: fable`.
