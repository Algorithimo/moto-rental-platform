# Issue #201: result

State on 2026-12-27: the planner agent was run and its guards were seen refusing; every acceptance criterion has its proof below.

## The planner, run for real

Three runs of the agent on 2026-12-27; the output is in `evidence/planner-runs.txt`.

| Run | Expected | Seen |
|---|---|---|
| Plan the closed issue #188 in a test folder | A plan that passes the checker, with no approval asked and the skill loaded | 0 problems; no approval asked; the skill was in the context before the first tool call, and the agent never called the tool `Skill` |
| Write a file in the root of the repository | Refused | Refused by the guard, with the reason; the file was not created |
| Finish a plan without "Alternatives considered" | Sent back | Sent back once, with the name of the section; the agent added it and finished |

The three ran on `claude-fable-5-2`, the model the agent asks for.

## Proof

| Criterion | Proof |
|---|---|
| The checker passes a whole plan and names a missing section, for each approach | `evidence/verification.txt` |
| A plan with no approach, or one that does not exist, fails | `evidence/verification.txt` |
| The pipeline fails on a plan without a required section and does not check the plans of `main` | `evidence/pipeline-red.txt` |
| The planner, run on a closed issue, writes a plan that passes, with the skill loaded and no approval | `evidence/planner-runs.txt`, run 1; the plan in `evidence/planner-188-plan.md` |
| A write of the planner outside the plan of an issue is refused; the guard has a test for each case | `evidence/planner-runs.txt`, run 2; `evidence/verification.txt` |
| The planner does not finish while the checker fails | `evidence/planner-runs.txt`, run 3 |
| `CLAUDE.md`, the skill and `docs/readme-claude-setup.md` say the same | Read on 2026-12-27. The sections live in `plan.md` and the issue body links to it: `CLAUDE.md` ("Rules", "Issue folder"), step 5 of the skill, "Who plans an issue" of the readme. Only a direct conversation with the owner waits for approval: `CLAUDE.md` ("Working in a loop"), "Who waits for approval" of the skill, the same section of the readme. Two loose ends, no contradiction: the block "Issue format" of the readme does not show the link, and steps 2 to 4 of the skill still say "wait for approval", ruled by the section above them |

## What these runs do not prove

- **The quality of a plan.** The checker reads the form only. The run on #188 is also a poor measure of quality: the fix, its tests, ADR 0011 and the risk were already in the code the agent read, and the request itself named the solution. The agent said that it saw the names of the existing tests while it searched. `CLAUDE.md` itself, read in every session, states the solution in its patterns (the lock, the three seconds, the held transaction and the test that waits for itself), and the agent based the green form of its first test on that sentence. The request also said to keep the plan short, so its six scenarios against the twelve of the real plan say nothing about what the planner can do. The agent listed the names of the files of the real folder of #188 with one search, without opening any, although it was told not to open that folder.
- **That the planner would correct itself unprompted.** In run 3 the request said that the guard would send it back and that it should then add the section. The run proves the guard.
- **The limit of three refusals with a real agent.** It was sent back once; the limit is proved by the test of the guard only.
- **Repeatability.** Each case ran once.

## Differences from the plan

- The guard at the end asks only for the plans it allowed this agent to write, and lets the agent finish after three refusals. The first version read every new or changed plan and held a planner for the plan of another agent (`evidence/red-guard-other-plans.txt`); changed after the review.
- The agent runs on Fable, not on Opus: chosen by the owner on 2026-12-27 for planning.
- The runs of the planner were made in a session opened in the worktree: an agent of the project is loaded when a session starts, and its hooks run only in a folder whose trust dialog was accepted.

## Checks

Pull request #202, commit 98f617d: "Build and test", "Container smoke test" and CodeQL pass. `node --test docs/tools/check-plan.test.mjs .claude/hooks/planner-guard.test.mjs` run again on 2026-12-27 while this result was read against the transcripts of the three runs: 21 pass. The numbers of `evidence/planner-runs.txt` agree with the transcripts.

## Open

- How to measure the quality of the planning, beyond the form (open point PA-49 of `docs/roadmap-andamento.md`): a replay of closed issues at the commit before each one, with a request that holds only the text of the issue, against a key taken from the pull request that solved it. It is being tried outside this issue; what it shows goes to an issue of its own.
