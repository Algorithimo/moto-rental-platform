# Plan: who confirms a return (#303)

Approach: verification

The issue is the specification: [#303](https://github.com/Algorithimo/moto-rental-platform/issues/303). This skill's scenarios and unit tests are not needed: the deliverable is a decision, and no code changes.

## Practice

Decision record. The owner is shown how a return works today and the options with their costs, chooses, and the choice is written in [milestones](../../milestones.md) with what was not chosen and why. Every page that says the question is open then says the answer.

## Alternatives considered

- **BDD and TDD:** there is no behaviour to add while the rule of today is a possible answer. A changed rule would be an issue of its own, `bdd+tdd`.
- **A record in `docs/adr/`:** no component, boundary or technology is chosen; it is a business rule, and those are decisions of `milestones.md`, as D136.

## Verification list

| # | What is verified | Command or proof | Expected |
|---|---|---|---|
| V1 | The owner chose with the options and their costs in front of him | `evidence/01-owner-decision.md` | The question, the three options with costs, the answer and its date |
| V2 | The decision says its reason and what happens to D136 and D47 | `docs/milestones.md`, D245 | Both named |
| V3 | RK-32 and TM-14 say the limit is accepted | `docs/risk-analysis.md`, `docs/threat-model.md` | Accepted, with the date; TM-14 names D245 |
| V4 | No living page says the question is still open | `git grep -n "decided in #303"` outside the folders of the other issues | No line |
| V5 | What the pages now say a return charges is what the tests prove | `ReturnDateFloorTests` and `RentalFlowTests` of the integration suite, read; the run of the pipeline on the pull request | Each amount of FT-090 is in a test |
| V6 | The pages agree with each other | The checkers of `docs/tools/`, of the references and of the pages touched | 0 problems |
