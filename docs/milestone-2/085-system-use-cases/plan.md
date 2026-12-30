# Plan of #85: system use cases

Approach: verification

The deliverable is a document: no behaviour of the product changes, so there are no scenarios and no unit tests here. The plan adds no lock, retry, queue or cache. The page describes one that exists, the idempotency key, and its failures are flows of the use cases that use it (see "Facts already read").

## Practice

**Derived artifact with traceability**, as the issue names. `docs/system-use-cases.md` is derived from the [business use cases](../../business-use-cases.md), the [requirements](../../requirements-specification.md), the [business rules](../../process.md), the [architecture overview](../../architecture.md), the [decision records](../../adr/README.md) and the code, never from memory. A script compares it with them.

It fits because three artifacts are written from this page: #86 takes one test case from each flow, #87 walks each use case that has a screen, and #88 follows from #87. A refusal that is missing or invented here is copied into the three.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Every use case detailed | The issue asks first for what the screens of Milestone 2 need. Four have no screen planned there |
| One use case for each endpoint | An endpoint is not a goal: "see motorcycles and plans" uses two, and paying has none yet |
| Gherkin scenarios instead of flows | They are the functional test cases (#86), with concrete data. Writing them here does that issue twice |
| Generating the exceptions from the document of the API | It gives the statuses, not the order of the refusals nor what the actor does next |
| Extending `docs/tools/check-artifacts.mjs` | It already knows `SUC-` and its trace to `UC-`. The rest is compared by a script of the evidence folder, as in #84 |

## Decisions of this plan

Taken by the recommended option, to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why |
|---|---|---|
| D190 | A use case describes the platform as Milestone 2 leaves it. A step or an answer that the code does not have says "planned (#n)"; one that depends on an open choice says "decided in #n" and takes no side. Each flow has a label (`A1`, `E1`), and an exception gives the status and the sentence the API answers today. What any request can receive is written once | The prototype and the test cases need the target; without the mark, a reader would take it for what exists. #86 can point to "SUC-12 E3" |
| D191 | 19 system use cases: 15 detailed and 4 in one line (correct a plate, remove a motorcycle, store a notification, follow a request) | The 15 are what #32 to #37, #68 to #70 and #87 name. The four have no screen in those issues: #33 leaves the plate and the removal out "unless time remains", the third is done by the worker, and the panel of the fourth is chosen in #41 to #43 |
| D192 | The use case points stay as the estimate of 2026-12-22. The recount that page promises is done by the script and told there in a dated note, with the weights that would change | The unit of D10 (steps plus exceptions) grows when a refusal is written in more detail, not when the product does |

## Decisions for the owner

Neither stops this issue. They are shown with the prototype (#87), and enter the [progress page](../roadmap-andamento.md) as open points.

- **PA-92. The sign-up asks for an identifier that no artifact mentions.** `CreateDriverRequest` requires `identifier`, unique among the drivers and chosen by the client. UC-06, FR-10 and #35 list name, company number, birth date, licence number and category only.
  - Options: (a) the driver types it, as the API asks today; (b) the screen makes one and does not show it; (c) the API stops asking for it, now that a person is known by the sign-in.
  - Recommended and used in the page: (a), because it is what the code does. To be decided in the plans of #29 and #35.
- **PA-93. Who starts the payment.** UC-12 says that the provider charges the driver after the return; #70 says that the return screen starts the payment with the simulator; #67 only says that the simulator accepts a charge request; TM-50 asks that what it offers for tests is not usable by a client.
  - Options: (a) the platform asks for the charge when it registers the return; (b) the screen asks the simulator.
  - Recommended to #66: (a), because the amount then comes from the platform and not from the browser. The page writes "the charge is asked for; who asks is decided in #66".

PA-90 already covers the approval: it says that the owner looks at #84 to #88 together. Only its "Where" line gains `docs/system-use-cases.md`. PA-91 already covers a page that no pipeline compares with the code: it gains the name of the new script.

RK-55 is **not used**: nothing of the product changes. If the work finds a defect, the register is looked at again.

## The page

Header: version 1.0 and date; the commit it was checked at; "written under the standing instruction; approval of the owner pending"; what it is derived from.

| Section | Content |
|---|---|
| 1. How to read this page | The mark "planned (#n)"; the labels; endpoints are described in `architecture.md` and rules in `process.md`, and only named here |
| 2. Overview | One row for each of the 19: identifier, name, actor, business use case, screen (its issue, or none), detailed or not |
| 3. What any request can receive | The shared answers, once |
| 4 to 7. The 15 detailed | One card each, in four packages: access, fleet, driver registration, rental and payment |
| 8. Not detailed | One row each: endpoint, rules, requirements, reason |
| 9. What is not decided | One line for each open choice a use case depends on, with its issue |
| 10. Traceability | Business use cases to system use cases; functional requirements to system use cases; endpoints to system use cases; counts. The line `Counts by identifier: SUC 19` |

**The card.** Heading `### SUC-12 Rent a motorcycle`, then: **Actor**; **Business use case**; **Requirements**; **Screen**; **Precondition**; **Endpoint**; **Main flow** (numbered; says what the actor does and what the system answers); **Alternative flows** (`A1`...); **Exceptions** (`E1`...: cause, status, sentence, what is stored); **Rules** (`BR-`). An empty field says "none" and why. No field, button or position on a screen is described: that is the prototype.

### The use cases

`D` is detailed, `–` is one line.

| # | Name | Actor | From | Endpoint | Requirements | |
|---|---|---|---|---|---|---|
| SUC-01 | Sign in | Administrator, Driver | UC-13 | none of the API: the identity provider, planned (#27), checked in #28 | FR-30, FR-31 | D |
| SUC-02 | Consult the fleet | Administrator | UC-02 | `GET /api/admin/motorcycles`, `GET /api/admin/motorcycles/{id}` | FR-03, FR-32 | D |
| SUC-03 | Register a motorcycle | Administrator | UC-01 | `POST /api/admin/motorcycles` | FR-01, FR-02, FR-06, FR-32 | D |
| SUC-04 | Consult the notifications | Administrator | UC-05 | `GET /api/admin/notifications` | FR-09, FR-32 | D |
| SUC-05 | Correct a plate | Administrator | UC-03 | `PUT /api/admin/motorcycles/{id}/plate` | FR-02, FR-04 | – |
| SUC-06 | Remove a motorcycle | Administrator | UC-04 | `DELETE /api/admin/motorcycles/{id}` | FR-05 | – |
| SUC-07 | Store a notification | Notification consumer | UC-15 | none: the worker | FR-06, FR-07, FR-08 | – |
| SUC-08 | Sign up as a driver | Driver | UC-06 | `POST /api/drivers` | FR-10, FR-11, FR-33 | D |
| SUC-09 | See one's own registration | Driver | UC-06 | `GET /api/drivers/{id}`, `GET /api/drivers/by-identifier/{identifier}` | FR-12, FR-33 | D |
| SUC-10 | Send the licence photo | Driver | UC-07 | `POST /api/drivers/{id}/cnh-image` | FR-13, FR-14, FR-33 | D |
| SUC-11 | See available motorcycles and plans | Driver | UC-08 | `GET /api/motorcycles/available`, `GET /api/rentals/plans` | FR-15, FR-16, FR-33 | D |
| SUC-12 | Rent a motorcycle | Driver | UC-09 | `POST /api/rentals` | FR-17 to FR-22, FR-33 | D |
| SUC-13 | See one's own rentals | Driver | UC-09, UC-11 | `GET /api/rentals/{id}`, `GET /api/rentals/driver/{driverId}` | FR-27, FR-33 | D |
| SUC-14 | Simulate a return | Driver | UC-10 | `POST /api/rentals/{id}/simulate-return` | FR-23, FR-25, FR-33 | D |
| SUC-15 | Return a motorcycle | Driver | UC-11 | `POST /api/rentals/{id}/return` | FR-22, FR-24, FR-25, FR-26, FR-33 | D |
| SUC-16 | Follow the payment of a rental | Driver | UC-12 | none decided, planned (#66 to #68, #70) | FR-28, FR-29 | D |
| SUC-17 | Receive the confirmation of a payment | Payment provider | UC-12 | none decided, planned (#68) | FR-28 | D |
| SUC-18 | See changes without refreshing | Administrator, Driver | UC-05, UC-08, UC-12 | none decided, planned (#69, #70) | FR-29 | D |
| SUC-19 | Follow a request across the parts | Operator | UC-14 | none, planned (#41 to #43) | FR-34 | – |

This gives 15 of 15 business use cases and 34 of 34 requirements: 29 by at least one detailed use case, 5 (FR-04, FR-05, FR-07, FR-08, FR-34) only by one that is not detailed, 0 not covered. The page states the three numbers apart, so "covered" is not read as "detailed". All 17 endpoints of the controllers are used; the 3 health addresses serve no use case, and the page says so. The script counts all of it again.

### Facts already read

Read in the code on 85f9852. The files win over this list.

**Shared answers (section 3).**

| Answer | When |
|---|---|
| 400, `errors` by field, all together | A field missing or in the wrong format, an id that is not an id, a page or a size out of range (20 in a page by default, 100 at most) |
| 401 and 403 | No sign-in, wrong role: planned (#28). Which endpoints stay public is decided in #28 |
| 404 | The record does not exist. The same answer for the record of another driver, planned (#29) |
| 413 | Body over the limit of size |
| 415 | Another type of content |
| 429 | Over the limit of requests: "Too many requests. Try again in … seconds" |
| 500 | Nobody expected it: "An error occurred while processing your request" |
| No answer | The connection was lost. On a read, ask again. On a rental or a return, repeat with the same `Idempotency-Key` |

**With the sign-in.** Only a signed-in person registers as a driver, once and for themself (D181); a new account gets the role driver by itself and nobody becomes administrator by signing up (D183). Today the request says who the driver is (`driverId` in the body or in the address); with #29 it comes from the token. How the screen finds "my" record then is decided in #29: no endpoint does it today.

**Refusals in the order the code gives them.** All are 409 unless said.

- **SUC-03:** fields (400); "Plate already exists", also when two requests arrive together. The identifier may repeat (D12). The notification comes later, from the worker: the answer does not say whether there will be one.
- **SUC-08:** fields (400), among them "Driver must be at least 18 years old", "CNPJ is not valid", "CNH must have 11 digits"; "CNPJ already exists"; "CNH already exists"; "Identifier already exists". Category B signs up and cannot rent: an alternative flow, not an exception.
- **SUC-10:** no file (400, "File is required"); over 5 MB, a setting (413); "Driver not found" (404); format (400, "Invalid image format. Only …"); changed at the same moment ("The driver was changed or deleted by another request. Read it again and repeat the operation"). Only the extension is checked; the content, and the removal of the replaced file, are planned (#24). Reading the photo back is planned (#24) and no requirement asks for it: section 9.
- **SUC-11:** no motorcycle free is an empty list, with the plans still shown. The plans bring the total; **no answer brings the expected end before the rental exists**, and #36 wants it shown before confirming: section 9, decided in #36.
- **SUC-12:** fields (400); "Driver not found" (404); "Driver cannot rent. Only drivers with CNH type A or AB are allowed"; "Driver already has an active rental"; "Motorcycle not found" (404); "Motorcycle is not available", also when two requests arrive together; the motorcycle held by another request for too long ("The motorcycle was changed or deleted by another request. Read it again and repeat the operation"). No licence photo: planned (#57), with no sentence, because none was chosen.
- **SUC-13:** a driver with no rental, or that does not exist, gets an empty list, not 404.
- **SUC-14:** date missing (400); "Rental not found" (404); "Rental is not active"; "Return date cannot be before the rental start date"; an amount no column holds (400, "Return date is too far in the future"). Alternative flows: early with penalty, early with none (plans of 30, 45 and 50 days), on the day, late. Nothing is stored.
- **SUC-15:** as SUC-14 without the last one, then "Return date cannot be before today. Send today's date" and "Return date cannot be after the expected end of the rental. …". Two returns together: one is accepted, the other gets "Rental is not active".
- **SUC-14 and SUC-15 do not accept the same dates.** The simulation takes any day from the start; the return only from today up to the expected end, or today when that has passed. So a late amount can be simulated on any day and registered only on the day it happens, and a rental created today cannot be returned today, because it starts tomorrow. Who confirms a return, and what one registered before its day charges, is decided in #303.

**The idempotency key, in SUC-12 and SUC-15.** Each is a flow, from [ADR 0009](../../adr/0009-idempotency-key.md) and `IdempotencyMiddleware.cs`:

| What happens | What the client receives | What is stored |
|---|---|---|
| The answer is lost and the request repeated with the same key and body | The first answer, with `Idempotency-Replayed: true` | One effect |
| Repeated while the first is running | 409, "The first request with this Idempotency-Key is still running. Try again in a moment", with `Retry-After` | One effect |
| Same key, another body | 422, "This Idempotency-Key was already used with another request. Use a new key for a new request" | Nothing new |
| The first was refused and its cause corrected | The same refusal until the key expires (24 hours, a setting): a new attempt takes a new key | Nothing |
| The first answered 500 | The operation runs again | At most one effect |
| The process died after saving and before keeping the answer | 409 with the still-running sentence until the claim ends (60 seconds, a setting); then the rule answers "Driver already has an active rental" or "Rental is not active", and SUC-13 shows the rental | One effect |
| No key | "Driver already has an active rental" or "Rental is not active"; SUC-13 shows the rental | One effect |

**Payment and live channel, from the text of #67 to #70.** SUC-16: "waiting for payment", then "payment confirmed" with no reload; if the confirmation does not arrive, the rental stays waiting, and what happens after that is decided in #66. SUC-17: valid event, recorded once; the same event twice, in sequence or together, acknowledged and applied once; invalid signature or an event too old, rejected with nothing changed; unknown rental, the sender stops retrying; rental already paid, changed no more. Its statuses are decided in #68. SUC-18: a driver receives only the confirmation of their own payment; drivers receive changes of availability; administrators receive notifications; a connection with no valid token, or asking for the events of another role, is refused; a dropped connection reconnects and reads the current state again.

## What changes in each file

| File | Change |
|---|---|
| `docs/system-use-cases.md` | New: the page |
| `docs/use-case-points.md` | Section 8: a dated note with the recount (D192). Version 1.3 with its note. No total changes |
| `docs/milestones.md` | D190 to D192. Under LCA, one row: the page, version 1.0, approval of the owner pending, to be asked with #84 and #86 to #88 after the prototype |
| `docs/guide/testing.md` | One row in "Commands" for the script. The pattern of #84 gains: an issue that changes who may call an endpoint, or what it refuses, updates `docs/system-use-cases.md` too |
| `CLAUDE.md` | One line: the counts that `check-artifacts.mjs` prints gain `SUC 19`, because the output of that command changes. Nothing else |
| `docs/roadmap.html` | 85 enters `SNAPSHOT.closed`, with the date |
| `docs/roadmap.md` | One entry in the timeline |
| `docs/milestone-2/roadmap-andamento.md` | Row T62; PA-92 and PA-93; the additions to PA-90 and PA-91 |
| `docs/milestone-2/085-system-use-cases/` | `plan.md`, `result.md`, `evidence/` with the script |

Not touched: `docs/architecture.md`, `docs/business-use-cases.md`, `docs/requirements-specification.md`, the Compose file, anything of Keycloak, `.claude/`, `.github/`, `infra/`, `docs/tools/`, the source code. `docs/readme-claude-setup.md` already covers the page with its line "one page per artifact of the method".

**With #27 in parallel.** Both change `CLAUDE.md`, `docs/milestones.md`, the roadmap pages and the progress page. `main` is merged into the branch before the page is finished and again before the merge, and V1 to V6 run again. If #27 is closed by then, the script fails on "planned (#27)" until SUC-01 says what exists.

## The script

`docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs`: Node with no package, no network and no stack. `--page <file>` reads another copy of the page. It prints the counts and one line for each difference, and ends with 1 when there is one. A reading that finds zero of anything is a difference.

| Compared | With |
|---|---|
| Business use cases, both ways: cards and rows against the table of section 10 | The `UC-` headings of the business use cases |
| Functional requirements, both ways; each is under a use case that shares one of its `UC-`, or in a list "not covered" | The `FR-` rows of the specification |
| The rules of each business use case are all in the system use cases that come from it | Its line "Rules" |
| Endpoints, both ways; the ones with no use case are named | `[Route]` and `[Http...]` of the controllers, and the health addresses |
| Each 404, 409 and 413 that an action declares is in the card that uses it, and each status of an exception not marked planned is declared by the action or is in section 3 (422 where the action is `[Idempotent]`) | `[ProducesResponseType]` of the controllers |
| Each sentence between double quotes in an exception or in section 3 exists; `…` stands for a value | The text of `MotorcycleRental/src`; a name put in by the code (`Idempotency-Key`) is filled in first |
| Each detailed card has every field, and labels `A` and `E` with no gap and none repeated | The form above |
| Each "planned (#n)" and "decided in #n" is an open issue of the roadmap; a requirement not met is cited with an issue that delivers it | `ISSUES` and `SNAPSHOT.closed` of `roadmap.html`; the column State of the specification |
| Links, paths and stated counts | The disk and what was counted |

It also prints, for each business use case with every system use case detailed, the steps plus alternative flows plus exceptions, and the weight by the table of the use case points: the material of D192.

## Verification list

Run in Git Bash, from the root of the worktree. Outputs go to `evidence/`, with no path of the machine. `P=docs/system-use-cases.md`, `S=docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs`. Each command takes seconds; none starts or removes a container.

| # | Criterion | Command or check | Expected |
|---|---|---|---|
| V1 | Every business use case traces to a system use case | `node $S` | `business use cases: 15 of 15`; exit 0 |
| V2 | Every functional requirement is covered or listed as not covered | The same run | `requirements: 34 of 34 (29 detailed, 5 only not detailed, 0 not covered)` |
| V3 | The document ends with a traceability table and its counts match | The same run; `node docs/tools/check-artifacts.mjs` | `system use cases: 19 (15 detailed, 4 not)`; the checker prints `SUC 19` and 0 problems, the other counts as in `main` |
| V4 | Endpoints, statuses and sentences are the ones of the code | The same run | `endpoints: 17 of 17, 3 with no use case`; `0 differences` |
| V5 | **Deliberate breaks:** the check can fail | On copies outside the repository, one change each, `node $S --page <copy>`: (a) UC-04 taken from SUC-06; (b) FR-26 removed; (c) `GET /api/invented` added to a card; (d) the 409 of SUC-15 removed; (e) one word of a sentence changed; (f) a card with no precondition; (g) a stated count changed; (h) "planned (#26)", which is closed; (i) BR-12 removed from SUC-12 | Exit 1 nine times, each naming what was changed; the untouched page exits 0 after them |
| V6 | What the script cannot judge | The reviewer opens, for each detailed card, the service and the controller (or the text of the issue, when planned) and compares the order of the refusals, what is stored and the precondition | A table in `evidence/`: card, files opened, differences found and corrected |
| V7 | The page is enough for what comes next | The reviewer lists the screens and items that #87 and #32 to #37 and #70 name, and points each to a card and a flow | None without a card, or it is in section 9 with its issue |
| V8 | No decision of another issue was taken | `grep -nE 'decided in #' $P`; the reviewer reads the cards against questions 4 to 10 of the threat model, #303, PA-92 and PA-93 | Each open choice is in section 9 with its issue; no path is written for #68 or #69 |
| V9 | No invented usage number | `grep -nE '[0-9]+([.,][0-9]+)? ?(ms\|s\|seconds\|hours\|MB\|%\|users\|requests\|years)\b' $P` | Each number is a rule or a setting of the code; none is a number of use |
| V10 | The use case points say what the recount gave | `grep -n '#85' docs/use-case-points.md`, against the output of V1 | The note has the numbers of the script; the total is still 128.6 |
| V11 | The approval is registered as pending | `grep -n 'pending' docs/milestones.md $P` | The row under LCA and the header say pending; nothing says that it was given |
| V12 | The other checkers | `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/085-system-use-cases/plan.md`; `node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs` | 0 broken, 0 problems, 0 differences |
| V13 | The page reads well on GitHub | The page opened on the branch: one long card, the overview and section 10; the screenshot is opened after it is saved | Tables and lists render |
| V14 | Only the files of this plan changed, and the text is clean | `git diff --name-only origin/main...HEAD`; `iconv -f utf-8 -t utf-8` on each changed page; `grep -rn 'Users' docs/milestone-2/085-system-use-cases/evidence` | Only the files above; nothing else printed |
| V15 | The whole suite | The six required checks of the pull request | Green; no code changed |

In the table, `\|` is how Markdown writes `|`; in the terminal it is a plain `|`.

`result.md` says that the fifth criterion is met in part (PA-90), and that no request can show a document, so nothing is checked on the Compose stack.

## Order of work

1. The script, run with no page: it prints what the sources have.
2. Sections 1 to 3, then the cards in the order of the packages, then sections 8 to 10. V1 to V5.
3. The note of the use case points and the records.
4. `main` merged; V1 to V14.
5. Pull request with `Closes #85`; V13 and V15; the reviewer does V6 to V8 and checks the diff against this plan. The body of the issue gets the link to this plan after "Approach".

## Not confirmed

- The bodies of #27, #41 to #43, #57, #66 and #303 were not given: what is said of them comes from their titles and from other pages. The writer reads them before SUC-01, SUC-12, SUC-15, SUC-16 and SUC-19; #66 may already say who asks for a charge (PA-93).
- That the payment state will be read with the rental: #68 adds it to the rental, and does not say which endpoint shows it. The page says "decided in #68".
- The answers of 413, 415 and 429 were read in the code of the API and in its texts, not seen in a running API.
- D186, PA-89, T60 and RK-53 are not on this branch; that they belong to #27 comes from the plan of #84.
