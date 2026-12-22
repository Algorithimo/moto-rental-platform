# 0001. Evolve the challenge API into a published full-stack product, along one happy path

- Status: accepted
- Date: 2026-12-22
- Decided by: the repository owner (plan approved on 2026-12-19; method adopted on 2026-12-22)
- Issue: #2

## Context and problem

The repository holds a motorcycle rental API written in 2025 for a back-end coding challenge. It runs on one machine with Docker Compose, has no tests and is not published ([diagnosis](../diagnosis.md)). As a portfolio it shows a back end and nothing of what surrounds one: cloud, pipeline, authentication, a front end, observability. What should be done with it, and where does the work stop?

## Decision drivers

- A reader of the portfolio should be able to use the product through a link, not read about it.
- Everything stated must be real: no claim without code, no invented usage number.
- Cost is a requirement: a budget alert, scale to zero where the service offers it, one command that removes everything ([NFR-02](../requirements-specification.md)).
- No secret in the repository; the pipeline reaches the cloud by federated identity (NFR-03).
- The work is done by one person in small issues, and learning the practices is itself a goal.

## Options considered

1. Leave the repository as it was delivered.
2. Evolve it, along one happy path, until that path runs through a public link.
3. Start a new product from nothing.

## Decision

Chosen: **option 2**. The plan ends when anyone can walk the six steps of the happy path in [roadmap.md](../roadmap.md) through a public link: the administrator signs in and registers a motorcycle; the registration produces a notification; a driver signs up and sends the licence photo; the driver rents; the driver returns and the amount is calculated; the operator follows that rental in a monitoring panel.

Rules that come with the decision:

- **The scenario is fiction; what is built is real.** The administrator, the drivers and the rentals are invented to justify the backlog. The payment provider is simulated. The code, the tests, the pipeline and the published environment are real.
- **Walking skeleton first.** The API goes online with the minimum before anything is completed, and every later issue ships to that environment.
- **Every issue has a reason** tied to a step of the happy path or to a gap, and fits in four hours.
- **The method** is a reduced OpenUP roadmap ([scope.md](../scope.md)): artifacts derived one from another, a test process beside the development one, and a gate at the end of each phase.

### Consequences

- Good: the existing code and its history are kept and shown improving, which is closer to real work than a new project.
- Good: one path through the product gives every issue a reason and gives the plan an end.
- Bad: the starting point has defects and claims that must be corrected in public first (the diagnosis lists them).
- Bad: between the first public URL and the issues of authentication and file storage the published API is open to anyone; accepted by the owner at the LCO gate ([milestones.md](../milestones.md)).
- What it costs: the backlog adds up to at most 189 hours on 2026-12-22 (upper bounds of the issue sizes, not a forecast). The cloud cost is decided in ADR-0002 (#12), not here.

## Pros and cons of the options

### 1. Leave it as delivered

- Good: no effort.
- Bad: shows none of the skills around a back end, and its README claims more than the code does.

### 2. Evolve it along one happy path

- Good and bad: as above.

### 3. Start a new product

- Good: no inherited defects.
- Bad: throws away working rules and history, and has nothing to show until much later.

## Sources

- [diagnosis.md](../diagnosis.md), [roadmap.md](../roadmap.md), [scope.md](../scope.md) and [requirements-specification.md](../requirements-specification.md) of this repository.
