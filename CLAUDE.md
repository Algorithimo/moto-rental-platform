# Working rules for this repository

These rules apply to anyone, human or AI assistant, planning or implementing work here. They take precedence over personal defaults.

## Issue planning starts with BDD and TDD

Every issue plan begins with these two sections, in this order, before any solution design or code:

1. **Behaviour (BDD)**: scenarios in Given/When/Then, in business language, covering the normal case, the boundaries and the errors. Each acceptance criterion of the issue needs at least one scenario.
2. **Test plan (TDD)**: the list of tests to be written, one per scenario or rule, with its level (unit, integration, end to end) and the order. During implementation, one at a time: red, green, refactor.

Rules:

- Test public behaviour, not implementation details.
- Database, broker, clock and external services sit behind interfaces in unit tests.
- For a defect, first write the test that reproduces it, then fix it.
- An issue with no system behaviour (ADR, documentation, infrastructure) states "no business scenario" and says how it will be verified (command, expected output, URL). Do not invent a scenario.
- No production code without a test that asked for it.
- Scenarios are written as text in the issue and become tests named after the scenario. Adopting a Gherkin runner would be a separate decision recorded in an ADR.

The two sections are written into the issue when it is picked up for planning, not in advance.
