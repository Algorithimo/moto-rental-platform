# Plan of #84: architecture overview

Approach: verification

The deliverable is a document: no behaviour to describe and no logic of the product to test, so there are no scenarios and no unit tests. The plan adds no lock, transaction, retry, queue or cache, so there is no failure of a mechanism to write.

## Practice

**Derived artifact with traceability**, as the issue names. `docs/architecture.md` is derived from the code, the [requirements](../../requirements-specification.md), the [decision records](../../adr/README.md) and the [threat model](../../threat-model.md), never from memory, and ends with a table that ties it to them. What can be compared with the code is compared by a script, in both directions: what the page lists exists, and what exists is in the page.

It fits because #85 (system use cases) and #87 (prototype) are written against this page: an endpoint that is missing or invented here is copied into both.

## Alternatives considered

| Alternative | Why not |
|---|---|
| The full arc42 template, or the C4 model with its four levels | Twelve sections, or four drawings, for one API, one worker and one database. The reduced method cuts volume; the page keeps from them one drawing of the running parts and a table of the parts |
| Extending `architecture-review.md` | It is in Portuguese and draws the layers and the cloud. The artifacts of the method are in English ([scope](../../scope.md), "Format and language") |
| Generating the page from the code | The generator would be code to keep, and it cannot write why a part exists or which issue brings the next |
| A new kind of identifier in `docs/tools/check-artifacts.mjs` | Not needed: the script of the evidence folder does the comparison. A change there asks for its own tests |

## Decisions of this plan

Taken by the recommended option, to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why |
|---|---|---|
| D187 | One home for each fact, in the table below. `docs/architecture.md` is in English, cites files and never line numbers, and has no line "Counts by identifier" | Three pages about architecture would otherwise repeat each other. A line number moves with each change. The checker of the artifacts would take that line as the page owning a kind |
| D188 | The page describes the local stack, as it is and as Milestone 2 leaves it. The cloud stays in the two existing pages and is only linked | Everything is local first and Azure is Milestone 5 (D179, D180, D181) |
| D189 | No checked file with the document of the API, and no separate contract test: the choice of the LCO gate is kept. Looked at again in the plan of #31, when a first client of the API exists | See "The contract test" |

| Fact | Home | The others |
|---|---|---|
| Running parts, local deployment, tables, endpoints, how each quality is addressed | `architecture.md` | link to it |
| Layers of the code and their dependencies; the Azure environment as its templates have it (turned off); its identities | `architecture-review.md` | link to it |
| The published environment as it should be in Milestone 5 | `architecture-target.md` | link to it |
| Threats and boundaries of trust | `threat-model.md` | link to it |
| Options and reasons of a decision | its ADR | one line and a link |
| The story of each evolution, with before, after and cost | `Estudos/guia-de-estudo.md`, section 3 | the page gives one sentence and the link to the proof |

### The contract test

[test-plan.md](../../test-plan.md) (section 11, item 1) and [milestones.md](../../milestones.md) (LCO) leave this to #84. What changed since they were written: `ApiDocumentTests` (#133) reads the generated document and compares it with lists written in the test. A new or removed operation fails `No_operation_is_missing_from_the_list_of_the_successes`; a field of an answer that is added, removed or renamed fails `The_success_of_each_operation_has_the_schema_of_what_it_answers`; the required fields are asked of the API itself.

| Option | Good | Bad |
|---|---|---|
| Keep as it is (**chosen**, D189) | Nothing to build; an accidental change of the shape already fails a test | The fields inside `items` of the paged lists and the type of each field are not in those lists |
| The generated document as a versioned file, compared by a test | Every change of the shape is seen in a diff | A test, a file to regenerate at each change of text, and no client yet to protect |

This choice is recorded in the two pages that asked for it, not in `architecture.md`, which takes no decision.

## Open points

They go to the [progress page](../roadmap-andamento.md).

- **PA-90.** The fifth criterion is met in part: the approval of `docs/architecture.md` is pending. Chosen: the owner looks at #84 to #88 together, with the prototype running (#87), before the screens; the issue closes with the approval registered as pending under LCA. Other option: keep #84 open until then. If he rejects something: the page is corrected in its own pull request.
- **PA-91.** Nothing in the pipeline compares the page with the code: the script is run by command, and the testing guide says when. Chosen: this, because `.github/` and `docs/tools/` are not touched here. Other option: move the script to `docs/tools/`, with its tests, and add a step to the pipeline.

RK-54 is **not used**: a page that goes stale is PA-91, and nothing of the product changed. If the work finds a false statement or a defect, the register is looked at again.

## The page

Header: version 1.0 and its date; the commit it was checked at; "written under the standing instruction; approval of the owner pending"; what it is derived from.

| Section | Content |
|---|---|
| 1. How to read this page | What is "today" (the commit) and "planned" (always with its issue); the table of homes, short, with links |
| 2. The parts and how they talk | One drawing and one table: part, what it does, who it talks to and for what, where it is in the code, state. The five projects in one sentence, with a link to the layers in `architecture-review.md` |
| 3. Where it runs | The local stack: one row for each service of the Compose file (image or target, ports, waits for, always or on demand). Then what Milestone 2 adds, each with its issue. The cloud: two links and the sentence that it is turned off until Milestone 5 |
| 4. Data model | `erDiagram` with the tables and the two foreign keys; a table: table, what it keeps, columns, unique indexes, requirement (`DR-`). DR-05, the payment, as planned (#68) |
| 5. Endpoints | One row for each: method, path, what it does, who may call it today, role intended, requirement. Then what is planned, with its issue |
| 6. Decisions | One line for each ADR, with its link. No reason is repeated |
| 7. Qualities | One row for each `NFR-`: what addresses it (a part, a file or a record), and its state: `addressed`, `planned` with the open issue, or `open` with the reason |
| 8. Why each part is here | The study part, below |
| 9. Limits and known threats | What the platform does not do or was not measured; the threats by a link to sections 5 and 6 of the threat model, naming the largest open one (no sign-in, RK-01) and no detail that page does not give |
| 10. Traceability | From each section to its source, with the counts the script prints |

### Facts already read, to start from

Read in the code on d9d301f. The files win over this list.

- **Parts today:** API, worker, PostgreSQL, RabbitMQ, the folder of the licence photos inside the container of the API (`TempStorageService`). Tools: pgAdmin, the client agent and its proxy, both on demand. The worker sends the events of the outbox and consumes them. The API sends no event, but **does** open a connection to the broker when `/health/ready` is asked (`BrokerHealthCheck`): the drawing shows it, with that label.
- **Parts planned locally:** Keycloak (#27), checked by the API (#28); storage of the photos (#24); Angular front end (#31); payment simulator (#67) and its webhook (#68); live channel (#69); traces, metrics and their view (#41 to #43). Redis (#39) is **deferred** (D184): in the table, not in the drawing. The index of #312 is no part: it goes in sections 7 and 8.
- **Services of the Compose file:** 7 (`postgres`, `pgadmin`, `rabbitmq`, `api`, `worker`, `client-agent`, `egress-proxy`).
- **Tables:** 6 (`Motorcycles`, `Drivers`, `Rentals`, `MotorcycleEvents`, `OutboxMessages`, `IdempotencyKeys`), with 8 unique indexes and 2 foreign keys, both from `Rentals`. `MotorcycleEvents` holds the id of a motorcycle with **no** foreign key. The history table of the migrations belongs to EF Core and is told in one sentence.
- **Endpoints:** 20. In controllers 17: 5 under `/api/admin/motorcycles`, 1 `/api/admin/notifications`, 1 `/api/motorcycles/available`, 4 under `/api/drivers`, 6 under `/api/rentals`. In `Program.cs` 3: `/health`, `/health/ready`, `/health/outbox`. The addresses of Swagger exist only when `Swagger:Enabled` is on; they are middleware, told in a sentence and not counted.
- **Roles:** today anyone may call everything. The role intended is the actor of the use case ([business use cases](../../business-use-cases.md)): administrator under `/api/admin`, driver for the rest. Which endpoints stay public is **not decided**: the health addresses, the state of the outbox, the plans, the available motorcycles and the document of the API say "decided in #28" (question 4 of the threat model). Signing up as a driver asks for a sign-in (D181).
- **Endpoints planned:** a webhook of payment (#68) and a live channel (#69). No path is written, because none was decided.
- **Decision records:** 10 (0001, 0002, 0003, 0005 to 0011).

First answer for each quality; the writer opens what he cites:

| State | Requirements |
|---|---|
| `addressed` | NFR-03, NFR-04, NFR-10 (ADR 0005), NFR-13, NFR-16 (ADR 0010 and 0011; the growth of the list of available motorcycles is #312) |
| `planned` | NFR-01 (#308), NFR-02 (ADR 0002, #40), NFR-05 (#38), NFR-06 (#302), NFR-07 (the cloud half, #308), NFR-08 (ADR 0008; the managed broker, #23), NFR-09 (#24), NFR-14 (#45 to #48), NFR-15 (#49) |
| `open` | NFR-11, deferred (D184); NFR-12, which no part or record keeps: it is kept by review |

### Section 8: why each part is here

From the simple to the complex, one row each: part, the limitation that justified it (or will), the proof, and the **kind of proof**: `measured`, `reproduced` (a test failed because of it), `reasoned` (written, not measured) or `none`. A row with `none` says so in words. No number is written that its link does not show.

| Part | Limitation | Proof | Kind |
|---|---|---|---|
| PostgreSQL, RabbitMQ | None recorded: they came with the original API | – | `none` |
| Unique indexes and the version of the row (ADR 0006) | 12 requests together created 12 active rentals of one motorcycle | `docs/issues/064-concurrency/evidence/01-defect-reproduced.txt` | `reproduced` |
| Lock of the row of the motorcycle (ADR 0011) | The plate changed while the motorcycle was being rented | `docs/milestone-1/188-plate-change-race/evidence/02-red.txt` | `reproduced` |
| Outbox (ADR 0008) | With the broker out, the API answered 500 and the motorcycle stayed saved | `docs/milestone-1/022-worker/result.md` | `reproduced` |
| Worker as its own process | The API sleeps when nobody calls, and the consumer cannot depend on it | the row of NFR-08 in the requirements, `docs/milestone-1/022-worker/result.md` | `reasoned` |
| Idempotency key (ADR 0009) | An answer that was lost could not be asked for again | `docs/milestone-1/073-idempotency-key/result.md` | `reproduced` |
| Lists in pages | A list brought everything; the gain in time was not measured | `docs/milestone-1/207-list-pages/result.md` | `reproduced` |
| Limit of requests and of size | One client could send without bound; no load that hurts was measured | `docs/milestone-1/161-limits/result.md` | `reasoned` |
| Keycloak (#27) | Anyone is the administrator, and passwords of our own are a burden | `docs/adr/0003-identity-provider.md`, "From the simple to the complex" | `reasoned` |
| Storage of the photos (#24) | The photos disappear with the container | RK-03 of the risk analysis | `reasoned` |
| Index and simpler total (#312) | The list of available motorcycles leaves 100 ms as the motorcycles grow | `docs/milestone-2/039-redis-cache/measurement.md` | `measured` |
| Redis (#39, deferred) | The measurement did not show the need for it | the same measurement, D184 | `measured`, against it |
| Traces (#41 to #43) | A program had to be written to see where the time of a rental went | `docs/milestone-1/192-rental-creation-time/result.md` | `reasoned` |
| Live channel (#69) | The screen would show a motorcycle already taken; how often is not known | – | `none` |
| Front end (#31), payment simulator (#67) | No technical limitation: the requirements ask for them (FR-32, FR-33, FR-28) | – | `none` |

## What changes in each file

| File | Change |
|---|---|
| `docs/architecture.md` | New: the page |
| `docs/architecture-target.md` | The smallest correction, in Portuguese. Introduction: the page is the published environment of Milestone 5, and the local one is in `architecture.md`. Title of section 1: "Implantação publicada, na Milestone 5 (migração para o Azure)". The node `Redis` says "adiado (D184)", keeps #40 and goes from the class `novo` to `decidir`; the legend says "depende de uma decisão" without "registrada em ADR". Nothing else |
| `docs/architecture-review.md` | One sentence in the introduction: the whole, with the local stack, the tables and the endpoints, is in `architecture.md`. The drawings stay |
| `docs/Estudos/guia-de-estudo.md` | In Portuguese: a row for the new page in section 2; row 11 and the first item of section 6 stop saying that the target page ends Milestone 2 in Azure. Section 3 is not touched |
| `docs/test-plan.md` | Item 1 of section 11: answered by D189, with the date and why. Version 1.10 with its note |
| `docs/milestones.md` | D187 to D189. The row of the contract test in the LCO table: "answered on <date>: kept (D189)". Under LCA: still **pending**; "No artifact yet" becomes a table with one row, the page, version 1.0, "written; approval of the owner pending, to be asked together with #85 to #88 after the prototype" |
| `docs/guide/testing.md` | One row in "Commands" for the script. One line in "Patterns": an issue that adds or changes an endpoint, a table or a service of the Compose file updates `docs/architecture.md` in the same pull request and runs it |
| `CLAUDE.md` | In "The project", the link to the page in the sentence that lists the pages. Nothing is repeated |
| `docs/readme-claude-setup.md` | One line for the page in "Files and folders" |
| `docs/roadmap.html` | 84 enters `SNAPSHOT.closed`, with the date |
| `docs/roadmap.md` | One entry in the timeline: #84 closed, the approval pending with #85 to #88 |
| `docs/milestone-2/roadmap-andamento.md` | Row T61, PA-90 and PA-91 |
| `docs/milestone-2/084-architecture-overview/` | `plan.md`, `result.md`, `evidence/` with the script |

Not touched: the Compose file, anything of Keycloak, `.claude/`, `.github/`, `infra/`, `docs/tools/`, the source code.

**With #27 in parallel.** Both change `CLAUDE.md`, `docs/milestones.md`, the roadmap pages and the progress page. Before the page is finished and again before the merge, `main` is merged into the branch and V1 to V6 run again. If #27 is in, `keycloak` is in the Compose file and #27 is saved as closed, so the script fails until the page moves it from planned to today. If #84 merges first, #27 has to update the page: the line of the testing guide says so, and its session is told.

## The script

`docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`, Node with no package, no network and no running stack. `--page <file>` reads another copy of the page. It prints the counts and one line for each difference, and ends with 1 when there is one.

| Compared | Read in the code | Read in the page |
|---|---|---|
| Endpoints, method and path, both ways | `[Route]` of each class and `[HttpGet/Post/Put/Delete]` of each action in `Controllers/**/*.cs`; `MapHealthChecks("...")` in `Program.cs`; `Path` of `OutboxStateEndpoint.cs`. A `Map` call in `Program.cs` that it does not know is a difference | The rows of section 5. A row with no path must name an issue |
| A second reading of the 17 of the controllers | The operations of the `InlineData` rows of `ApiDocumentTests.cs`, which a test keeps equal to the generated document | – |
| Tables, columns, unique indexes, foreign keys, both ways | `AppDbContextModelSnapshot.cs`. In an `OwnsOne` block only the properties with `HasColumnName` are columns: the others are the key of the owner | The table and the drawing of section 4 |
| Services, both ways | The names under `services:` of `docker-compose.yml` | The table of section 3 |
| Decision records, both ways | `docs/adr/NNNN-*.md`, without the template | The links of section 6 |
| Qualities, both ways | The `NFR-` rows of the requirements | The rows of section 7: each once, with one of the three states; `addressed` has a file or a link; `planned` has an issue |
| Planned issues | `ISSUES` and `SNAPSHOT.closed` of `roadmap.html` | Every issue given as planned is in the list and not closed |
| Links and paths | The disk | Every relative link and every path in backticks that starts with `MotorcycleRental/`, `docs/`, `infra/` or `.github/` |
| Stated counts | What was counted above | The counts of section 10 |

A reading that finds zero of anything is a difference, so a changed form of the code does not pass in silence.

## Verification list

Run in Git Bash, from the root of the worktree. Outputs go to `evidence/`, with no path of the machine. `P=docs/architecture.md`, `S=docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`.

| # | Criterion | Command or check | Expected |
|---|---|---|---|
| V1 | Every endpoint listed exists or names its issue, and every one of the code is listed | `node $S` | `endpoints: 20 in the code, 20 in the page`; `operations of the document tests: 17, the same`; exit 0 |
| V2 | The data model is the one of the code | The same run | `tables: 6 and 6`, `unique indexes: 8 and 8`, `foreign keys: 2 and 2`, columns the same in each table |
| V3 | The parts are the ones that run | The same run; `docker compose -f MotorcycleRental/docker-compose.yml --profile client-agent config --services \| sort` (needs `.env`) as a second reading | `services: 7 and 7`, or 8 with #27; the two readings agree |
| V4 | Every quality is addressed or listed as open | The same run; then the reviewer opens what each row cites | `qualities: 16 and 16`, each with a state; what is cited does address it |
| V5 | The counts match, and each record has its line | The same run | `decision records: 10 and 10`; `stated counts: the same`; `0 differences` |
| V6 | **Deliberate breaks:** the check can fail | On copies of the page outside the repository, one change each, `node $S --page <copy>`: (a) the row of `POST /api/rentals` removed; (b) `GET /api/invented` added; (c) the column `SentAt` removed; (d) the row of NFR-09 removed; (e) a stated count changed; (f) a planned issue replaced by #26, which is closed; (g) a path misspelt | Exit 1 seven times, each naming what was changed; the untouched page exits 0 after them |
| V7 | No invented number | `grep -nE '[0-9]+([.,][0-9]+)? ?(ms\|s\|MB\|%\|users\|requests\|motorcycles\|times)\b' $P`; each line is compared with the page it links | Each number is in its linked source or is a setting of the code; an estimate says "estimate"; no number of use |
| V8 | The study part invents no proof | `evidence/` keeps a table: row of section 8, file opened, sentence of the file that supports it, kind. Filled by the writer, checked by the reviewer | Every row other than `none` has its sentence; `reproduced` only where a test or a run failed |
| V9 | No new decision and no new weakness | The reviewer reads each "planned" and "decided" of the page and section 9 against the records and the threat model | Each has an issue, an ADR or a `D`; no detail of an open threat beyond that page |
| V10 | The target page no longer ends Milestone 2 in Azure | `grep -nE 'Milestone 2' docs/architecture-target.md docs/Estudos/guia-de-estudo.md`; `git diff --stat origin/main -- docs/architecture-target.md` | No line says that Milestone 2 ends in Azure; a handful of lines changed |
| V11 | The drawings can be read | The two drawings of the page and section 1 of the target page opened on GitHub, on the branch | They render, with no label cut; screenshots in `evidence/` |
| V12 | The approval is registered as pending | `grep -nE 'pending' docs/milestones.md $P` | The row under LCA and the header of the page say pending; nothing says that it was given |
| V13 | The checkers of the repository | `node docs/tools/check-artifacts.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/084-architecture-overview/plan.md` | 0 problems and 0 broken; the counts of the artifacts unchanged (BR 22, UC 15, FR 34, NFR 16, DR 5, RK 39) unless `main` changed them |
| V14 | Only the files of this plan changed | `git diff --name-only origin/main...HEAD` | Only files of "What changes in each file" |
| V15 | Text and evidence are clean | `for f in $(git diff --name-only origin/main...HEAD -- '*.md'); do iconv -f utf-8 -t utf-8 "$f" > /dev/null \|\| echo "bad $f"; done`; `grep -rn 'Users' docs/milestone-2/084-architecture-overview/evidence` | Nothing printed |
| V16 | The whole suite | The six required checks of the pull request | Green; no code changed |

In the table, `\|` is how Markdown writes `|`; in the terminal it is a plain `|`.

`result.md` says that criterion 5 is met in part (PA-90), and that no request can show a document, so nothing is checked on the Compose stack.

## Order of work

1. The script, run with no page: it prints what the code has.
2. The page, section by section, from that output. V1 to V6.
3. The corrections of the other pages and the records.
4. The table of V8, the merge of `main`, and V1 to V15 again.
5. Pull request with `Closes #84`; V11 and V16; the reviewer checks the diff against this plan. The body of the issue gets the link to this plan after "Approach".

## Not confirmed

- The bodies of the other issues were not read, only their titles in the [page of the milestone](../README.md) and what other pages say of them. Before writing a planned part or endpoint, the writer opens #24, #28, #29, #31, #41, #43, #67, #68, #69 and #312: one of them may name a path, a service or an emulator, or add an endpoint not listed here (reading a photo back, for example).
- D186, PA-89, T60 and RK-53 are on no page of this branch. That they belong to #27 was told, not read.
- That GitHub renders the `erDiagram` with this many columns legibly. If V11 fails, the drawing keeps keys and foreign keys only, and the columns stay in the table.
- `docs/milestone-1/188-plate-change-race/evidence/02-red.txt` and the results of #73, #192 and #207 were not opened: what section 8 says of them comes from the study guide. V8 opens them.
