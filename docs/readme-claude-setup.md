# Reusing this Claude setup in another project

This repository is run with an AI assistant (Claude Code) under a written working agreement. This page explains what the setup is made of and how to carry it to a new repository. It describes this project on 2026-12-21; copy the structure, not the content.

## What the setup is

Four ideas hold it together:

1. **The issue is the specification.** Every piece of work is a GitHub issue of at most 4 hours with the same sections, and each one names its approach.
2. **The practice follows the problem.** An issue is planned with BDD + TDD, with TDD only, or with a verification list, depending on what it delivers.
3. **The assistant works in a loop with a finish line outside the code.** It goes through the issues of a milestone on its own, and stops at agreed points.
4. **`CLAUDE.md` is an onboarding document that grows.** Every obstacle that can happen again is written down, so the next session starts knowing it.

## Files and folders

```
CLAUDE.md                     working agreement and project knowledge, read at the start of every session
CLAUDE.local.md               notes about one machine (tool paths, local hooks); not versioned
.gitignore                    ignores CLAUDE.local.md
.claude/skills/bdd-tdd/       skill that plans an issue: triage first, then scenarios and test plan
docs/
  roadmap.md                  goal, phases, order of work, dated timeline
  roadmap.html                the same plan as a swimlane activity diagram, with live issue status
  process.md                  business processes as the code runs them today, with divergences
  process/build.mjs           generator of the BPMN files and their drawings
  process/*.bpmn, *.svg       generated; never edited by hand
  issues/NNN-short-name/      one folder per issue, created when work on it starts
    plan.md                   practice chosen and why; scenarios, test plan or verification list
    evidence/                 command outputs and screenshots that prove the acceptance criteria
    result.md                 what was done, what changed from the plan, what was learned
```

On GitHub: labels, milestones and issues (see "GitHub setup" below).

## Sections of CLAUDE.md

| Section | What it holds | When you copy it |
|---|---|---|
| This file evolves | The rule that makes the file grow, and what does not belong in it | Copy as is |
| The project | What the product is, where the plan is, the state of the code in one paragraph | Rewrite |
| Commands | Build, run, test; each with the date it was last run | Rewrite; list only commands you ran |
| Patterns | Ways of doing things that are already true in the code | Start empty, fill as issues settle them |
| Known hurdles | Obstacles that cost time, with the solution | Start empty |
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
## Approach          the practice, and a note to assess alternatives before starting
## Why               the reason, tied to a step of the product's happy path or to a gap
## What to do
## Out of scope
## Acceptance criteria   checkboxes that can be verified
## Depends on        issue numbers
```

Each issue has three labels (phase, kind of work, size) plus the approach label, and one milestone.

## GitHub setup

Labels used here. Create them with `gh label create <name> --color <hex> --description "<text>" --force`:

| Group | Labels |
|---|---|
| Phase | `phase-0` to `phase-4`, one per milestone |
| Kind of work | `backend`, `infra`, `frontend`, `tests`, `docs`, `decision` |
| Size | `S` (up to 1 hour), `M` (up to 2 hours), `L` (up to 4 hours) |
| Approach | `bdd+tdd`, `tdd`, `verification` |

Milestones are the phases of the roadmap. Create them with `gh api repos/<owner>/<repo>/milestones -f title="<title>"`.

## Steps for a new project

1. **Write the happy path.** A short numbered story of what a user does from start to finish. Every issue must point to one of its steps or to a named gap.
2. **Read the code before planning.** Record what exists and what is missing for each step, with file references. Do not plan from the README.
3. **Draft the backlog as a table and get it approved** before creating anything on GitHub: title, reason, kind, size, dependencies. Put a walking skeleton first: the thinnest version that runs end to end.
4. **Create labels, milestones and issues** with `gh`, in dependency order, so the numbers in "Depends on" are real.
5. **Copy the files:** `CLAUDE.md`, `.gitignore`, `.claude/skills/bdd-tdd/`, `docs/roadmap.md`, `docs/roadmap.html`, and `docs/process/build.mjs` if you want process diagrams.
6. **Adapt them** (next section).
7. **Create your own `CLAUDE.local.md`** with what is specific to your machine.
8. **Start the first milestone** with the stop described in "Working in a loop": review the practice of each issue, then let the loop run.

## What to change after copying

| File | Change |
|---|---|
| `CLAUDE.md` | "The project", "Commands", "Patterns" and "Known hurdles" are rewritten. In "Working in a loop" and "Checklist before merging", replace the issue numbers that mark when CI and the public URL start to exist, and the cloud provider. |
| `docs/roadmap.html` | `REPO` (owner/name), `ISSUES` (one entry per issue, in the order of work), `MS` (milestone names), `LANES` (kinds of work, matching the labels) and `CRIT` (issue numbers on the critical path). The page reads only open/closed status from GitHub; new issues are added to `ISSUES` by hand. |
| `docs/roadmap.md` | Goal, phases table, order of work and timeline. |
| `docs/process/build.mjs` | Replace the `models` array with your processes. Keep the layout and output functions. Run `node docs/process/build.mjs`. |
| `.claude/skills/bdd-tdd/SKILL.md` | Nothing, unless the approach labels change. |

## What is not in the repository

These live in the owner's personal configuration and have to exist on the new machine too:

- A personal instruction file for the assistant with language and working preferences.
- A hook that blocks commits on the main branch, so all work goes through a branch and a pull request.
- The GitHub CLI, logged in.

The project file wins over the personal one when they disagree.

## Trade-offs to know before adopting

- **The loop merges on its own.** That is safe only as far as the finish line is trustworthy. Before CI exists, the check is a local command and its saved output.
- **Lists embedded in files go stale.** The roadmap page and the process diagrams are updated by hand; the merge checklist is what keeps them current.
- **A long `CLAUDE.md` costs context in every session.** Record what cannot be learned from the code, and link to `docs/` for the rest.
