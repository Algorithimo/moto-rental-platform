# Plan of #86: functional test cases

Approach: verification

The deliverable is a document: no behaviour of the product changes, so there are no scenarios of the product and no unit tests here. The cases of the page are the deliverable, not the test plan of this issue. The plan adds no lock, retry, queue or cache; the ones that exist appear in the cases through the flows of the system use cases (idempotency key, lock of a motorcycle, provider down, event sent twice).

## Practice

**Derived artifact with traceability**, as the issue names. `docs/functional-test-cases.md` is derived from the [system use cases](../../system-use-cases.md) and the [test plan](../../test-plan.md), with the [requirements](../../requirements-specification.md), the [decision records](../../adr/README.md) and the tests that exist. A script compares it with them.

It fits because each flow already has a label ("SUC-12 E3"), so "at least one case per flow" can be counted, and because a case that points to a test is a claim that can be checked against the test.

## Alternatives considered

| Alternative | Why not |
|---|---|
| A card for each case, with steps | 118 cards for what a row says. The issue asks for the reduced form |
| Gherkin files | They ask for a runner, which is a decision of its own ([CLAUDE.md](../../../CLAUDE.md), "Rules"), and would repeat tests that exist |
| Generating the list from the names of the tests | It shows what was tested, not what is missing |
| Cases only for what is not built | The first criterion asks for every flow, and the gaps of what is built would stay hidden |
| Extending `docs/tools/check-artifacts.mjs` | It already knows `FT` and its trace. The rest goes in a script of the evidence folder, as in #84 and #85 |

## Decisions of this plan

Taken by the recommended option, to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why |
|---|---|---|
| D195 | One case for each flow of the 15 detailed system use cases: the main flow, each alternative (`A`) and each exception (`E`). The shared refusals of section 3 get no case: one table points each to the test that proves it | "What to do" names main and alternative flows, and the criterion says "one case per flow". The exceptions are what #33 to #37 have to show, so the wider reading is taken. A shared refusal belongs to no use case and to no functional requirement, and `EveryEndpointTests` already asks most of them of every endpoint: repeating them in each card would multiply rows and prove nothing more |
| D196 | A case is one row (flow, requirement, given, when, then, state) at the level of the platform: what is answered and what is stored. Its state is `automated`, `partly automated`, `no test` or `planned (#n)`. What the screen shows is left to the UI test cases (#88) | A test that exists for part of a flow is not proof of the flow; without "partly" the page would claim more than the tests do |
| D197 | The page lists the cases each open issue should receive, and the missing tests of what is built, for the owner to approve. No issue is edited and no test is written | "Out of scope" of the issue |

## Decisions for the owner

Neither stops this issue. Both enter the [progress page](../roadmap-andamento.md) and are shown with the prototype (#87).

- **PA-95. Some flows that exist have no test, or a test for part of them.** The candidates are under "Traps already found".
  - Options: (a) one new issue that writes the missing tests; (b) each screen issue writes the ones of its flows; (c) leave them.
  - Recommended: (a), starting with SUC-12 E12 and SUC-15 E10 (the process that stops after saving), because they are about an effect done twice. No issue is created here.
- **PA-96. Which cases enter which issues as acceptance criteria.** The list is section 9 of the page.
  - Options: (a) a line in each issue that links the page and names the cases; (b) copy the text of the cases into the issues; (c) nothing, and the plan of each issue reads the page.
  - Recommended: (a), so that each case has one home.

PA-90 covers the approval: its "Where" gains `docs/functional-test-cases.md`. PA-91 gains the name of the new script. PA-97 and RK-56 are not used, unless the work finds a defect: a missing test is not one.

## The page

`docs/functional-test-cases.md`, in English. Header: version 1.0 and date; the commit it was checked at; "written under the standing instruction; approval of the owner pending"; what it is derived from.

| Section | Content |
|---|---|
| 1. How to read this page | The fields; the four states; the sentence about the sign-in (below); what a case does not say (screens, #88) |
| 2. Data the cases share | The table below, once |
| 3 to 6. The cases | The packages of the system use cases: access, fleet, driver registration, rental and payment. One `###` heading and one table for each use case |
| 7. The shared refusals | One row for each row of section 3 of the system use cases: status, test, or the case that covers it (401 and 403: SUC-01 E2 and E3; the record of another driver: SUC-13 E2). No identifier |
| 8. Tests that prove the cases | One row for each test: `Class.Method`, project (unit or integration), cases |
| 9. Issues that should receive cases | One row for each open issue: the cases, why. Then the missing tests (PA-95) |
| 10. Traceability | Use cases to cases; requirements to cases; requirements and risks with no case, with the reason; counts; the line `Counts by identifier: FT n` |

### The fields of a case

`| Case | Flow | Requirement | Given | When | Then | State |`

- **Case:** `FT-001`, three digits. The first numbering follows the page: use cases in order, then main, `A`, `E`. After that a number is never reused or moved: a new flow takes the next free one, and a flow that goes away takes its case with it.
- **Flow:** `SUC-12 main`, `SUC-12 A1`, `SUC-12 E3`.
- **Requirement:** at least one `FR-` of the card of that use case, the one the flow is about. FR-32 and FR-33 (the screens) are cited in the main flows, next to another.
- **Given, When, Then:** concrete values, by the names of section 2. "Then" gives the answer (status and sentence, when there is one) and what is stored. Values that vary are examples inside the row, separated by `;`, and not new cases.
- **State:**
  - `automated`: the tests of section 8 prove the whole row. The data is the data of the test.
  - `partly automated: <what is missing>`.
  - `no test: <what is missing>`.
  - `planned (#n)`: the behaviour does not exist. A row that has a part of today and a part to come says both: `partly automated: … planned (#57)`.
  - When a script and not a .NET test proves it, `checked by` and the path of the script (this is what #27 may bring).

An expected result comes from the flow. Where the flow says "decided in #n", "Then" says what holds whatever is chosen ("nothing is changed") and "the status is decided in #66". No status, sentence, path or duration is made up.

**The sign-in** is said once, in section 1: when #28 and #29 are done, every "given" adds a person signed in with the role of the precondition. It is not repeated in the rows, so those issues change section 1 and the rows of SUC-01, and not all of them.

**Test names** are in section 8 and not in the rows: a name of 90 characters does not break in a cell. Each has its project, because four class names exist in both (`BusinessDayTests`, `ReturnDateFloorTests`, `ReturnDateTests`, `ServerTimingTests`).

### Data the cases share

Taken from the helpers of the tests (`Support/Api.cs`, `RentalFlowTests`). Invented, valid by format, and belonging to nobody.

| Name | Data |
|---|---|
| Today | 10 June 2030, noon, in the zone of the business |
| Motorcycle M1 | `MOTO-001`, 2030, `Model A`, plate `ABC1D23` |
| Motorcycle M2 | `MOTO-002`, 2030, `Model A`, plate `XYZ9K87` |
| Motorcycle of the cutoff year | `MOTO-2024`, 2024, `Model A`, plate `ABC1D23` |
| Driver D1 | `DRV-001`, Driver One, company number 12345678000195, born 1990-05-15, licence 12345678901, category A |
| Driver D2 | `DRV-002`, 98765432000110, 10987654321, category B |
| Driver D3 | `DRV-003`, 11222333000181, 11122233344, category A |
| Rental R1 | D1 with M1, 7 days: starts 11 June, expected end 18 June, 30.00 a day, 210.00 in total |
| Unknown id | `11111111-1111-1111-1111-111111111111` |

## How many cases

The rule, which the script counts: **one case for each main flow and for each label `A` and `E` of a card**. On the page of today it gives 118.

| Use case | Main | A | E | Cases | First numbering |
|---|---|---|---|---|---|
| SUC-01 | 1 | 4 | 6 | 11 | 001 to 011 |
| SUC-02 | 1 | 4 | 2 | 7 | 012 to 018 |
| SUC-03 | 1 | 3 | 2 | 6 | 019 to 024 |
| SUC-04 | 1 | 3 | 0 | 4 | 025 to 028 |
| SUC-08 | 1 | 2 | 5 | 8 | 029 to 036 |
| SUC-09 | 1 | 2 | 1 | 4 | 037 to 040 |
| SUC-10 | 1 | 1 | 6 | 8 | 041 to 048 |
| SUC-11 | 1 | 4 | 0 | 5 | 049 to 053 |
| SUC-12 | 1 | 4 | 13 | 18 | 054 to 071 |
| SUC-13 | 1 | 3 | 2 | 6 | 072 to 077 |
| SUC-14 | 1 | 5 | 5 | 11 | 078 to 088 |
| SUC-15 | 1 | 5 | 10 | 16 | 089 to 104 |
| SUC-16 | 1 | 1 | 1 | 3 | 105 to 107 |
| SUC-17 | 1 | 3 | 3 | 7 | 108 to 114 |
| SUC-18 | 1 | 1 | 2 | 4 | 115 to 118 |
| **Total** | **15** | **45** | **58** | **118** | |

If the page changes before the merge, the script counts what it finds; 118 is not written in the script. About 30 cases are wholly planned (SUC-01, SUC-16 to SUC-18, and SUC-08 E5, SUC-11 A4, SUC-12 E9 and E13, SUC-13 E2); how many of the others are automated, partly or not is found by reading, and stated in the page with the count of the script.

**Requirements.** The 29 that a detailed use case cites have at least one case. The five others (FR-04, FR-05, FR-07, FR-08, FR-34) have none, because their use cases are not detailed: section 10 lists them with the test class that proves them today, or #41 to #43 for FR-34.

**Medium and low risks.** The test plan says that their cases are written here. Section 10 has one row for each risk that is not in section 4 of the test plan and whose requirement is functional: 11 today (RK-17, RK-18, RK-19, RK-24, RK-25, RK-26, RK-30, RK-31, RK-34, RK-35, RK-39), each with its cases or "no case: its use case is not detailed" (RK-17, RK-25, RK-31).

## Traps already found

Read in the tests on 1fa26b1; the files win over this list. A pointer by name alone would have been wrong in each.

| Flow | The test that looks right | What it does not prove |
|---|---|---|
| SUC-12 E12 | `IdempotencyTests.A_claim_whose_process_died_is_given_to_the_next_request_after_its_time` | The process there stops **before** saving, so the repeated request creates the rental (201). The flow is the stop **after** saving: 409 "Driver already has an active rental". It proves only the 409 of the first 59 seconds |
| SUC-15 E10 | the same | The same, and of a rental, not of a return |
| SUC-15 A4, E1, E8, E9 | the tests of `IdempotencyTests` about a failure, a key not valid, a first request still running and another body | They send rentals. The mechanism is one (`IdempotencyMiddleware`, on both endpoints), so they are `partly automated: not sent through a return` |
| SUC-15 A5 | `ConcurrencyTests.One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once` | Returns sent together, not one repeated after a lost answer. In sequence there is only the unit test `RentalPricingTests.A_rental_is_returned_only_once` |
| SUC-14 E3 | `RentalPricingTests.A_rental_is_returned_only_once` | The sentence, in the domain. No test found asks the 409 of the simulation through HTTP |
| SUC-11 main | `ListPagesTests.Walking_the_pages_returns_every_row_once_in_the_order_of_the_list` | Every motorcycle there has one model, so the order by model is not seen |
| SUC-02 main | the same | No rented motorcycle in the list, and the flow says "rented or not" |
| SUC-02 A2 | `ListPagesTests.A_page_beyond_the_end_is_an_empty_list_with_the_total` | A filter that matches nothing |
| SUC-13 main | `ListPagesTests.The_rentals_of_a_driver_come_newest_first` | Only returned rentals, none active |
| SUC-13 A2 | `ListPagesTests.With_nothing_stored_the_list_is_empty_with_a_total_of_zero` | The driver exists there; the id that no driver has is not asked |
| SUC-03 A2 | none found | Two motorcycles with one identifier |
| SUC-09 main and A2 | `DriverSignUpTests.A_driver_who_signs_up_is_stored_and_can_be_read_back` | Where the photo is stored, or that there is none, is not read in the answer |
| SUC-10 A1 | none found | A second photo that takes the place of the first |

The opposite also happens: SUC-08 A2 (punctuation) is proven by `DriverSignUpTests.A_registered_number_is_refused_with_or_without_punctuation`, whose name speaks of the refusal and whose body reads the digits stored.

## Issues that should receive cases

Section 9 follows a rule the script can check. An open issue receives a case when (1) the state or the "then" of the case names it, or (2) it is the screen of the use case in the overview of the system use cases, and the flow is one a person can meet on that screen. An issue that only decides (#66, #303) is listed as "waits for its decision".

| Issue | Expected cases |
|---|---|
| #28 | SUC-01 main, A3, A4, E2 to E6 |
| #29 | SUC-08 E5, SUC-09 main, SUC-12 E13, SUC-13 E2 |
| #32 | SUC-01 main, A2, A3 |
| #33, #34 | SUC-02 and SUC-03; SUC-04 |
| #35 | SUC-08 to SUC-10 |
| #36 | SUC-11, SUC-12, SUC-13 main and A1 |
| #37 | SUC-13 A1, SUC-14, SUC-15 |
| #24, #57 | SUC-10 main and A1; SUC-09 A2 and SUC-12 E9 |
| #67, #68, #69, #70 | SUC-15 main, SUC-16 to SUC-18, with SUC-04 A3 and SUC-11 A3 |
| #38 | The main flows of the happy path: SUC-01, SUC-03, SUC-04, SUC-08, SUC-10, SUC-12, SUC-15 |
| #66, #303 | Wait for the decision: SUC-15 main and A1, SUC-16, SUC-17 |

#27 is listed only if it is still open at the merge. #87 and #88 receive no case: they are derived from the use cases and from the prototype.

## With #27 in parallel

#27 changes steps 2 and 3, A1, E1 and E5 of SUC-01. What changes here is the state of four rows, FT-001, FT-002, FT-006 and FT-010 (main, A1, E1, E5):

- FT-002 and FT-006 stop being `planned (#27)` and say what proves them, a test or `checked by` a script of #27;
- FT-001 and FT-010 lose #27 and keep #28 and #32;
- the row of #27 leaves section 9, and the counts by state in section 10 change.

A flow that #27 adds to SUC-01 takes the next free number. If #27 merges first, `main` is merged here and the script names these rows. If this merges first, the branch of #27 changes them, and its author is told so. Both branches also change `CLAUDE.md`, `docs/milestones.md`, the roadmap pages, the progress page and `docs/guide/testing.md`: conflicts of lines added at the end, resolved by keeping both.

## The script

`docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs`: Node with no package, no network, no stack and no `dotnet`. It reads files only, so it takes seconds. `--page <file>` reads another copy of the page. It prints the counts and one line for each difference, and ends with 1 when there is one. A reading that finds zero of anything is a difference.

| Compared | With |
|---|---|
| Flows, both ways: each main, `A` and `E` has at least one case, and each case points to a flow that exists | The cards of `docs/system-use-cases.md` |
| `FT-` identifiers: three digits, each opens one row only, none repeated | The page |
| Each case has a requirement, and it is one of its card; each requirement of a detailed use case has a case; the ones with none are listed | The cards; the `FR-` rows of the specification |
| No empty field; the state is one of the four forms | The form above |
| The issues after "planned" and "decided in" are the same in the case and in its flow. A flow with no such mark cannot have a planned case, and a flow with one cannot be only `automated` | The text of the flow |
| Each of those issues is open | `ISSUES` and `SNAPSHOT.closed` of `roadmap.html` |
| Each status of a "then" is in the flow, or, when the flow has no mark, in its card or in section 3 | `docs/system-use-cases.md` |
| Each sentence between double quotes in a "then" is in the flow or in the code; `…` stands for a value | The flow; the text of `MotorcycleRental/src` |
| Each test of section 8 exists in the project it names, as a method with `[Fact]` or `[Theory]`, and serves a case that says `automated` or `partly automated`; each such case has a test, and a `no test` or a wholly planned one has none | `MotorcycleRental/tests` |
| **Each sentence a case expects is in the text of one of its tests**: the method, its attributes, and the constants and private methods of its class that it names | The same |
| Section 7 has the rows of section 3; section 9 follows its rule and names open issues and cases that exist; the risks are the ones of the rule | The system use cases, the roadmap, the test plan and the risk analysis |
| Links, paths and stated counts (cases, main, alternative, exceptions, and each state) | The disk and what was counted |

`--pointers` prints, for each case with a test, its "then" and the lines of the test that assert something. It is what the reviewer reads in V6: the script cannot tell that a test proves a flow.

## What changes in each file

| File | Change |
|---|---|
| `docs/functional-test-cases.md` | New: the page |
| `docs/test-plan.md` | Section 1 links the page. The sentence at the end of section 4 says that the risks whose use case is not detailed have tests and no case here. Version 1.11 with its note |
| `docs/milestones.md` | D195 to D197. Under LCA, one row: the page, version 1.0, approval of the owner pending, to be asked with #84, #85, #87 and #88 after the prototype |
| `docs/guide/testing.md` | One row in "Commands" for the script. The pattern of #85 gains: such an issue also updates the cases of the flows it changes, and an issue that writes or renames a test a case points to updates section 8 |
| `CLAUDE.md` | The counts that `check-artifacts.mjs` prints gain `FT` and its number. Nothing else, unless something was learned |
| `docs/roadmap.html` | 86 enters `SNAPSHOT.closed`, with the date |
| `docs/roadmap.md` | One entry in the timeline |
| `docs/milestone-2/roadmap-andamento.md` | Row T63; PA-95 and PA-96; the additions to PA-90 and PA-91; what the reviewer leaves as an observation |
| `docs/milestone-2/086-functional-test-cases/` | `plan.md`, `result.md`, `evidence/` with the script |

Not touched: `docs/system-use-cases.md` (a mistake found there is reported, and corrected only with the reason in `result.md`), `docs/scope.md` (its row already says one case per flow, and its state column is of 2026-12-22, left so by #84 and #85), `docs/risk-analysis.md`, `docs/requirements-specification.md`, the tests and the source code, `docs/tools/`, `.claude/`, `.github/`, `infra/`, the Compose file. No `UT-` identifier: it belongs to #88. No issue is edited, except the link to this plan in the body of #86.

## Verification list

Run in Git Bash, from the root of the worktree. Outputs go to `evidence/`, with no path of the machine. `P=docs/functional-test-cases.md`, `S=docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs`.

| # | Criterion | Command or check | Expected |
|---|---|---|---|
| V1 | Every detailed use case has at least one case per flow | `node $S` | `flows with a case: 118 of 118 (main 15, alternative 45, exceptions 58)`, or the numbers of the page of that day; exit 0 |
| V2 | Every case traces to a requirement | The same run | `cases with a requirement of their card: 118 of 118`; `requirements: 29 with a case, 5 listed with none` |
| V3 | The document ends with a traceability table and its counts match | The same run; `node docs/tools/check-artifacts.mjs` | `0 differences`; the checker prints `FT 118` and 0 problems, the other counts as in `main` |
| V4 | The pointers exist and hold the sentences | The same run | The number of tests and of sentences found, more than zero; `0 differences` |
| V5 | **Deliberate breaks:** the check can fail | On copies outside the repository, one change each, `node $S --page <copy>`: (a) the row of SUC-12 E3 removed; (b) a case that points to `SUC-12 E99`; (c) FR-17 replaced by FR-01 in a case of SUC-12; (d) an identifier repeated; (e) a letter of a test name changed; (f) a test moved to the other project; (g) the test of SUC-12 E6 ("Motorcycle not found") replaced by one that exists and is about something else; (h) `planned (#29)` taken from SUC-08 E5 and `automated` written; (i) a status 401 written in SUC-17 E1, whose status is decided in #66; (j) `planned (#26)`, which is closed; (k) one word of a sentence changed; (l) a stated count changed; (m) an empty "then"; (n) a case taken from an issue in section 9 | Exit 1 fourteen times, each naming what was changed; the untouched page exits 0 after them |
| V6 | A test that is pointed to proves its flow, which the script cannot judge | `node $S --pointers`; the reviewer reads every case with a test, its "then" against the assertions, and opens the test when they do not settle it. He starts by the table "Traps already found" | A table in `evidence/`: case, test, "proves", "proves in part" or "does not prove", and what was corrected. No case stays `automated` with "in part" |
| V7 | The same, by breaking the rule: a sample of four | In a separate clone, one change at a time, and only the test pointed to is run (Docker on; about a minute each): the penalty of the 7-day plan from 0.20 to 0.30 in `RentalPlanCatalog.cs` (SUC-14 A1); `EnsureCanRent` of `Driver.cs` accepts B (SUC-12 E4); the order of `MotorcycleEventRepository.cs` ascending (SUC-04 main); the refusal of a date after the last day removed from `Rental.cs` (SUC-15 E7) | Each test is red with the change and green without it. The clone is deleted; nothing of it enters the branch. A test that stays green loses `automated` |
| V8 | No decision of another issue was taken | `grep -nE 'decided in #' $P`; the reviewer reads the planned rows against the texts of #28, #29, #57, #66 to #70 and #303 and the failure table of ADR 0003 | Each planned "then" is in the flow or in one of those texts; no path for #68 or #69, no status for #66, no sentence for #57 |
| V9 | No invented usage number; estimates are labelled | `grep -nE '[0-9]+([.,][0-9]+)? ?(ms\|s\|seconds\|hours\|MB\|%\|users\|requests\|years)\b' $P` | Each number is a rule, a setting or data of a case; there is no estimate in the page |
| V10 | The approval is registered as pending | `grep -n 'pending' docs/milestones.md $P` | The row under LCA and the header say pending; nothing says that it was given |
| V11 | The issues are listed and none was edited | Section 9; `gh issue view <n> --json updatedAt` for each issue it lists, before the work and before the merge | The same dates, or a change that is not of this work; the page says that the owner approves before any edit |
| V12 | The other checkers | `node docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs`; `node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/086-functional-test-cases/plan.md` | 0 differences, 0 broken, 0 problems |
| V13 | The page reads well on GitHub | The page opened on the branch: section 2, the table of SUC-12, section 8 and section 10; each screenshot is opened after it is saved | Tables render and a row is read without scrolling sideways, except section 8 |
| V14 | Only the files of this plan changed, and the text is clean | `git diff --name-only origin/main...HEAD`; `iconv -f utf-8 -t utf-8` on each changed page; `grep -rn 'Users' docs/milestone-2/086-functional-test-cases/evidence`; the reviewer looks for real personal data and for the name of the company of the challenge | Only the files above; nothing else printed |
| V15 | The whole suite | The six required checks of the pull request | Green; no code changed |

In the table, `\|` is how Markdown writes `|`; in the terminal it is a plain `|`.

`result.md` says that the fifth criterion is met in part (PA-90), and that no request can show a document, so nothing is checked on the Compose stack.

## Order of work

1. The script, run with no page: it prints the flows, requirements and tests the sources have.
2. Sections 1 and 2, then the cases in the order of the packages. For each case of something that exists, the test is opened before its state is written.
3. Sections 7 to 10. V1 to V5.
4. The test plan, the guide and the records.
5. `main` merged; V1 to V14 again, V6 and V7 by the reviewer.
6. Pull request with `Closes #86`; V13 and V15; the diff is checked against this plan.

## Not confirmed

- That no test covers the parts named in "Traps already found". The names of all the integration tests and of the unit tests of the domain, of the validators and of the idempotency were read, and the bodies of the ones cited; not the bodies of the whole suite. The writer searches again before writing `no test` or `partly automated`.
- What #27 delivers: its branch was not read. The four rows come from what was told of it.
- That the four breaks of V7 turn their tests red: it is what the tests assert, not something seen running.
