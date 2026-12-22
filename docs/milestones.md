# Milestones of the method

Each phase of the method ends in a gate decided by the repository owner: go, or no-go with what must change. This page records each decision and what it was based on. Nothing is written here before it happens.

How the phases relate to the GitHub milestones is in [scope.md](scope.md).

## Standing instruction

On 2026-12-22 the owner told the assistant to proceed with the recommended option of each artifact without waiting for an approval of each one. Artifacts written under it are marked "accepted under instruction" and are confirmed or rejected together at the gate of their phase. The decisions taken inside them are listed below as they are taken.

## LCO: end of Conception

Decision: **pending**.

| Artifact | Version | State |
|---|---|---|
| [Scope of the method](scope.md) | 1.0 | Accepted under instruction on 2026-12-22 |
| [Business process model](process.md) | 1.0 | Accepted under instruction on 2026-12-22: 4 actors, 4 processes, 22 business rules, 10 divergences |
| [Business use cases](business-use-cases.md) | 1.0 | Accepted under instruction on 2026-12-22: 15 use cases (5 exist, 5 partial, 5 planned), 40 steps, 26 exceptions |
| [Use case points](use-case-points.md) | 1.0 | Accepted under instruction on 2026-12-22: 128.6 points, an estimate (UAW 11, UUCW 130, TCF 0.96, ECF 0.95) |
| [Requirements specification](requirements-specification.md) | 1.0 | Accepted under instruction on 2026-12-22: 34 functional (11 met, 6 partial, 17 planned), 15 non-functional, 5 data |
| [Risk analysis](risk-analysis.md) | 1.0 | Accepted under instruction on 2026-12-22: 26 risks (16 high, 9 medium, 1 low) |
| [Test plan](test-plan.md) | 1.0 | Accepted under instruction on 2026-12-22: 4 levels, 4 non-functional kinds, tests planned for the 16 high risks, the quality gate |
| Technical and commercial proposal | – | Not applicable: no external client (decision D2) |

## LCA: end of Elaboration

Decision: **pending**. No artifact yet.

## IOC: end of Construction

Decision: **pending**.

## Decisions taken under the standing instruction

To be confirmed by the owner at the next gate.

| # | Artifact | Decision | Why |
|---|---|---|---|
| D1 | Scope | The Elaboration artifacts are written at the start of Milestone 2, and Milestones 0 and 1 are built before the LCA gate | The walking skeleton comes first; the screens are the part of the product that does not exist yet |
| D2 | Scope | The technical and commercial proposal (steps 7 and 8) is not applicable | There is no external client and nothing is sold |
| D3 | Scope | The memorial (step 39) is the `result.md` of each issue plus one closing page, proposed at the IOC gate | A closing page before the work is done would be invented |
| D4 | Working rules | The first use of a practice no longer stops the loop; its review is written in `result.md` and shown at the next stop | Owner's instruction of 2026-12-22 to stop only at gates and at the prototype |
| D5 | Process model | Rules that the code does not apply are listed as rules and marked "Not applied" (BR-16, BR-18, BR-22) | The goal needs them and an issue delivers each one |
| D6 | Business use cases | Use cases the code does not have yet are included and marked "Planned" (UC-05, UC-08, UC-12, UC-13, UC-14) | The goal needs them; they trace to a step of the goal |
| D7 | Business use cases | Storing a notification is its own use case with the consumer as actor (UC-15) | Nobody asks for it; it is a consequence of UC-01 |
| D8 | Business use cases | Cancelling a rental is not a use case | No rule or step of the goal asks for it |
| D9 | Use case points | The notification consumer is not counted as an actor | It is part of the system being sized |
| D10 | Use case points | A transaction is a step of the main flow or an exception of the business use case | The system use cases do not exist yet; the count is redone if they change a weight |
| D11 | Use case points | No productivity figure is claimed until an issue of code has a real time | A ratio of an estimate to an upper bound would be an invented result |
| D12 | Requirements | The identifier of a motorcycle is not required to be unique | No rule, use case or step of the goal asks for it |
| D13 | Requirements | The screens are two functional requirements (administrator, driver), not one per screen | The prototype (#87) details them |
| D14 | Requirements | Following a request is a functional requirement of the operator; instrumenting has no separate requirement | It would say the same thing twice |
| D15 | Risk analysis | Two factors, probability and impact from 1 to 3; no detection factor | There is no data to rate detection |
| D16 | Risk analysis | Sixteen of 26 risks are rated high and the scale was kept | Most are true of the code today |
| D17 | Test plan | Before the pipeline exists, the quality gate is the local test command with its output saved | #9 comes after the first tests |
| D18 | Test plan | A failing test is never switched off to pass a gate | A gate that can be bypassed is not a gate |
| D19 | Test plan | The test library of each level is chosen in the first issue that needs it | Context before a decision: the options are shown to the owner there |
