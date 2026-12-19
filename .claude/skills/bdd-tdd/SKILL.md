---
name: bdd-tdd
description: Plan an issue of this repository with BDD and TDD. Use when the user types /bdd-tdd with an issue number, or asks to plan an issue with scenarios and tests. Triage comes first, and the skill says so, with the reason, when BDD or both are not needed.
---

# BDD and TDD planning for an issue

Argument: an issue number of this repository. Answer the user in the language they write in; what goes into the issue is written in English.

## Step 1: triage (always, before anything else)

Read the issue with `gh issue view <n> -R Algorithimo/moto-rental-platform --json title,body,labels` and look at its approach label and its Approach section.

- `verification`: stop. Tell the user this skill is not needed for this issue and why (the deliverable is a document, decision, pipeline or cloud resource, so there is no behaviour to describe and no logic to unit test). Name the practice the issue asks for instead. Continue only if the user still wants scenarios or tests after reading that.
- `tdd`: tell the user that BDD is being skipped and why (code with logic but no business scenario), then go to step 3.
- `bdd+tdd`: go to step 2.
- No approach label: classify with the three questions in CLAUDE.md, show the classification and the reason, and wait for the user to confirm.

If the label looks wrong for what the issue actually asks, say so and let the user decide; do not silently follow either.

## Step 2: behaviour (BDD), only for `bdd+tdd`

- Read the code the issue touches before writing anything.
- Write Given/When/Then scenarios in business language: the normal case, the boundaries and the errors. Each acceptance criterion gets at least one scenario.
- Use concrete examples (real values, dates, amounts) instead of abstract wording.
- Show the scenarios to the user and wait for approval before step 3.

## Step 3: test plan (TDD)

- List the tests to write: one per scenario or rule, each with its level (unit, integration, end to end) and the order to write them in, simplest first.
- Name each test after the behaviour it proves.
- Say what sits behind an interface or runs in a container (database, broker, clock, external services).
- Show the list to the user and wait for approval.

## Step 4: learning note

Before any code, give a short note: the practice being used, one or two alternatives that were considered for this issue, and why they were not chosen. Wait for the user to accept or pick another.

## Step 5: record and hand over

- With the user's approval, add the approved sections to the issue body, right after Approach: `## Behaviour (BDD)` when step 2 ran, and `## Test plan (TDD)`.
- Implementation is not done by this skill. Invoke `superpowers:test-driven-development` and follow it, taking the test plan as the list of tests: one at a time, red, green, refactor.

## Do not

- Do not invent a scenario to fill a section.
- Do not write production code inside this skill.
- Do not skip the triage message, even when the answer is obvious.
