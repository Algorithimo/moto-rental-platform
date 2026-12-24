# Progress: close the open issues of Milestone 1 in the order set by the architecture review

Mode: recommended (asked by the owner on 2026-12-24) &nbsp; Baseline: 196 unit and 74 integration tests on `main` at 61412bf &nbsp; Proof of the goal: every issue below closed by a merged pull request with CI green, its criteria proven in `docs/issues/NNN-*/evidence/`, and the behaviour verified at the public URL.

The plan is the order of work in [roadmap.md](roadmap.md) (timeline entry of 2026-12-24); each issue is its own specification, with `plan.md` and `result.md` in its folder. This page is where a session resumes from. Roles: the orchestrator plans, integrates and records; a coding agent builds one issue in its own worktree with the test first; a reviewing agent approves or rejects with proof.

## Tasks

| Id | Issue | State | Tests | Open points |
|---|---|---|---|---|
| T1 | #158 name of the licence photo made by the server | done | +20 unit, +1 integration | none |
| T2 | #159 CORS with no origin by default | done | +3 unit, +3 integration | none |
| T3 | #160 retry only what can pass, one id for an event | in review | | |
| T4 | #161 limits of rate and size | being built | | PA-1, PA-2 |
| T5 | #162 identity of its own for the migration job | planned; stops before Azure | | |
| T6 | #163 results carry the kind of error | planned | | |
| T7 | #132 one shape of error | planned (after T6) | | |
| T8 | #164 rules back in the domain | planned (after T3) | | |
| T9 | #24 licence photo in Blob Storage | planned; stops before Azure | | |
| T10 | #23 Service Bus | planned; stops before Azure | | |
| T11 | #56 transactional outbox | planned | | |
| T12 | #165 the worker under the architecture tests | planned | | |
| T13 | #166 alerts of the API and of the deploy | planned; stops before Azure | | |
| T14 | #57 licence photo required to rent | planned | | |
| T15 | #73 idempotency key | planned | | |
| T16 | #138 response time against 100 ms | planned | | |
| T17 | #133 the API described in its OpenAPI document | planned | | |
| T18 | #25 README of phase 1 | planned | | |

## T1 - #158

Entered: pull request #168 (merge d68143a). Review: by the orchestrator (whole suite, a deliberate break that failed 8 tests, characterization with the one intended difference); verified at the public URL (`issues/158-photo-name/evidence/04-public-url.txt`).
Learned: the scenario of the characterization uploads a photo, so a change in the upload shows there. After the machine shut down, `bin/` and a git index were corrupt (recorded in the known hurdles).
Changed in the plan: nothing.
Open points: none.

## T2 - #159

Entered: pull request #169 (merge 61412bf). Review: by the orchestrator (whole suite, characterization identical); verified at the public URL (`issues/159-cors/evidence/04-public-url.txt`).
Learned: nothing that changes the next tasks.
Changed in the plan: nothing.
Open points: none.

## T4 - #161

### PA-1 - The numbers of the limits
State: OPEN
Chosen: 100 requests a minute for each client address, 64 KB for a JSON body, 5 MB for a photo, because the issue asks the owner for the numbers and the instruction was to follow the recommended option; all three are settings.
Other options: lower numbers (a photo of 2 MB refuses pictures taken by a phone); higher numbers (cost of the database disk).
Where: `appsettings.json` (`RateLimit`, `RequestLimits`), `docs/issues/161-limits/plan.md`.
If changed: one setting each; no task depends on the values.

### PA-2 - How the address of the client is read
State: OPEN
Chosen: the rightmost entry of `X-Forwarded-For`, the one the ingress of the platform appends, because it needs no change of infrastructure.
Other options: the forwarded-headers middleware turned on by an environment variable (a change in `infra/api.json`); the address of the connection (every client would share the address of the ingress).
Where: the Api project, the rate limiter.
If changed: the function that reads the address and its tests.
