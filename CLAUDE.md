# Working rules for this repository

These rules apply to anyone, human or AI assistant, planning or implementing work here. They take precedence over personal defaults.

## Issue planning follows the approach of the issue

Every issue carries an approach label and an **Approach** section at the top of its body. Planning starts by reading it and opens only the sections that apply. The issue itself is the specification (why, scope, out of scope, acceptance criteria).

| Label | When | Planning starts with |
|---|---|---|
| `bdd+tdd` | The issue changes behaviour a user or API client perceives, with more than one case | **Behaviour (BDD)**: Given/When/Then scenarios for the normal case, boundaries and errors, at least one per acceptance criterion. Then **Test plan (TDD)**. |
| `tdd` | Code with logic but no business scenario (adapter, startup configuration, route guard) | **Test plan (TDD)**: the tests to write, their level (unit, integration, end to end) and order. |
| `verification` | The deliverable is a document, decision, pipeline or cloud resource | A verification list: command, expected output or URL, using the practice named in the issue. |

Practices for `verification` issues: architecture decision record (decisions), characterization or golden master (changes where no tests exist yet), infrastructure testing pyramid (cloud resources), smoke test (pipelines and containers), documentation by reader need (docs).

To classify a new issue, ask in order: does it change perceived behaviour with several cases? Then `bdd+tdd`. Otherwise, does it write code with logic? Then `tdd`. Otherwise `verification`.

## Rules

- Do not write scenarios or unit tests for an issue that does not need them, and do not invent a scenario to satisfy a template.
- If BDD or TDD is requested for an issue whose approach does not call for it, say so and explain why before doing anything else; proceed only if the owner still wants it.
- When implementing with TDD: one test at a time, red, green, refactor. Test public behaviour, not implementation details. Database, broker, clock and external services sit behind interfaces in unit tests.
- For a defect, first write the test that reproduces it, then fix it.
- No production code without a test that asked for it.
- Scenarios are written as text in the issue and become tests named after the scenario. Adopting a Gherkin runner would be a separate decision recorded in an ADR.

## Context before a decision

Before any decision (a practice, a library, a design, a change of scope), show the repository owner: how it is today, how it would be after, the options and the cost of each. Then wait for the choice. Architecture decisions are recorded in an ADR.

## Defects

- First write the test that reproduces the defect.
- Find the commit that introduced it with `git bisect`, using that test as the check, and read `git blame` and the commit message to understand why the code is the way it is. Prove the root cause with this evidence before fixing.
- This only works with small commits on a build that always passes: one commit per red, green, refactor cycle, never a commit that breaks the build.

## Working in a loop

The loop runs across the issues of one milestone, in dependency order, and stops at the points listed below.

One turn, for each issue:

1. Take the next open issue of the milestone whose dependencies are closed and create its folder (see "Issue folder").
2. Plan by the approach of the issue and record the plan in `plan.md`. The plan does not wait for approval; this includes the approval steps of the `bdd-tdd` skill, which become records in `plan.md`.
3. Implement, open the pull request, check the finish line. If it fails, fix and repeat.
4. When the finish line is met, write `result.md`, merge the pull request, update `main`, delete the branch and go to the next issue.

The finish line is outside the code and is verified, not declared: acceptance criteria met and CI green on the pull request; from #16 on, also the behaviour answering at the public URL. Before CI exists (#9), the check is the local command, with its output saved in the issue folder.

### Standing authorization

The repository owner authorizes, inside the loop and without asking: commit on the issue branch, push, open the pull request and merge it into `main` once the finish line is met. Commits are never made directly on `main`.

### Where the loop stops

| Stop | What is shown to the owner |
|---|---|
| Start of a milestone | Its issues, the practice named in each, the alternatives and trade-offs. The owner chooses; the loop starts after the answer. |
| First time a practice is used in the project | After finishing that issue: how the practice worked, with the issue folder as material. Later issues with the same practice do not stop. |
| End of a milestone | Review of what was delivered, issue by issue. |
| Creating or changing any Azure resource | What will be created and what it costs. |
| Changing the scope of an issue, or creating an issue | The reason and the proposal. |
| A brake | What was tried. Brakes: the same failure three times in a row, or an acceptance criterion that turns out not to be verifiable. |

Browser and computer use are only for checking the application (local or public URL, demo users). Cloud portals, real credentials and payment screens stay with the owner.

## Issue folder

Every issue gets a folder when work on it starts, committed in the same pull request as the work:

```
docs/issues/NNN-short-name/     NNN is the issue number with three digits
  plan.md      practice chosen and why, then scenarios, test plan or verification list
  evidence/    command outputs, screenshots, whatever proves the acceptance criteria
  result.md    what was done, what changed from the plan, what was learned
```

The folder is the place to review the issue later. No secrets or personal data go into it.

## Learning is a goal

Learning the practices is a goal of this project. At the start of each milestone, assess for every issue whether another practice fits better than the one named, show the options and trade-offs to the repository owner, and wait for the choice. The note "Before starting" in each issue is answered at that moment, for the whole milestone. The first use of each practice ends with a stop to review it (see "Where the loop stops").
