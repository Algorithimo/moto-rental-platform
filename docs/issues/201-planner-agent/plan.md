# Plan of #201: a planner agent, and the form of a plan checked by script

Approach: tdd

## Practice

TDD, as the issue names: a script with logic (which sections a plan must have) and a guard with logic (which path may be written), with no business scenario. The skill `bdd-tdd` was invoked for this plan; its three waits for approval are records here, under the standing instruction of the loop.

## Alternatives considered

- **Verification only** (write the agent and the skill text, check by running once): cheaper, and it is what failed. The audit of 2026-12-27 showed that a rule nobody checks is followed from memory. Not chosen.
- **BDD + TDD**: there is one actor (who plans) and the cases are the three approaches; the test list below says them as well as scenarios would. Not chosen.
- **Read the label of the issue from GitHub inside the checker**: it would catch a plan that states the wrong approach, at the cost of a network call and a token in a script that today runs anywhere. Not chosen: the plan states its approach in one line, and the reviewer compares it with the issue.

## Design

1. **Checker**, `docs/tools/check-plan.mjs`, in the manner of `check-artifacts.mjs`: a pure function `checkPlan(text)` that returns a list of problems, and a command line that takes paths, prints `path: problem` and exits 1 when any plan has a problem. With no path it exits 0 and says that nothing was checked.
   - The plan states its approach in a line of its own: `Approach: bdd+tdd`, `Approach: tdd` or `Approach: verification`.
   - Required sections, by `##` heading, compared without case: every approach, `Practice` and `Alternatives considered`; `bdd+tdd`, `Behaviour (BDD)` and `Test plan (TDD)`; `tdd`, `Test plan (TDD)`; `verification`, `Verification list`.
   - A heading with nothing under it counts as missing.
2. **Guard of the planner**, `.claude/hooks/planner-guard.mjs`, called by the hooks written in the frontmatter of the agent. It reads the JSON of the hook from the standard input.
   - Before a write or an edit: the path must be `docs/issues/<folder>/plan.md` inside the project; anything else is refused (exit code 2, with the reason for the agent).
   - When the planner is about to finish: the plans it allowed this agent to write (noted at each allowed write, in a file of the temporary folder named after the session and the agent) are given to `checkPlan`; a problem sends the planner back (exit code 2, with the problems), three times at most. After that it may finish and the pipeline still refuses the plan. Changed after the review: looking at every new or changed plan held a planner for the plan of another agent.
   - The decisions are pure functions (`isPlanPath`, `problemsOf`), tested without a hook.
3. **Planner agent**, `.claude/agents/planejador.md`: model Fable; tools `Read, Grep, Glob, Write, Edit, Skill`; `skills: bdd-tdd`; the two hooks. Its text says: plan one issue, write only its `plan.md`, do not wait for approval and record each choice, state the approach line, end with the report (plan path, sections, skills loaded, doubts).
4. **Pipeline**: one step in the job "Build and test" of `ci.yml`, on pull requests only, that gives the checker the `plan.md` files the pull request adds (`git diff --name-only --diff-filter=A` against the base). Plans already in `main` are never listed, so they are not checked.
5. **Texts**: the skill `bdd-tdd` (in the loop or in an agent, record and go on; sections in `plan.md`, a link in the issue body); `CLAUDE.md` (the rule about where scenarios are written, a pattern, the command); `docs/readme-claude-setup.md`.
6. **Connectors denied** in `.claude/settings.json` (`permissions.deny`): mail, calendar, drive, documents, chat and the trackers of other tools, by the name of each server as `claude mcp list` prints it.

## Test plan (TDD)

Node's own test runner, as `check-artifacts.test.mjs`. Nothing sits behind an interface: the functions take text and paths. Order, simplest first:

| # | Level | Test |
|---|---|---|
| 1 | unit | a `tdd` plan with practice, alternatives and test plan has no problem |
| 2 | unit | a `tdd` plan without the test plan is told so, by the name of the section |
| 3 | unit | a `bdd+tdd` plan passes with behaviour and test plan, and fails without the behaviour |
| 4 | unit | a `verification` plan passes with its list and fails without it; it is not asked for a test plan |
| 5 | unit | a plan that states no approach, or one that does not exist, fails |
| 6 | unit | the practice and the alternatives are asked of every approach |
| 7 | unit | a heading with nothing under it counts as missing; headings are matched without case |
| 8 | process | the command exits 1 and prints `path: problem` for a bad plan, 0 for a good one, 0 with no path |
| 9 | unit | the guard allows `docs/issues/201-x/plan.md` and refuses a source file, `result.md` of the same folder, a path that leaves the folder with `..` and a path outside the project |
| 10 | unit | the guard, at the end, reports the problems of a plan the agent wrote and nothing when its plans pass or it wrote none |
| 11 | process | the guard as the hook calls it: JSON on the standard input, exit code 2 and the reason on a refused write, 0 on an allowed one |

Seen by hand, with the output kept in `evidence/`:

- the step of the pipeline red on a commit that removes a section of this plan, then green again;
- the planner run on a closed issue (#188): the plan passes the checker, no approval asked, the skill in the transcript;
- the planner told to write a source file: refused;
- the planner with a section of its plan deleted on purpose: sent back.

This plan is the first one the checker reads.

## What could be questioned

- The checker reads the form, not the content: a plan with empty words under each heading passes. Accepted: content is the reviewer's.
- Plans older than this issue do not state the approach line and would fail; they are not checked, and are not rewritten (out of scope).
- The hooks of an agent are a feature of the tool, not of the repository: the frontmatter fields and the exit codes are confirmed in its documentation before they are written, and proved by the runs above.
