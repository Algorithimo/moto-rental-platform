# Issue #203: result

The planner runs on Opus, carries the rules that the blind runs asked for, and writes the text of a new issue. An issue is created without a stop, and the owner is told.

## Proof of each criterion

| Criterion | Proof |
|---|---|
| Blind on a closed issue other than #188, form right, Opus and skill in the transcript, marks against a key written before | #185 at the parent of its work: [05](evidence/05-run-185.txt), [06](evidence/06-plan-185.md), [07](evidence/07-marks-185.md); the key ([04](evidence/04-key-185.md)) was committed 20 seconds before the first message of the agent. Marks: 10 of 10 behaviours, 3.5 of 4, 6 of 6, nothing wrong |
| Each mechanism with its failures; no status the API does not give | The plan of #185 adds no mechanism and is right in that; #188 shows the rule at work: [08](evidence/08-mechanisms-188.md), 11 of 12. **Met with gaps**: four scenarios do not say one of the two (answer or what is stored), and the retry that runs out of attempts has none |
| On a defect, the first test reproduces it; the rule is in the skill only | [07](evidence/07-marks-185.md), question 2; [01](evidence/01-texts.txt), C2 |
| A new issue: every section, labels, no file | [10](evidence/10-new-issue.md); the text became #204 |
| The four texts say the same; the checks pass as before | The table below; [01](evidence/01-texts.txt), [02](evidence/02-tools.txt) (21 pass, 0 problems) |
| No path of a machine, no name of a person | [11](evidence/11-no-path-no-name.txt) |

## The four texts side by side (C13)

| | Who writes an issue | Who creates it | How the owner is told | Which stops are left |
|---|---|---|---|---|
| `CLAUDE.md` | the planner | whoever called it; inside the loop, without asking | in the report of the turn: number, title, why | "Where the loop stops": changing the scope of an issue stays, creating one left |
| `docs/readme-claude-setup.md` | the planner, as text in its report | whoever called it | "the owner is told"; points to `CLAUDE.md` | points to `CLAUDE.md` |
| `.claude/agents/planejador.md` | itself, with no file | whoever called it | says nothing | says nothing |
| `.claude/skills/bdd-tdd/SKILL.md` | says nothing: it plans an issue that exists | says nothing | says nothing | says nothing |

No text contradicts another; each rule has one home.

## What changed from the plan

- **O7 used another subject.** The plan said the settings file of the worker (PA-8). The owner asked that day for the checks of merge and of security, so the run wrote that issue. It is #204, created by the new rule; it enters the roadmap in this pull request.
- `docs/readme-claude-setup.md` said that an issue has three labels and lists four kinds since this issue; the sentence was corrected.
- The first version of the plan expected the backlog to have 102 issues; with #204 it has 103.

## What was learned

- Opus does here what was expected of the more expensive model, at US$ 1.55 and US$ 2.49 for a plan, in three to seven minutes.
- The rule "do not propose what was left out on purpose" worked at the first try: asked for change data capture, the planner answered with the decision record and wrote no issue.
- An agent looks for what it lacks wherever it can: one run tried the package cache of the machine. What kept the run blind was the permission, not the text of the request.
- The hooks of the agent do not run in a new folder that nobody trusted, so in these runs the form was checked by hand.

The check at the public URL does not apply: nothing the API runs changed.
