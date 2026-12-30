# Plan of #281: the pages say what the code does

Issue: #281. Milestone: 1.

Approach: verification

## Practice

Documentation by reader need: each page is asked who reads it and when, and is then corrected as one of two kinds.

| Kind | Pages | What a false statement gets |
|---|---|---|
| Describes today | `README.md`, `CLAUDE.md`, the guides, the guide of the API, `process.md`, `business-use-cases.md`, `requirements-specification.md`, `test-plan.md`, `risk-analysis.md` (register), `architecture-target.md`, `architecture-review.md`, `roadmap.md`, `readme-claude-setup.md`, `adr/README.md` | The text is corrected |
| Records a moment | `diagnosis.md`, `use-case-points.md`, `scope.md`, `outbox-baseline.md`, reviews of `milestones.md`, accepted ADRs | The text stays; its date is made plain at the start, or a dated note is added |

The guide of the API is for who calls the API for the first time and wants a path that works. The list of fields, limits and statuses is for who looks one thing up, and the document of the API (Swagger) already serves that from the code.

### Rules of the work

- No change to code, to `.github/`, to the folders of closed issues or to the accepted text of an ADR. No new document (the folder of this issue apart).
- Line numbers below are of the start of this branch. Find the sentence before editing: an earlier edit moves the lines.
- A statement is corrected from the code, never from another page. A "check" in the list is read before the edit; if the page is right, the item becomes "dismissed" with its reason in `result.md`.
- The pages do not say that Milestone 1 is approved, nor that Milestone 2 started.

## Alternatives considered

| Question | Options | Chosen, and why |
|---|---|---|
| Rule of the accepted ADRs (PA-46) | (a) a dated section at the end is allowed; (b) every change is a new record | (a), as already settled. (b) would ask for four new records that decide nothing. Recorded as D170 |
| State of UC-05 and UC-08 (endpoints exist, no screen) | (a) Exists, with the issue of the screen beside it: 10, 2, 3; (b) Partial: 8, 4, 3 | (a). The page names no screen, UC-01 and UC-02 already count as Exists without one, and FR-09, FR-15 and FR-16 are Met. Recorded as D171, for the owner to confirm |
| Guide of the API | (a) correct every example where it is; (b) keep the paths, each request complete and with its answer, and leave lists of errors to the document; (c) delete the guide | (b). Most error examples are one line per field, which the document and the README give from the code. (c) loses the walk through, which the document does not have. Recorded as D172 |
| How the guide is compared | (a) by eye; (b) a script with its own copy of the requests; (c) a script that reads requests and answers from the guide itself | (c). In (b) the copy can be right while the guide is wrong |
| Where it runs | (a) the development stack; (b) `run.sh` of #277; (c) a script of this issue in the same way | (c). (a) is forbidden. (b) has the scenario fixed inside and is in the folder of a closed issue; it is read as the model and not changed |
| Records | (a) rewrite with today's numbers; (b) date them | (b): a rewritten estimate is no longer an estimate |

## False statements

"Corrected" is what the coder does. `src` is `MotorcycleRental/src`.

### README.md

| # | Statement | Fact, and where | Outcome |
|---|---|---|---|
| R1 | :5 the diagnosis is what the code does today | It is a record of 2026-12-22 (`docs/diagnosis.md:5`) | Corrected: point to `docs/process.md`; the diagnosis as the record |
| R2 | :11, :26 what Compose starts, without the worker | Services `api` and `worker` are both built and started (`MotorcycleRental/docker-compose.yml:58`, `:84`) | Corrected |
| R3 | :67 "como rodará na nuvem" | The API is published since #16 | Corrected: present tense, without the address |
| R4 | :184 the simulation takes any date from the start on | A date whose amount passes the largest one is refused with 400 (`src/MotorcycleRental.Application/Services/RentalService.cs:156-159`) | Corrected |
| R5 | :172, :326 say nothing of small letters | A plate in small letters or with spaces around it is accepted and kept in capitals (#275; `src/MotorcycleRental.Domain/ValueObjects/Plate.cs:23`) | Corrected: say what the code does (D155 is still to be confirmed) |
| R6 | :349 the guide was not checked against the code | Checked by this issue | Corrected last, after V2 passes |
| R7 | :28-42 the tree leaves out `tests/`, `init-env.sh`, `check-ports.sh` and folders beside them | They exist in `MotorcycleRental/` | Corrected: add what a reader runs; the tree says it is not complete |
| R8 | :355 tables that are not in the diagram | Check against the `DbSet`s of the context | Check, then correct or dismiss |
| R9 | :135 the smoke test asks `/health` and also `/health/ready` | Both are asked, and Swagger (`infra/smoke-test-api.sh:54-57`) | Dismissed: both true |
| R10 | :293-295 sentences of the refusal | `src/MotorcycleRental.Api/Errors/AcceptedFormat.cs:10-11` | Dismissed: the same words |
| R11 | :13 "35 requisições" | Dated 2026-12-22 | Dismissed: a record |

### CLAUDE.md

| # | Statement | Fact, and where | Outcome |
|---|---|---|---|
| C1 | "State on 2026-12-22, from the diagnosis" | The paragraph tells #22 and #56, later than that | Corrected: date 2026-12-29; the diagnosis named as where it started |
| C2 | "500 for the rest" in the pattern of `ExpectedRefusal` | `BadHttpRequestException` keeps its own status (`src/MotorcycleRental.Api/Errors/ErrorAnswer.cs:51`) | Corrected in the commit of the observations |
| C3 | A pull request has two checks | Six are required (`.github/rulesets/main.json:34-39`) | Corrected, with a new date |
| C4 | 159 references | Changes with this branch | Corrected with the number of the last run |
| C5 | 598 and 540 tests | Result of #280 | Dismissed: right |

### Pages of docs/

| # | Page and statement | Fact, and where | Outcome |
|---|---|---|---|
| D1 | Headers of `process`, `business-use-cases`, `use-case-points`, `requirements-specification`, `risk-analysis`, `test-plan`, `scope`: "to be confirmed at the LCO gate" | The gate was "go" on 2026-12-22 (`docs/milestones.md`, LCO) | Corrected: confirmed on that date |
| D2 | `test-plan.md:66` the simulation takes any date | As R4 | Corrected |
| D3 | `test-plan.md`, column of the exposure: RK-06 and RK-07 show 3 | They entered at 6 (`docs/risk-analysis.md`); other rows show the value of entry | Corrected: column "Exposure when it entered", 6 in both |
| D4 | `test-plan.md:133` 17 of 17 high risks, 16 with tests | The table has 19 rows: 18 with a test and RK-16 with a review | Corrected by counting the rows; closes PA-35 |
| D5 | `test-plan.md:64` performance check in the pipeline | A workflow started by hand (`.github/workflows/response-time.yml`) | Corrected |
| D6 | `requirements-specification.md:12` states "on 2026-12-22" | States were updated until 2026-12-29 | Corrected: date |
| D7 | `requirements-specification.md:64` NFR-06 names only #10 | #204 and #279 also serve it | Corrected |
| D8 | `requirements-specification.md:90`, `:92`, `:110` counts of a backlog of 76 issues | 134 today (`docs/roadmap.md`) | Corrected: the counts get their date; not recounted |
| D9 | `requirements-specification.md`, FR-27 cites only the read of one rental | The list of a driver exists (`src/MotorcycleRental.Api/Controllers/RentalsController.cs:63`) | Corrected |
| D10 | `process.md:28` BR-16 "a start date" | The client does not choose it (`src/MotorcycleRental.Domain/Entities/Rental.cs:45`) | Corrected |
| D11 | `process.md:105` "a question for #80" | Answered by D12 (`docs/requirements-specification.md:97`) | Corrected |
| D12 | `process.md:35` a divergence number means "applied only in part"; BR-13, BR-14 and BR-21 carry number 10 | Divergence 10 was resolved by #64 and #188 (table of divergences of the page) | Corrected: number removed from the three, or marked resolved as the page does elsewhere |
| D13 | `process.md`, BR-02 does not say which form of plate is accepted | As R5 | Corrected |
| D14 | `process.md:119` references "checked on 2026-12-22" | Checked in each pull request (`.github/workflows/ci.yml:93-95`) | Corrected |
| D15 | Drawings of `docs/process/` | Read node by node: the driver chooses "motorcycle and plan" only and the note tells the start day (`docs/process/build.mjs:232`, `:257`); the event is stored with the motorcycle (`:156`) | Dismissed: no model changes, nothing to redraw (V6 proves it) |
| D16 | `business-use-cases.md:21` UC-05 Planned and `:100` Partial; `:24`, `:157` UC-08 Planned; `:27` UC-11 Partial and `:201` Exists; `:270` 8, 2, 5; `:274` | The endpoints exist since #19 and #20 (`src/MotorcycleRental.Api/Controllers/`) | Corrected by D171: UC-05, UC-08, UC-11 Exist; 10 exist, 2 partial (UC-07, UC-09), 3 planned (UC-12, UC-13, UC-14) in all places |
| D17 | `use-case-points.md` reads as of today; column "Today" | It is the estimate of 2026-12-22 | Corrected: the start says so; column "On 2026-12-22" |
| D18 | `use-case-points.md`, UC-15 "Exists" and `:106` five use cases done | The review of the day counts 5, 5 and 5 (`docs/milestones.md`) | Corrected: Partial on that day; the sums do not change |
| D19 | `use-case-points.md:65` no target is stated | NFR-16 states one since the LCO gate | Dated note; the factor is not rated again |
| D20 | `use-case-points.md:124` 189 hours is the sum shown in `roadmap.md` | It showed that on 2026-12-22; today it adds to 285 | Corrected: "showed on 2026-12-22" |
| D21 | `diagnosis.md:5` "what the code does today" | A record with later notes | Corrected: the start says so and points to `process.md` |
| D22 | `diagnosis.md:102` two health endpoints | Three since #194 (`src/MotorcycleRental.Api/Program.cs:104-107`) | Dated note |
| D23 | `diagnosis.md:134` the name with folders is for #24; `:14`, `:16` "to be verified at the public URL" | Fixed by #158 (`:62` of the page); #19 and #20 are closed | Dated notes |
| D24 | `scope.md` states of 2026-12-22 | The column has its date | Dismissed: a record; only D1 applies, and the start says it is of that day |
| D25 | `adr/README.md:3` an accepted decision is never edited | 0002, 0008, 0009 and 0011 have dated sections | Corrected by D170, closes PA-46 (next table) |
| D26 | `adr/README.md:8` East US 2 | North Central US, database in Central US (`docs/adr/0002-azure-services-and-cost.md:118-122`, `infra/common.sh:6`) | Corrected in the index only |
| D27 | `adr/README.md`, state of 0005 | The record says "under the owner's standing instruction" | Corrected in the index |
| D28 | `architecture-target.md:122` `IdMig` drawn as new, `:126` says it exists | It exists since #162 | Corrected: class of the node |
| D29 | `architecture-target.md:85` repeated failure goes to the dead letters | Only one that cannot pass (`src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs:29-34`) | Corrected |
| D30 | `architecture-review.md:41-52` workflows of the drawing | Also `gate.yml`, `response-time.yml`, `roadmap.yml`; `ci.yml` runs the checkers too | Corrected |
| D31 | `roadmap.md:10` the happy path only runs on one machine | The API is published since #16; the worker and the broker are not | Corrected |
| D32 | `roadmap.md:71` "newest first" | The rows go from the oldest | Corrected: the sentence, not the rows |
| D33 | `readme-claude-setup.md:3` "on 2026-12-21"; tree without `check-artifacts.mjs`, `docs/adr` and newer workflows; `:25` "two of its steps" | #204, #276 and #279 are in the page; `ci.yml:84-120` has six steps of the method | Corrected |
| D34 | `milestones.md`, review of Milestone 1: 548 and 524 tests, #274 to #281 open, checker by hand | True when written, on 2026-12-29 | Kept; one dated note at the start of the section: what followed, 598 and 540. No word on approval |
| D35 | `risk-analysis.md`, RK-15 "open in #281" | Closed by this issue | Corrected, with a dated entry in section 6; same rating |
| D36 | `roadmap-andamento.md:456`, `:740`, `:793`, `:798`, `:799`, `:840`: open | PA-35, PA-41, PA-46 and proposals 6 and 7 end here | Closed with date and place |
| D37 | `test-plan.md:11`, `:44`; `requirements-specification.md:82`; `risk-analysis.md:77`, `:79` | Corrected by #273 | Dismissed: already right |
| D38 | Two rows named T47; #267 and #268 open in `roadmap.html` | T47 and T48; both in `SNAPSHOT.closed` (`docs/roadmap.html:85`) | Dismissed: already right |
| D39 | `guide/testing.md` "35 steps" | Row rewritten by #277 | Dismissed |
| D40 | `guide/cloud.md:9` East US 2, `:14` five migrations; `outbox-baseline.md` numbers | Cells and runs with their date | Dismissed: records. The start of `outbox-baseline.md` must tell the date (check) |
| D41 | `perf/README.md`, `MotorcycleRental/client-agent/README.md`, `MotorcycleRental/docs/README.md` | Read against `docker-compose.yml` and `run.sh`; no false statement found | Dismissed |

Text of `adr/README.md` (D170), in substance: the accepted text is not edited. What changed later, with the decision still standing, goes in a section at the end with its date. A decision that is replaced gets a new record. Additions made inside the text before this rule stay as they are: principles 7 and 8 of 0005 (2026-12-24), row 4 of 0010 (#256), line 112 of 0002 (#16).

### Guide of the API, `MotorcycleRental/docs/Guia_API.md`

| # | Statement | Fact, and where | Outcome |
|---|---|---|---|
| G1 | :26-28, :481-484, :497-500 the API publishes the event | Stored in the same commit (`MotorcycleService.cs:89-92`); the worker sends it and consumes it | Corrected |
| G2 | :35-46, :134-156, :210-227, :446-460 bodies with one field; :473-494 without `identifier` | Each missing field is answered too, with 400 | Corrected: complete requests, or removed |
| G3 | :40 the limit is 2025 | The next year (validator of the registration, line 25): 2027 today | Removed: in the document |
| G4 | :45 "Plate format is invalid" | "Plate must be in format ABC1234 or ABC1D23" | Corrected in the example of 400 |
| G5 | :150 one sentence for "123" | May bring two | Removed: in the document |
| G6 | :169 the photo keeps a name of the client | The server makes the name (#158); `temp-storage/` of the folder the API runs in (`TempStorageService.cs:16`) | Corrected |
| G7 | :182, :391 `invalid-id` is "not found" | 400 with `errors.id`; 404 is for an id that does not exist | Corrected |
| G8 | :198, :224-227, :247 `startDate` in the request, and its refusal | Not a field of the request; the start is the day after (`Rental.cs:45`) | Removed |
| G9 | :211 sentence cut | "Driver cannot rent. Only drivers with CNH type A or AB are allowed" | Corrected |
| G10 | :268-334 answers without the envelope and with dates only; dates of 2024 | `success`, `data`; dates as `yyyy-MM-ddT00:00:00`; a date before the start is 409 | Corrected: days counted from the start |
| G11 | :357 a return with a past date | From the later of start and today to the expected end (D136) | Corrected |
| G12 | :526-533 lines of the log, three retries, and the registration as the example | One warning "Attempt {Attempt} of {MaxAttempts} failed for a passing reason; trying again", twice at most (`RetryService.cs:36-38`). The registration fails before the retry, in the check of the plate (`MotorcycleService.cs:63`) | Corrected: the example is the change of a plate |
| G13 | :520, :536 `docker-compose stop postgres` | True for a reader who uses Compose | Kept in the text as `docker compose`; never run by the coder |
| G14 | :379 409 while the first one runs | True (ADR 0009), and two requests at once give no fixed answer | Removed from the example; the link to the README stays |
| G15 | :548-558 list of statuses | Lacks 405, 413, 415, 429, 503 | Corrected: say what the envelope is, and link to the table of the README |
| G16 | :5, :564-574 "todos os cenários possíveis" | No plans, notifications or health in it | Corrected: what the guide is for; the list of ticks is removed |
| G17 | :234-240, :337-349 prices, and how a date is read | Prices: `Domain/Pricing`. Dates: `SentDateConverter` | Prices: replaced by the request of the plans. Dates: kept; its rows are run (V2) |
| G18 | :506 columns of `MotorcycleEvents` | They exist (`MotorcycleEventConfiguration.cs:18-33`) | Replaced by the request of the notifications |
| G19 | :68-74 order, pages and sentences | As in the controllers | Dismissed; run in V2 |

## How the guide is run

### Shape of the guide

A request is a block ```` ```http ````: method and path, headers, an empty line, the body. The block after it is the answer: `HTTP 201`, an empty line, the body in JSON with no comments. Marks:

| Mark | Means |
|---|---|
| `{motoId}`, `{entregadorId}`, `{locacaoId}` | An id taken from an earlier answer |
| `{inicio}`, `{inicio+5}` | A day counted from the first day of the rental, `yyyy-MM-dd` |
| `"..."` as a value | The field exists and its value is not compared (ids, `traceId`, moments, name of the photo) |

A field the API answers and the guide does not show is a difference too. A list of the guide shows whole items.

### Order of the requests

| Step | Request | Expected |
|---|---|---|
| 1 | Register a motorcycle of 2024; another of 2023 | 201, 201 |
| 2 | Same plate; plate in the wrong format | 409, 400 |
| 3 | List; filter; page 2; page 0 with size 101; by id | 200 ×3, 400 with both fields, 200 |
| 4 | Notifications, asked until the one of 2024 is there (30 s at most) | 200; only the one of 2024 |
| 5 | Change the plate of the second; to one in use | 200, 409 |
| 6 | Sign up a driver with licence A, one with B; same company number | 201, 201, 409 |
| 7 | Photo in PNG; a `.jpg`; no file; driver `invalid-id`; an id that does not exist | 200, 400, 400, 400, 404 |
| 8 | By id; by identifier; plans; motorcycles available | 200 ×4 |
| 9 | Rent for 7 days with an `Idempotency-Key`; the same again; the same key with another body | 201, 201 with `Idempotency-Replayed: true`, 422 |
| 10 | Rent with licence B; driver with an active rental; motorcycle rented | 409 ×3 |
| 11 | Simulate at `{inicio+7}`, `{inicio+5}`, `{inicio+10}` | 200: 210; 150 + 12 = 162; 210 + 150 = 360 |
| 12 | The rows of the table of dates with an hour, by simulation | 200, the day the table says |
| 13 | Change the plate, then remove a motorcycle that is rented | 409, 409 |
| 14 | Return at `{inicio+5}`; return again; `invalid-id`; an id that does not exist | 200, 409, 400, 404 |
| 15 | Rent for 15 days; simulate 5 days early | 201; 200 with 56 of penalty, 336 at the end |
| 16 | Rental by id; rentals of the driver | 200, 200 |
| 17 | Remove the motorcycle with no rental | 200 |
| 18 | Database stopped: change a plate; database back: the same | 500 and two warnings in the log; 200 |

A status the API answers and this table did not foresee: read the code. If the code is as it was decided, the guide takes it. If it looks like a defect, it is not fixed here: it is reported and becomes an issue.

### Scripts, in the folder of this issue

`run-guide.sh` starts the containers, the API and the worker; `run-guide.mjs` reads the guide, sends, compares, and writes `evidence/02-guide-run.txt`. They follow `docs/issues/004-dotnet10/run.sh`: names and label of the run, `127.0.0.1` only, passwords made up and given by environment, a limit on each wait, a `trap` that removes by label. Differences:

- The port of the database is chosen before the container is created and given as fixed. A port chosen by Docker may change when the container starts again, and step 18 stops and starts it.
- `docker stop` and `docker start` take only the name made up for the run. No `docker compose` in the scripts.
- The database of the run is empty, and the business zone is the default.

### When it goes wrong

| Case | What happens, and what is recorded |
|---|---|
| Docker does not answer, or there is no build | Ends before starting anything, exit 1, a sentence. Earlier evidence untouched |
| The port chosen was taken meanwhile | The container is not created, exit 1, "the database could not be started". Nothing recorded; run again |
| Database, broker, API or worker not ready | Ends at 60, 120, 60 and 60 s, exit 1, what was not ready. Nothing recorded |
| A request with no answer | 60 s of limit; the step is shown as failed with its line of the guide; exit 1 |
| The notification does not arrive in 30 s | Step 4 fails with "notification not listed after 30 s"; exit 1 |
| Status or body differs | The other steps go on when they do not need its id; all differences printed with the line of the guide; exit 1; evidence only of a run with 0 differences |
| Interrupted, or fails half way | The `trap` ends API and worker and removes the containers. If the removal fails, it prints the command by label and exits 1 |
| Repeated | New containers, empty database, same result |
| Two at once | Different names and ports; each has its result. The evidence is written at the end, by the last one |
| Database does not come back in step 18 | 60 s, exit 1, step 18 not run; the containers are removed |
| Midnight of the business zone during the run | The days of the guide come from `startDate` of the answer, so the simulations stand. A return of an earlier day can be refused: run again |
| 429 | The run must stay under 100 requests a minute. A 429 is shown as itself; the script waits for `Retry-After` once and says so |

## Commits, in order

| # | Commit | Holds |
|---|---|---|
| 1 | Plan | This file |
| 2 | Observations of #277 and #280 | Next table |
| 3 | Rule of the ADRs and their index | D25 to D27 |
| 4 | README and CLAUDE.md | R1 to R5, R7, R8, C1, C3 |
| 5 | Requirements, process, use cases | D1, D6 to D14, D16 |
| 6 | Test plan and risks | D1 to D5, D35 |
| 7 | Records and their dates | D17 to D24, D34, D40 |
| 8 | Architecture, roadmap text, setup | D28 to D33 |
| 9 | Guide of the API, scripts and their evidence, R6 | G1 to G19 |
| 10 | Handover to Milestone 2 | Section below |
| 11 | Result and records | `result.md`; T57; D170 to D172 in `milestones.md`; PA-35, PA-41, PA-46 closed; PA-82; `roadmap.md`; #281 in `SNAPSHOT.closed`; C4 |

Each page changed gets its version and date in the same commit, where it has them.

### Observations (commit 2)

| Where | Correction |
|---|---|
| Section T55 of `roadmap-andamento.md` | Pull request #296 and its merge commit (read by `git log --merges`); no .NET test added; no return of the review; the recorded `new-*` run is earlier than #278, and #280 ran the script over `main` with it |
| Section T56 | Pull request #298, merge `eb998b7`; +39 unit, +2 integration; one return of the review, about the status of an exception that is not listed; `04-suite.txt` is of `7fc5e29`, after which only texts and a comment changed, and the pipeline ran on the last commit |
| `CLAUDE.md` | C2 |

The folders of #277 and #280 are not touched.

### Handover to Milestone 2 (commit 10)

A section "Handover to Milestone 2" at the start of `docs/roadmap-andamento.md`, in English, short. Only what no other page says; the rest is a link. No path of a machine, public address, cost or personal data.

| Item | Content |
|---|---|
| 1. State | The issues of Milestone 1 that do not wait for the sign-in are done, #274 to #281 last. The approval of Milestone 1 and the start of Milestone 2 are pending and are the owner's; no issue of Milestone 2 starts before that |
| 2. Baseline | 598 unit and 540 integration. The commit to start from is the merge of the pull request of #281: `git log --merges --grep` |
| 3. Order | #282 (threat model) before #26; then #26 to #30, which treat RK-01 |
| 4. Left of Milestone 1 | #23, #24, #25, #56, #57, #166 until the sign-in; #253 and #254 after Milestone 2; PA-56 is read again before #23. The state of each is read from GitHub before it is written: #56 is told as working in `CLAUDE.md` |
| 5. For #28 and #29 | A resource of another driver is 404 (D150). The check of the owner covers reads of a driver and of a rental by id, and the simulation. The caller enters the scope of the idempotency key. Sign-up with the document of someone else |
| 6. For #39 | The change of a plate makes the cache stale (D150) |
| 7. For the prototype, #87 | It is a stop. Doubts: the photo is not served; a rental gives only `motorcycleId`; "none registered" and "all rented" look the same; refusals have no stable code to translate; JPEG and HEIC are refused; the search by identifier gives personal data without sign-in |
| 8. Stops | Link to `CLAUDE.md`. The permission of 2026-12-29 to change `.github/` was for #276 and #279 only |
| 9. Audit | The last whole security audit was at `2d79269`; what came after was reviewed task by task. `git log` confirms from which issue on |
| 10. What changed in the way of working | One line and a link each: line endings, checkers and restore in the pipeline, characterization with own containers, refusals in one place, proof at the public URL as a comment |
| 11. To be confirmed by the owner | One list: every decision of `milestones.md` with no confirmation and every open point of the file. Built by reading the two pages, not from memory; replaced decisions stay out |

## Verification list

Evidence in `docs/issues/281-pages-match-code/evidence/`. Before each commit of evidence: `grep -rn "Users" docs/issues/281-pages-match-code` finds no path of a machine.

| # | Criterion | Command or reading | Expected |
|---|---|---|---|
| V1 | List | Each item of this plan has its final state in `result.md` | None without a state; each dismissed one with a reason |
| V2 | Guide | `dotnet build MotorcycleRental/MotorcycleRental.sln`, then `bash docs/issues/281-pages-match-code/run-guide.sh` | Number of requests found in the guide = number sent; 0 differences; exit 0 (`02-guide-run.txt`) |
| V3 | Guide: the check can fail | In a copy of the guide, one status and one amount are changed | Two differences with their lines; exit 1 (`03-seen-failing.txt`) |
| V4 | Guide: development stack | `docker ps -a --no-trunc` and `docker inspect -f '{{.Id}} {{.State.StartedAt}} {{.RestartCount}}'` of the development containers, before and after; `docker ps -aq --filter label=` of the run | Same lines before and after; nothing left (`04-stack-untouched.txt`) |
| V5 | Guide: interrupted | The script stopped after step 9 by a signal to its group | Containers gone, exit not 0, no new evidence (`05-interrupted.txt`) |
| V6 | Drawings | `node docs/process/build.mjs && git status --short docs/process` | No file changed |
| V7 | States, counts, totals | For each page: rows counted by `grep -c` against the number written; UC states compared between `business-use-cases.md`, `requirements-specification.md` and `process.md`; high risks between `test-plan.md` and `risk-analysis.md` | Equal (`06-counts.txt`): UC 10, 2, 3; FR 24, 2, 8; high risks 19 = 18 + 1; issues 134 |
| V8 | Records | The first ten lines of each page of the second kind | The date of the moment is there |
| V9 | ADRs | `git diff main -- docs/adr` | Only `README.md`; the four dated sections and the three earlier additions agree with it |
| V10 | Artifacts | `node docs/tools/check-artifacts.mjs` | BR 22, UC 15, FR 34, NFR 16, DR 5, RK 39, 0 problems |
| V11 | References | `node docs/issues/001-diagnosis/check-references.mjs`; the lines printed for changed pages are read | 0 broken; the number goes to `CLAUDE.md` |
| V12 | Roadmap | `node docs/tools/check-roadmap.mjs`; the page opened through a local server | 0 problems; #281 shown as closed |
| V13 | Plan | `node docs/tools/check-plan.mjs docs/issues/281-pages-match-code/plan.md` | 0 problems |
| V14 | Scope | `git diff --stat main` | Nothing in `.github/`, `MotorcycleRental/src`, `MotorcycleRental/tests`, or the folder of another issue |
| V15 | Suite | `dotnet test MotorcycleRental/MotorcycleRental.sln` | 598 and 540, as before |
| V16 | Sample | A reviewer who wrote no correction picks ten statements, from at least five pages or sections this branch did not change, and checks each in the code (`07-sample.txt`: statement, file and line, true or false) | Ten true. One false: it is corrected, every statement of that page is checked, and ten new ones are picked |
| V17 | Links | Search for links to headings of the guide of the API, and the links the guide makes to the README | None broken; today no page links to a heading of the guide |

No request to the public URL can show this change: only texts change. The deploy after the merge still has to pass, and `result.md` says so.

### Records

| Number | Use |
|---|---|
| D170 | Rule of the dated section in an accepted ADR |
| D171 | A use case with its endpoints and no screen counts as Exists |
| D172 | The guide of the API keeps paths that run; lists of errors are in the document |
| PA-82 | `.github/ISSUE_TEMPLATE/issue.md` still asks for the BDD and TDD sections in the issue, against `docs/readme-claude-setup.md`; changing `.github/` is not part of this issue |
| PA-83, RK-50 | Not used, unless the work finds something |

RK-15 is the risk that happened; it was foreseen, so no new risk is added.

## Decisions for the owner

None of them stops the work; the plan goes on with the recommended one.

| Decision | Options | Recommended |
|---|---|---|
| D171, UC-05 and UC-08 | Exists (10, 2, 3) or Partial (8, 4, 3) | Exists |
| D172, the guide | Shorter, with each request run, or all the examples of today corrected | Shorter |

## Not confirmed

1. That Docker may give another port when a container with a port of its choice starts again. The plan avoids the question with a fixed port.
2. That a change of plate with the database stopped is answered 500 after exactly two warnings, and how long it takes: it depends on Npgsql counting a refused connection as passing. Step 18 measures it.
3. The status and body of `POST` with no file (step 7), and whether the sentence is "File is required".
4. The tables missing in the diagram of the README (R8).
5. The last whole audit at `2d79269` and the issues after it: read from the pages, not from git.
6. The state on GitHub of the issues in item 4 of the handover.
