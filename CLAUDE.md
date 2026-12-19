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

The loop runs inside one issue, never across issues.

1. Take the next open issue whose dependencies are closed. The owner chooses the practice (see "Learning is a goal").
2. Plan by the approach of the issue, implement, open the pull request.
3. Check the finish line. If it fails, fix and repeat. If it passes, stop and show the result.

The finish line is outside the code and is verified, not declared: acceptance criteria met and CI green on the pull request; from #16 on, also the behaviour answering at the public URL. Before CI exists (#9), the check is the local command and its output.

| Allowed without asking, inside the loop | Stop and ask the owner |
|---|---|
| Read, run tests, commit on the issue branch | Choosing the practice of the issue |
| Push the branch and open the pull request | Merge into `main` |
| Open the application (local or public URL) in a browser with demo users | Creating or changing any Azure resource |
| Fix a CI failure | Changing the scope of the issue or creating an issue |

Browser and computer use are only for checking the application. Cloud portals, real credentials and payment screens stay with the owner.

Stop and report what was tried when: the same failure happens three times in a row, the issue passes 4 hours, or an acceptance criterion turns out not to be verifiable.

## Learning is a goal

Before starting an issue, assess whether another practice fits it better than the one named, show the options and trade-offs to the repository owner, and wait for the choice.
