---
name: Issue of the backlog
about: Work with a reason tied to a step of the happy path or to a gap, sized to fit in four hours
title: ''
labels: ''
assignees: ''
---

## Approach

<!-- Keep ONE line and delete the other two. To classify: does it change behaviour a user or API client
     perceives, with more than one case? BDD + TDD. Otherwise, does it write code with logic? TDD.
     Otherwise: Verification. Add the matching label: bdd+tdd, tdd or verification. -->

**BDD + TDD.** Behaviour changes here. Planning starts with Given/When/Then scenarios, then the test list.
**TDD.** Code with logic and no business scenario. Planning starts with the test list.
**Verification · (name the practice).** No business scenario: the deliverable is a document, a decision, a pipeline or a cloud resource. Planning starts with a verification list.

## Behaviour (BDD)

<!-- Only for BDD + TDD. Delete this section when there is no business scenario (ADR, docs, infrastructure).
     One scenario at least per acceptance criterion: the normal case, the boundaries, the errors. -->

**Scenario: (name)**
- Given
- When
- Then

## Test plan (TDD)

<!-- For BDD + TDD and TDD. Delete for Verification. The tests to write, their level (unit, integration,
     API, end to end) and their order. -->

## Why

<!-- The step of the happy path or the gap, and the requirement or risk by its identifier (FR-, NFR-, RK-). -->

## What to do

-

## Out of scope

-

## Acceptance criteria

- [ ]

## Depends on

- #
