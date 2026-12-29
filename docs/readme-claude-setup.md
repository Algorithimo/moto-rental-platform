# Reusing this Claude setup in another project

This repository is run with an AI assistant (Claude Code) under a written working agreement. This page explains what the setup is made of and how to carry it to a new repository. It describes this project on 2026-12-29; copy the structure, not the content.

## What the setup is

Four ideas hold it together:

1. **The issue is the specification.** Every piece of work is a GitHub issue of at most 4 hours with the same sections, and each one names its approach.
2. **The practice follows the problem.** An issue is planned with BDD + TDD, with TDD only, or with a verification list, depending on what it delivers.
3. **The assistant works in a loop with a finish line outside the code.** It goes through the issues of a milestone on its own, and stops at agreed points.
4. **`CLAUDE.md` is an onboarding document that grows.** Every obstacle that can happen again is written down, so the next session starts knowing it. What serves one area only is in a guide of that area, which the session opens when its task needs it.

## Files and folders

```
CLAUDE.md                     working agreement and project knowledge, read at the start of every session
CLAUDE.local.md               notes about one machine (tool paths, local hooks); not versioned
.gitignore                    ignores CLAUDE.local.md
.claude/skills/bdd-tdd/       skill that plans an issue: triage first, then scenarios and test plan
.claude/agents/planejador.md  agent that plans one issue (writes only its plan.md) or writes the text of a new one; the skill is preloaded in it
.claude/hooks/                guard of that agent and its tests
.claude/settings.json         permissions of the project: the connectors it does not use are denied
.gitleaks.toml                what the gate refuses inside a file, and its exceptions
.github/workflows/ci.yml      pipeline; six of its steps run the tooling of the method: the tests and the checkers of the pages and of the plans added
.github/workflows/gate.yml    refuses a secret, a file that .gitignore names, a vulnerable package
.github/workflows/roadmap.yml the whole roadmap against GitHub, weekly and by hand
.github/rulesets/main.json    what main asks for before a merge; applied by command
docs/
  roadmap.md                  goal, phases, order of work, dated timeline
  roadmap.html                the same plan as a swimlane activity diagram, with live issue status
  guide/*.md                  commands, patterns and hurdles of one area: cloud, testing, pages
  process.md                  business processes as the code runs them today, with divergences
  process/build.mjs           generator of the BPMN files and their drawings
  process/*.bpmn, *.svg       generated; never edited by hand
  architecture.md             parts, local deployment, tables, endpoints and qualities, compared with the code by a script of #84
  threat-model.md             threats at each boundary of trust, read before the plan of each issue of the sign-in
  scope.md, milestones.md     the method: artifacts complete and reduced, and each go or no-go
  adr/                        architecture decision records, with their index
  tools/check-artifacts.mjs   checker of the identifiers and counts of the artifacts, with its tests
  tools/check-plan.mjs        checker of the form of a plan, with its tests
  tools/check-roadmap.mjs     checker of the roadmap pages, alone and against GitHub, with its tests
  <artifact>.md               one page per artifact of the method (see "The artifacts of the method")
  milestone-N/NNN-short-name/ one folder per issue, by its milestone, created when work on it starts
    plan.md                   approach line, practice and alternatives; scenarios, test plan or verification list
    evidence/                 command outputs and screenshots that prove the acceptance criteria
    result.md                 what was done, what changed from the plan, what was learned
```

On GitHub: labels, milestones and issues (see "GitHub setup" below).

## Who plans an issue

A skill is loaded only when someone invokes it; writing its name in `CLAUDE.md` does not do that. An audit of this repository found plans written from memory of the rule. So:

- **The planner agent** carries the skill with it (`skills:` in its frontmatter) and runs on Opus. It has no shell: whoever calls it gives it the text of the issue and the facts about the code. It does not wait for approval; what the skill would ask, it decides and records in the plan.
- **A new issue** is written by the planner, as text in its report, with no file: whoever called it creates the issue and the owner is told. When the loop does that without asking is in `CLAUDE.md` ("Standing authorization"); the rules of the text are in the agent.
- **The sections live in `plan.md`** of the issue folder, and the issue body gets a link. Only a direct conversation with the owner waits for approval.
- **The checker** (`node docs/tools/check-plan.mjs <plan.md>`) says which section the approach asks for is missing or empty. It does not judge the content: that is the reviewer's. The pipeline runs it on the `plan.md` files a pull request adds, not on the ones already in `main`.
- **The guard** (`.claude/hooks/planner-guard.mjs`, in the hooks of the agent's frontmatter) refuses a write outside `docs/issues/<folder>/plan.md` or `docs/milestone-N/<folder>/plan.md` and sends the agent back while a plan it allowed this agent to write fails: three times at most, and then the pipeline is what refuses that plan. What each agent wrote is kept in the temporary folder of the machine. Claude Code skips the hooks of a project agent until the workspace trust dialog of the folder was accepted, and a `-p` session does not count.

## Sections of CLAUDE.md

| Section | What it holds | When you copy it |
|---|---|---|
| This file evolves | The rule that makes the file grow, and what does not belong in it | Copy as is |
| The project | What the product is, where the plan is, the state of the code in one paragraph | Rewrite |
| Read before you start | Which guide of `docs/guide/` to open for which task. A guide has the same three sections as below, for its area | Start empty; make a guide when an area fills this page |
| Commands | Build, run, test; each with the date it was last run | Rewrite; list only commands you ran |
| Patterns | Ways of doing things that are already true in the code | Start empty, fill as issues settle them |
| Known hurdles | Obstacles that cost time, with the solution | Start empty |
| Method | The roadmap of artifacts, who approves them and the gates of each phase | Keep only if the project follows the method; otherwise remove it and the three stops that name it |
| Issue planning follows the approach of the issue | The three approaches and how to classify an issue | Copy as is |
| Rules | Test discipline | Copy as is |
| Context before a decision | Show before, after, options and costs; wait for the choice | Copy as is |
| Defects | Reproducing test, `git bisect`, small commits | Copy as is |
| Working in a loop | One turn of the loop, standing authorization, where it stops | Copy, then replace the issue numbers and the cloud provider |
| Checklist before merging | The finish line in one list | Copy, then remove the items about files you do not have |
| Issue folder | The folder layout above | Copy as is |
| Learning is a goal | Practices are chosen at the start of each milestone and stay open to change | Keep only if learning the practices is a goal |

## The three approaches

| Label | When | Planning starts with |
|---|---|---|
| `bdd+tdd` | The issue changes behaviour a user or API client perceives, with more than one case | Given/When/Then scenarios, then the test plan |
| `tdd` | Code with logic but no business scenario | The test plan |
| `verification` | The deliverable is a document, decision, pipeline or cloud resource | A verification list: command and expected result |

Practices used for `verification` issues here: architecture decision record (MADR format), gap analysis, characterization test, infrastructure testing pyramid, smoke test, exploratory testing in sessions, documentation by reader need.

## Issue format

Every issue body has these sections, in this order:

```
## Approach          the practice and why it fits, and a note to assess alternatives before starting
## Why               the reason, tied to a step of the product's happy path or to a gap
## What to do
## Out of scope
## Acceptance criteria   checkboxes that can be verified
## Depends on        issue numbers
```

Each issue has three labels (phase, kind of work, size) plus the approach label, and one milestone; the issues of the milestone that is running also have a priority.

## GitHub setup

Labels used here. Create them with `gh label create <name> --color <hex> --description "<text>" --force`:

| Group | Labels |
|---|---|
| Phase | `phase-0` to `phase-5`, one per milestone |
| Kind of work | `backend`, `infra`, `frontend`, `tests`, `docs`, `decision` |
| Size | `S` (up to 1 hour), `M` (up to 2 hours), `L` (up to 4 hours) |
| Approach | `bdd+tdd`, `tdd`, `verification` |
| Priority | `priority-1` to `priority-3` (1 is done first) |

Milestones are the phases of the roadmap. Create them with `gh api repos/<owner>/<repo>/milestones -f title="<title>"`.

The file of the ruleset of `main` (`.github/rulesets/main.json`) asks for a pull request with no approval, its required checks green and up to date with `main`, refuses a force push and the deletion of the branch, and lets nobody bypass it. It names each check and the application that reports it; read them from a past pull request with `gh api repos/<owner>/<repo>/commits/<head sha>/check-runs --jq '.check_runs[] | [.name, .app.id] | @tsv'`. Apply it with `gh api --method POST repos/<owner>/<repo>/rulesets --input .github/rulesets/main.json` the first time, and with `--method PUT repos/<owner>/<repo>/rulesets/<id>` from then on. A second `POST` may create a second ruleset with the same name: list them first. In this repository the ruleset `main` exists (id 30679461), so only `PUT` is used; it was first applied on 2026-12-28 (#204). The file declares every field that GitHub returns for a rule: one that is left out takes the default of GitHub, and the file can then not be compared with what is read back.

When the rules block a merge:

- **A job is renamed.** The pull request changes the workflow and `main.json` together. Its own checks have the new name, so just before the merge the ruleset is applied from that branch. The other open pull requests are then updated.
- **GitHub Actions is down.** Wait: the required checks run there.
- **It cannot wait.** The owner decides, not the assistant: `gh api --method PUT repos/<owner>/<repo>/rulesets/<id> -f enforcement=disabled`, the merge, and then the command that applies the file, which puts it back. Read it back: nothing warns that it was left disabled.

## Steps for a new project

1. **Write the happy path.** A short numbered story of what a user does from start to finish. Every issue must point to one of its steps or to a named gap.
2. **Read the code before planning.** Record what exists and what is missing for each step, with file references. Do not plan from the README.
3. **Draft the backlog as a table and get it approved** before creating anything on GitHub: title, reason, kind, size, dependencies. Put a walking skeleton first: the thinnest version that runs end to end.
4. **Create labels, milestones and issues** with `gh`, in dependency order, so the numbers in "Depends on" are real.
5. **Copy the files:** `CLAUDE.md`, `.gitignore`, `.claude/skills/bdd-tdd/`, `.claude/agents/planejador.md`, `.claude/hooks/`, `.claude/settings.json` (with the names of your connectors), `.gitleaks.toml` (without the exceptions of this project), `.github/workflows/gate.yml`, `.github/rulesets/main.json` (with the names of your checks), `docs/tools/check-plan.mjs` and its test, `docs/tools/check-roadmap.mjs` and its test with `.github/workflows/roadmap.yml`, the steps of the pipeline that run the checkers, `docs/roadmap.md`, `docs/roadmap.html`, the empty `docs/guide/` pages you will use, and `docs/process/build.mjs` if you want process diagrams.
6. **Adapt them** (next section).
7. **Create your own `CLAUDE.local.md`** with what is specific to your machine.
8. **Start the first milestone** with the stop described in "Working in a loop": review the practice of each issue, then let the loop run.

## What to change after copying

| File | Change |
|---|---|
| `CLAUDE.md` and `docs/guide/*.md` | "The project", "Read before you start", "Commands", "Patterns" and "Known hurdles" are rewritten. In "Working in a loop" and "Checklist before merging", replace the issue numbers that mark when CI and the public URL start to exist, and the cloud provider. |
| `docs/roadmap.html` | `REPO` (owner/name), `ISSUES` (one entry per issue, in the order of work), `MS` (milestone names), `LANES` (kinds of work, matching the labels) and `CRIT` (issue numbers on the critical path). The page reads only open/closed status from GitHub; new issues are added to `ISSUES` by hand. |
| `docs/roadmap.md` | Goal, phases table, order of work and timeline. |
| `docs/process/build.mjs` | Replace the `models` array with your processes. Keep the layout and output functions. Run `node docs/process/build.mjs`. |
| `.claude/skills/bdd-tdd/SKILL.md` | Nothing, unless the approach labels change. |

## Specification of the documents

Each document answers one question for one reader. This is what each is, so it can be rebuilt for another project.

### docs/roadmap.md: what is planned and in what order

| Part | Content |
|---|---|
| Goal | The happy path of the product in numbered steps |
| Phases | One row per milestone: outcome, issues, estimate as an upper bound from the sizes |
| Order of work | A dependency flowchart (Mermaid) with the critical path to the first delivery |
| Timeline | Dated rows of what happened, newest decisions included. Only facts; no forecast dates |

### docs/roadmap.html: when each kind of work happens

A UML activity diagram with swimlanes (activity partitions), drawn as SVG by a script inside the page.

| Element | Meaning |
|---|---|
| Lane | A kind of work (`LANES`); the lane colour is a CSS variable with the lane name |
| Box | One issue, placed left to right in the order of work (the order of `ISSUES`, not the issue number) |
| Line from the start node to the end node | The sequence; where it changes lane, the kind of work changes |
| Dashed vertical line | Milestone boundary, with the milestone name and its issue count on top |
| Double outline | Issue on the critical path (`CRIT`) |
| Filled box | Closed issue, read from the GitHub API when the page opens |
| Table below the diagram | The same issues as rows: number, milestone, title, type, size, approach, status. It is open by default and is the accessible view of the diagram |

Rules that keep it readable: text is always in the text colour, never in the lane colour; the legend sits above the diagram; hovering a box shows the title and details; the diagram scrolls horizontally instead of shrinking.

### docs/process.md and docs/process/: what the product does today

Business processes in BPMN 2.0, drawn as they run in the code ("as-is"), not as they should be.

| Element | Convention |
|---|---|
| One diagram per process | Split a process when it no longer fits one screen; here rental became "start" and "return" |
| Pool | A system boundary. A second pool is used only for a separate process that receives a message |
| Lane | Who acts: the person, or the API |
| Gateway | A question ending in "?", with the outgoing flows labelled (yes/no, or the case) |
| End event per rejection | Each way the process can fail ends in its own named end event |
| Message flow | Dashed line between pools |
| Note with a grey bracket | A rule or a fact that does not fit a task name |
| Note with an orange bracket, starting with "Divergence:" | The code differs from the expected rule; it names the issue that addresses it |

`process.md` shows each drawing, names the source classes it was read from, and ends with a table of all divergences and the issue for each.

The generator `build.mjs` takes one model per process and writes both the `.bpmn` file (opens in demo.bpmn.io or Camunda Modeler) and the `.svg` shown on GitHub. A model has:

| Field | Content |
|---|---|
| `rows` | Named horizontal positions (y coordinates), one or more per lane |
| `pools`, `lanes` | Name, vertical position and height |
| `nodes` | `id`, `type` (start, end, gateway, user, service, send), `name`, pool, lane, `row` and `col` (a grid column) |
| `flows` | `from`, `to`, optional `label`; `message: true` for a message flow; `vfirst: true` to leave vertically before turning |
| `notes` | `target` node, position and width, `text`, and `divergence: true` for the orange kind |

After every change, render the drawing and look at it: lines crossing labels are fixed by moving a node to another column or a note to another side.

### docs/milestone-N/NNN-short-name/: how one issue was done

N is the number in the title of the issue's milestone; the folders of Milestone 0 stay in `docs/issues/`, and the pages of the whole project in `docs/`.

| File | Content |
|---|---|
| `plan.md` | A line `Approach:`; the practice chosen and the alternatives considered; then scenarios (Given/When/Then) and the test plan, the test plan alone, or the verification list (command and expected result), depending on the approach |
| `evidence/` | What proves each acceptance criterion: command output, screenshot, link |
| `result.md` | What was done, what changed from the plan and why, what was learned, what went into `CLAUDE.md` or a guide |

### Architecture decision records

MADR format: context, options considered with the good and bad of each, decision, consequences. Claims about external services link to the official page consulted, with the date.

### The artifacts of the method

The method is a reduced OpenUP roadmap with two processes in parallel. Each artifact is one Markdown page under `docs/`, derived from the previous approved one, closed by a traceability table, and approved by the owner before the next starts.

| Phase | Development process | Test process | Gate |
|---|---|---|---|
| Conception | Request, business process model, business use cases, use case points, proposal (when there is a client), requirements specification | Risk analysis, test plan | LCO |
| Elaboration | Architecture, system use cases, executable prototype of the screens | Functional test cases, UI test cases | LCA |
| Construction | Collaborations specification, coding | Test execution, test evaluation, risk mitigation | IOC |
| Transition | CI/CD, beta release, acceptance, release, memorial, next cycle | – | – |

Conventions: items carry identifiers with a prefix per kind (BR- business rule, UC- use case, FR-, NFR- and DR- requirements, RK- risk, FT- and UT- test cases) so one artifact can point to another; a script checks that every reference exists and that stated counts match. `docs/scope.md` puts the complete form of each artifact next to the reduced one and says what was given up. In a project that starts with code already written, Conception is derived from a diagnosis of the code, and the deviation is recorded.

## What is not in the repository

These live in the owner's personal configuration and have to exist on the new machine too:

- A personal instruction file for the assistant with language and working preferences.
- A hook that blocks commits on the main branch, so all work goes through a branch and a pull request.
- The GitHub CLI, logged in.

The project file wins over the personal one when they disagree.

## Trade-offs to know before adopting

- **The loop merges on its own.** That is safe only as far as the finish line is trustworthy. Before CI exists, the check is a local command and its saved output.
- **Lists embedded in files go stale.** The roadmap page and the process diagrams are updated by hand; the merge checklist is what keeps them current.
- **A long `CLAUDE.md` costs context in every session.** Record what cannot be learned from the code, and link to `docs/` for the rest. In #221 half of the page went to three guides. The cost of that: a session that does not open the guide of its task repeats a mistake already recorded there.
