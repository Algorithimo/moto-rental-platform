# Scope: the complete method next to the reduced one

Status on 2026-12-22: accepted under the owner's standing instruction; confirmed by the owner with the go of the LCO gate on 2026-12-22 ([milestones.md](milestones.md)).

This project follows the method of the reference software factory: OpenUP in 40 steps and four phases (Conception, Elaboration, Construction, Transition), with two processes in parallel, development and test, that exchange artifacts. Each artifact is created by one role and approved or rejected by the client before the next one starts, and each phase ends in a gate decided by the client.

Here the client is the repository owner, one assistant plays every other role, and the product is a portfolio project. So the method is applied in a reduced form: every step, its order, its derivation and its approval are kept; the volume is cut.

## Two deviations, stated plainly

1. **The code and the backlog came first.** The API was written in 2025 and a backlog of issues was approved on 2026-12-19, before the method was adopted on 2026-12-22. Conception is therefore written from the code as diagnosed ([diagnosis.md](diagnosis.md)) and from the processes as they run today ([process.md](process.md)), not from a blank request. Where an artifact contradicts the backlog, the difference is shown to the owner; the backlog is not silently rewritten.
2. **Part of Construction happens before the end of Elaboration.** Milestones 0 and 1 (tests, pipeline, the API live in the cloud) are built before the LCA gate, because the walking skeleton comes first: the first public URL is worth more to this project than a complete design. The Elaboration artifacts are written at the start of Milestone 2, before the screens, which is the part of the product that does not exist yet.

## Artifact by artifact

"Steps" are the numbers of the method. Odd and even pairs are "create or adjust" and "approve or reject". "Track" is the process the artifact belongs to.

| Phase | Steps | Artifact | Track | Complete form | Reduced form here | State on 2026-12-22 | Issue |
|---|---|---|---|---|---|---|---|
| Conception | 1 | Request | Dev | The request of the client | The goal and its six steps | Exists: [roadmap.md](roadmap.md), "Goal" | – |
| Conception | 2–3 | Business process model | Dev | Context, actors, value chain, macro-processes, business rules, gaps | Actors, numbered business rules and the processes in BPMN | Partial: [process.md](process.md) draws four processes as they are, with ten divergences; actors and rules are missing | #77 |
| Conception | 4–5 | Business use cases | Dev | Use cases in packages, each a full card, with traceability to the process model | One short card per use case: actor, goal, main flow, exceptions, rules | Missing | #78 |
| Conception | 6 | Use case points | Dev | Actor and use case weights, technical and environmental factors, effort scenarios | The same tables, one scenario, compared with the hours of the backlog | Missing | #79 |
| Conception | 7–8 | Technical and commercial proposal | Dev | Scope by delivery, sizing, investment and conditions | **Not applicable**: there is no external client and nothing is sold | Recorded here | – |
| Conception | 9–10 | Requirements specification | Dev | Functional, non-functional and data requirements, with traceability | The same three lists, one line each, traced to use cases and to issues | Missing: requirements are spread over the issues | #80 |
| Conception | 11–12 | Risk analysis | Test | Risks by category with probability, impact, exposure and mitigation | One table, each risk tied to a requirement and to a mitigation | Missing | #81 |
| Conception | 13–14 | Test plan | Test | Kinds of test, planned cases, entry and exit criteria per delivery | One page: pyramid, non-functional checks, cases per requirement by risk, quality gate | Missing: rules are in [CLAUDE.md](../CLAUDE.md) and issues #5 to #8 | #82 |
| Conception | 15 | Gate: start of Elaboration (LCO) | Gate | Go or no-go by the client | Go or no-go by the owner | Go on 2026-12-22: [milestones.md](milestones.md) | – |
| Elaboration | 16–17 | Software architecture | Dev | Components, decisions with the discarded alternatives, key flows, security, deployment | One overview page that links the decision records | Partial: decisions are planned one by one (#2, #12, #26, #44, #58, #66); no overview | #84 |
| Elaboration | 18–19 | System use cases | Dev | Use cases with flows, contracts, rules applied and traceability | Main flow, alternatives, exceptions and endpoint; detailed first for what the screens need | Missing | #85 |
| Elaboration | 20–21 | Functional test cases | Test | Cases with steps, concrete data and expected results | One Given/When/Then case per flow, with concrete data | Missing | #86 |
| Elaboration | 22–23 | User interfaces (executable prototype) | Dev | Every screen and state, executable without a backend | Administrator and driver screens in static HTML with fake data | Missing | #87 |
| Elaboration | 24–25 | UI test cases | Test | Cases per screen and state, derived from the prototype | One case per screen and state | Missing on 2026-12-22; written on 2026-12-29: [ui-test-cases.md](ui-test-cases.md) | #88 |
| Elaboration | 26 | Gate: start of Construction (LCA) | Gate | Go or no-go by the client | Go or no-go by the owner, at the start of Milestone 2 | Go, given on 2026-12-30: [milestones.md](milestones.md) | – |
| Construction | 27–28 | Collaborations specification | Dev | Structure and behaviour of the solution | Modules, ports and a sequence diagram per collaboration that crosses components | Missing on 2026-12-22; written on 2026-12-30 and approved by the owner on the same day: [collaborations.md](collaborations.md) | #89 |
| Construction | 29 | Coding | Dev | Everything contracted | The issues of the backlog, one pull request each, with `plan.md` as the execution plan | Backlog ready; no issue of code started | Milestones 0 to 2 |
| Construction | 30 | Test execution | Test | Execution of the planned cases, with reports | The whole suite on every pull request | Rule exists in [CLAUDE.md](../CLAUDE.md); no suite yet | #5 to #9 |
| Construction | 31–32 | Test evaluation and risk mitigation | Test | Evaluation by the test lead; risks re-rated | At the end of each GitHub milestone: results per requirement and the risk register re-rated; a defect updates the register in its pull request | Rule exists in [CLAUDE.md](../CLAUDE.md) | – |
| Construction | 33 | Gate: start of Transition (IOC) | Gate | Go or no-go by the client; released only with every case green | Go or no-go by the owner at the end of Milestone 2, with the whole suite green | Pending | – |
| Transition | 34–35 | CI/CD | Dev | Pipeline approved by the architect | Pipeline of tests and of deploy, built early because of deviation 2 | Planned | #9, #17 |
| Transition | 36 | Beta release | Dev | Beta in the client's hands | The public URL with the whole happy path | Planned | #16, #38, #308 |
| Transition | 37 | Acceptance | Dev | Acceptance by the client | The owner walks the demo and accepts or sends back | Planned | #49 |
| Transition | 38 | Release | Dev | Release | README rewritten around what is live | Planned | #50 |
| Transition | 39 | Memorial | Dev | What was done and learned | `result.md` of each issue, plus one closing page | Folder rule exists; the closing page has no issue yet and is proposed at the IOC gate | – |
| Transition | 40 | Next cycle | Dev | Next request of the client | Not planned | – | – |

## GitHub milestones and phases of the method

The backlog is organised in GitHub milestones that were defined before the method. They are kept; this is how they relate.

| GitHub milestone | Phase of the method | Gate inside it |
|---|---|---|
| Milestone 0: Reliable base | Conception (#76 to #83), then early Construction (tests, pipeline, image) | LCO, after #82 |
| Milestone 1: Cloud | Construction of the back end and the CI/CD of Transition, brought forward | – |
| Milestone 2: Full stack and differentiators | Elaboration (#84 to #88) at its start, then Construction | LCA, after #88; IOC at its end |
| Milestone 3: Infrastructure as code | Transition | – |
| Milestone 5: Migration to Azure (before Milestone 4) | Transition: the cloud part of what was built locally, for the beta release | – |
| Milestone 4: Wrap-up | Transition: acceptance, release, memorial | – |

## What the reduced version keeps and what it gives up

| Kept | Given up |
|---|---|
| Every step and its order within each track | Volume: short cards instead of full pages |
| Two tracks: each development artifact has its test artifact | A separate role per artifact: one assistant writes, the owner decides |
| A go or no-go at each gate | An approval of each artifact one by one (owner's standing instruction of 2026-12-22); artifacts are confirmed together at the gate |
| Traceability: every artifact ends with a table that links it to the previous one | Matrices across three artifacts; one table per artifact |
| Counts checked by a script before being shown (#83) | Generated documents (only the roadmap diagram and the process drawings are generated) |
| An executable prototype approved running before the screens are coded | Personas and a visual identity |
| Testing ordered by risk, and a defect compared with the risks foreseen | A separate test team |
| | The commercial proposal |
| | "Nothing is coded before its artifact exists", for Milestones 0 and 1 (deviation 2) |

## Format and language

Artifacts are Markdown pages in English under `docs/`, because the repository is public, written in English, and GitHub renders Markdown and its diagrams. Identifiers carry a prefix per kind so one artifact can point to another: `P` process, `BR-` business rule, `UC-` business use case, `FR-`, `NFR-` and `DR-` requirements, `RK-` risk, `SUC-` system use case, `FT-` and `UT-` test cases, `COL-` collaboration.
