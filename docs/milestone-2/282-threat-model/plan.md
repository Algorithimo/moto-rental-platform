# Plan of #282: put the threat model of the system in the repository

Approach: verification

The deliverable is a document: no behaviour to describe and no logic to test, so there are no scenarios and no unit tests. The plan adds no lock, transaction, retry, queue or cache.

## Practice

**Derived artifact with traceability**, as the issue names. The page is derived from the code, the [risk register](../../risk-analysis.md), the decision records and the two architecture pages, never from memory, and ends with a table that ties it to them. Inside it, threats are found by walking each boundary of trust through the six categories of STRIDE (spoofing, tampering, repudiation, information disclosure, denial of service, elevation of privilege). The cost of the platform is counted under denial of service.

It fits because the reader is whoever plans #26 to #30: a boundary is where the sign-in has to act, and the state of each threat says what is already done.

## Alternatives considered

| Alternative | Why not |
|---|---|
| More rows and columns in the risk register | The register is ordered by exposure and covers the whole project; it does not show where trust changes hands |
| Attack trees | They describe the steps of an attack, which a public page must not do |
| A checklist such as OWASP ASVS | It verifies a sign-in that exists; useful after #28, not before #26 |
| An architecture decision record | Nothing is decided between options here |
| A new kind of identifier in `docs/tools/check-artifacts.mjs` | It is code with logic, which needs its own tests, and the issue asks only for 0 problems. The commands below prove the page once; what that leaves is PA-84 |

## Decisions of this plan

Taken by the recommended option, with no approval step; to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why |
|---|---|---|
| D173 | The page is `docs/threat-model.md`, in English, with threats `TM-01`, `TM-02`... and boundaries `TB-1`, `TB-2`... The checker of the artifacts does not count them, so the page has **no** line "Counts by identifier". It never cites a line number, only files | It is a page of the whole project, not of one issue. `TM` is not a kind the checker knows: a stated count would be reported as wrong. Its references to `RK-`, `FR-` and `NFR-` are checked, because the checker reads every page of `docs/`. A line number moves with each change of the file |
| D174 | A threat has one of three states. **Treated**: names the closed issue or record, and the file or test that keeps it. **Accepted**: names where the owner accepted it (a decision `D`, an accepted ADR or the LCO gate). **Open**: names an open issue. A threat treated in part is two rows | One state for each row can be checked by command. An open point (PA) is not an acceptance |
| D175 | The progress of Milestone 2 is in `docs/milestone-2/roadmap-andamento.md`, small, with tasks numbered from T58 | A session needs one page to resume from, and the one of Milestone 1 is a record that closes. The numbers go on, so "T9" keeps one meaning |

Open points, recorded in the new progress page:

- **PA-84.** Nothing in the pipeline says that a new security risk of the register is missing from the threat model. Chosen: the page is read again at the moments its section 8 lists. Other option: a rule in `check-artifacts.mjs`, with its tests.
- **PA-85.** `check-roadmap.mjs` reads the tasks of the Milestone 1 page only (the path is fixed in the file). Chosen: leave it; the list of issues and the saved status are still checked. Other option: read the page of every milestone, with its tests.

## Decisions for the owner

Three threats are already public in the register and have neither an open issue nor an acceptance. The criterion asks for one of the two. No record says that one of them was left out for good.

| Risk | What the register says | Recommended, and planned | Milestone proposed |
|---|---|---|---|
| RK-21 (PA-76) | The .NET tools and the packages of the base images are not audited | Open, with a new issue | 2 |
| RK-32 | A return registered before its day closes the rental, and later days are not charged; "to be decided with the sign-in" | Open, with a new issue that asks the owner for the decision: he may keep the rule of today (D136) | 2 |
| RK-12 | Many addresses together can reach the daily cap of the log, and what comes later that day is not recorded; #166 is about the API stopped and a deploy failed | Open, with a new issue that waits for the published environment to come back | The one of #166 |

For each, the other option is that the owner accepts it, and the acceptance gets a `D`. An acceptance is never written on his behalf. The issues are created under the standing authorization of `CLAUDE.md`, before V3 runs, and the owner is told.

Three more threats of the register were taken as accepted, and the second security agent found no acceptance of the owner in the repository. One decision issue (Milestone 2) asks him to accept or treat each. Until he answers, the three are **open** in the page, with that issue; each answer is recorded as a `D` and changes the state.

| Risk | What the register and the decisions say | What the owner is asked |
|---|---|---|
| RK-33 (D108) | Whoever holds the sign-in of the owner can change the ruleset, and a pull request can change the checks that judge it. He decided zero approvals (#204) | Whether he accepts what is left |
| RK-11 (D108) | The scanner recognises known forms of a secret only | The same |
| RK-29 (PA-11, D63, D67) | The pipeline, as Contributor, can change the job or the administrators of the database. He chose the role on the group, not this consequence in words | The same; the answer can wait for the return to the cloud |

## The page

| Section | Content |
|---|---|
| 1. How to read this page | Date and commit it was checked at; its sources; the three states; the rule of the public repository: an open weakness is named only as far as the register names it, and a list of what was kept out may exist, held by the owner |
| 2. What is protected | Personal data and licence photos; amounts and rentals; the identities of the platform; its availability; its cost. For each: where it is today and where it will be |
| 3. Who acts | Visitor, driver, administrator, owner, pipeline, and the identity and payment providers to come. For each: what it may do today and what it should be able to do |
| 4. Boundaries of trust | The drawing, and a table: boundary, the two sides, what crosses it, what is asked at the crossing today (with the file) |
| 5. Threats | The table below |
| 6. What the sign-in has to guarantee | Numbered questions, each with the issue whose plan answers it (#26 to #30) and the threats it closes |
| 7. What was left out | Subjects left out, and every risk of the register that is not in section 5, each with its reason and each identifier written in full (no "RK-05 to RK-09") |
| 8. When this page is read again | Before the plan of each of #26 to #30; when an issue adds a component or an actor or moves a boundary; before the published environment changes; at the end of each milestone, with the rating of the risks |
| 9. Traceability | Threats to risks, security risks of the register to threats, threats to issues or decisions, with the counts the commands below print |

Table of threats, one line each, no `|` inside a cell:

`| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |`

- "Threat" says what could happen and to what is protected, in general words: no step, request, address, value or tool.
- "Risk" is the row of the register, or "none" with the reason in section 7.
- A category with nothing at a boundary is said in one sentence under the table, so an empty place is not taken for a forgotten one.

Section 6 covers at least these subjects, as questions and not as answers: who the caller is and who says so; how a person becomes administrator; how a driver of the platform is tied to an identity; what a driver may read and change, with 404 for the resource of another (D150); how long a sign-in lasts and how it ends; where the keys and secrets of the provider live, locally and published; which endpoints stay public and why; what is recorded about who did what; the points for #28 and #29 in item 5 of the [handover](../../milestone-1/roadmap-andamento.md) as far as they are public there. It does not choose the provider: that is #26.

### The drawing

One Mermaid `flowchart` inside the page, as in [architecture-review.md](../../architecture-review.md) and [architecture-target.md](../../architecture-target.md); not a BPMN of `docs/process/`, which draws processes. Each boundary is a `subgraph` with its `TB-n`, and each arrow that crosses one says what crosses. Colours as in the target page: default for what is published today; green for what does not exist yet, with its issue; dashed yellow for what waits for a decision. A fourth style marks what exists only in the local stack.

| State | Components that must appear |
|---|---|
| Published today | Browser or other client, API, migration job, PostgreSQL, temporary folder of the licence photos in the container of the API (the local API uses the same), Container Registry, Log Analytics, the Container Apps environment, the three identities (pipeline, migrations, applications), GitHub Actions, the resource group in the cloud account |
| Local only today | Worker, RabbitMQ, pgAdmin, client agent and its proxy |
| Plan of Milestone 2 | Identity provider (#26, #27, #30), Angular front end (#31), Redis (#39, #40), traces, metrics and the monitoring view (#41 to #43), payment provider simulator (#67), payment webhook (#68), WebSocket channel (#69) |
| Left from Milestone 1, still to come | Service Bus and published worker (#23), Blob Storage (#24) |

Before drawing, the writer compares this list with `infra/*.json`, `MotorcycleRental/docker-compose.yml` and the issues of [the milestone](../README.md): the files win. "Published today" is the state at the date and commit of section 1 of the page.

## What changes in each file

| File | Change |
|---|---|
| `docs/threat-model.md` | New: the page |
| `docs/risk-analysis.md` | Allowed: version 1.34 with its note; in section 6, one sentence saying that a security risk added or changed is also looked at in the threat model; the numbers of the new issues in the mitigation of RK-11, RK-12, RK-21, RK-29, RK-32 and RK-33, with the date; **[conditional]** the rating of 2026-12-29 is confirmed by the owner (D148). Not allowed: a new rating, or any other new text for a row. A false statement found in a row is corrected with its date and told in `result.md` |
| `docs/risk-analysis.md`, RK-51 | **Not used by default.** Added only when the weakness is already stated in a page of `main` (cited in the row) and no row covers it. Then these change too: distribution, category count, "Counts by identifier", the traceability, section 6, and the count in the "Commands" of `CLAUDE.md`. If it is not public, it goes to the owner in the conversation |
| `CLAUDE.md` | One row in "Read before you start": "plans any of #26 to #30 (read it before writing the plan), or changes who may do what, a component or a boundary of trust" → `docs/threat-model.md`. There because every session reads that table and the planner is told to open what it names. Nothing is repeated elsewhere in the file |
| `docs/readme-claude-setup.md` | One line for the page in "Files and folders" |
| `docs/roadmap.html` | 282 enters `SNAPSHOT.closed`, with the date. The four new issues enter `ISSUES` at their place in the order of work, with the milestone they have on GitHub, and the number in the `aria-label` grows by four |
| `docs/roadmap.md` | In the timeline: #282 closed, and the four new issues with the new size of the backlog; **[conditional]** the approval of Milestone 1 with the start of Milestone 2. The row that says "pending" is a dated record and stays. The new issues enter the row of their phase, and its estimate grows by their sizes |
| `docs/milestones.md` | D173 to D175. **[conditional]** A dated note in the review of Milestone 1: approved by the owner. A short section "Start of Milestone 2" with only what he confirmed. Above the table of decisions, one sentence: the decisions of the list of the Milestone 1 page were confirmed on that date; "to confirm" in their rows is of before |
| `docs/milestone-1/roadmap-andamento.md` | #282 done in the table of issues; PA-76 names its new issue. **[conditional]** Item 1 of the handover; the title and first sentence of "Not confirmed by the owner" become confirmed, with the date and the list kept; the "to confirm" of the table of tasks; one line under T49. The open points keep their state: that confirmation is not about them |
| Pages that say one of those decisions waits | **[conditional]** `docs/requirements-specification.md` (D20), `docs/business-use-cases.md` (D171), `docs/adr/README.md` (D170 and the status column), and the status line of ADRs 0005 and 0007 to 0011. Only the status changes, not the accepted text (D170) |
| `docs/milestone-2/roadmap-andamento.md` | New, small: mode and baseline (598 unit and 540 integration tests), **[conditional]** the start of the milestone, "## Tasks" with T58 for #282, PA-84 and PA-85, and a link to the open points of Milestone 1. No copy of the handover |
| `docs/milestone-2/README.md` | Links to the progress page and to the threat model |
| `docs/milestone-2/282-threat-model/` | `evidence/` and `result.md` |

**[conditional]** marks the record of the approval of Milestone 1, of the confirmation of its list of decisions and of the start of Milestone 2. It is written only after the owner confirms them in the conversation, with the date of that answer and only for what he confirms. Without the answer, those lines stay as they are in `main`, `result.md` says so, and the rest of this plan goes on.

**Recorded elsewhere, not here.** On 2026-12-29 the owner chose Keycloak as the local identity provider, left the one of the cloud for the migration, and decided that the published environment is taken down until then. Another conversation writes that in `CLAUDE.md`, the roadmap and the issues. This pull request does not repeat it. Before the page is finished, `main` is merged into the branch, and the page and its drawing follow what `main` says then: the local provider by its name, the one of the cloud as waiting for a decision. The two works touch `CLAUDE.md` and the roadmap pages, so the second to merge solves the conflicts.

The LCA gate stays pending. The issues left open in Milestone 1 are not changed by this plan.

## Order of work

1. The first security agent writes the draft from the code, with a list of statements about today (statement, file). What is not public goes to the owner in the conversation, in a separate text that never enters the folder of the repository.
2. The coder puts the page in the worktree, with the drawing and the records, and runs V1 to V10. **The page may be committed, and is not pushed.**
3. The second security agent, who did not write it, reads each open row and each question of section 6 ("does this teach how to do it?") and checks every statement about today against the code (V11, V12).
4. The coder removes what does. **If anything was removed, the local commits are made again** (`git reset --soft` to the base and a new commit), because a push carries the history of the branch and not only its last version. V13 is run after that.
5. First push and pull request with `Closes #282`. The text of the pull request follows the same rule as the page. The pipeline runs.
6. The coder adds the line to the bodies of #26 to #30 (V14), and to #282 the link to this plan. It is before the reviewer so that he can check it; the link opens after the merge. The history of an edited body is public, so the text is the one below and nothing else.
7. The reviewer checks the diff against this plan, the statements about today again (V12) and the drawing rendered by GitHub (V6).
8. Merge. No request to the public URL can show a document, and `result.md` says so; the deploy that follows a merge has to pass while `CLAUDE.md` asks for it. No Azure resource is created or changed by this issue.

Text added at the end of the section "Approach" of each of #26, #27, #28, #29 and #30:

> Before planning, read the [threat model](https://github.com/Algorithimo/moto-rental-platform/blob/main/docs/threat-model.md). Its section "What the sign-in has to guarantee" has the questions that the plan of this issue answers.

## Verification list

Run in Git Bash, from the root of the worktree. Outputs go to `evidence/`, with no path of the machine. `P=docs/threat-model.md`.

| # | Criterion | Check | Expected |
|---|---|---|---|
| V1 | The page has its parts | `grep -nE '^## [1-9]\. ' $P` | The nine sections, in order |
| V2 | Every threat has a state | `awk -F'\|' '/^\| TM-/{s=$6; gsub(/ /,"",s); n[s]++; if (s !~ /^(treated\|accepted\|open)$/) {print "BAD" $2; b=1}} END{for (s in n) print s, n[s]; exit b}' $P` | Three states at most, no `BAD`, exit 0; the sum is the number of `TM-` rows |
| V3 | Open has an issue; accepted has where | `awk -F'\|' '/^\| TM-/{if ($6 ~ /open/ && $8 !~ /#[0-9]+/ \|\| $6 ~ /accepted/ && $8 !~ /D[0-9]+\|ADR [0-9]+\|LCO/ \|\| $6 ~ /treated/ && $8 !~ /#[0-9]+\|ADR [0-9]+/) {print "BAD" $2; b=1}} END{exit b}' $P`; then `gh issue view <n> --json number,state` for each issue of an open row; each acceptance is opened and read | No `BAD`; every issue of an open row is `OPEN`; every acceptance cited says what the row says |
| V4 | Every risk is in the page or left out with a reason | `comm -23 <(grep -oE '^\| RK-[0-9]+' docs/risk-analysis.md \| grep -oE 'RK-[0-9]+' \| sort -u) <(grep -oE 'RK-[0-9]+' $P \| sort -u)`; then the same with only the rows of category Security (`awk -F'\|' '/^\| RK-/ && $4 ~ /Security/ {print $2}' docs/risk-analysis.md`) against the rows of sections 5 and 7 | Both empty. All 39 risks are looked for, not only the 8 of security |
| V5 | The drawing shows every component | The `mermaid` block is cut to a file with `sed -n '/^```mermaid/,/^```$/p' $P`; each name and each issue of the table "The drawing" is looked for in it with `grep -qF`; `grep -hoE '"type": "Microsoft[^"]*"' infra/*.json \| sort -u` and the services of the Compose file are listed beside the node of each; so are the issues of `docs/milestone-2/README.md`, each with its component or "no component" | No name missing; no resource, service or issue without an answer |
| V6 | The drawing can be read | The page opened on GitHub, on the branch, after the first push | It renders, no label is cut, the boundaries can be told apart; a screenshot in `evidence/` |
| V7 | The checkers | `node docs/tools/check-artifacts.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/282-threat-model/plan.md` | 0 problems and 0 broken; RK 39, or 40 if RK-51 was used |
| V8 | The files the page cites exist | `` grep -oE '`[^` ]+/[^` ]+`' $P \| tr -d '`' \| sort -u \| while read -r f; do [ -e "$f" ] \|\| echo "missing $f"; done `` | Nothing missing (the page writes paths from the root, with no `*`) |
| V9 | The working rules say to read it | `grep -n 'threat-model.md' CLAUDE.md` | One row, in "Read before you start", that names #26 to #30 and says before the plan |
| V10 | The records agree | `grep -rnE 'pending\|to be confirmed\|to confirm' README.md CLAUDE.md docs/*.md docs/adr/*.md docs/guide/*.md docs/milestone-1/*.md docs/milestone-2/*.md` | Each line left is a dated record, a gate that is really pending, an open point, one of D173 to D175 or, without the answer of the owner, a [conditional] line; the list goes to `evidence/` with the reason of each |
| V11 | No open item teaches how to do it | The second agent answers for each open row and each question of section 6. `evidence/` keeps `TM-nn: no`, or `TM-nn: a detail was removed`, never which detail | Every open row has an answer, given before the first push |
| V12 | Every statement about today is true | A table in `evidence/`: statement, file, checked by the second agent, checked by the reviewer. A statement that would be sensitive is not there because it is not in the page | Both columns filled; a false one is corrected and checked again |
| V13 | Nothing sensitive leaves the machine | The output of `git log -p main..HEAD`, saved by the coder outside the repository, is read whole by the second agent before the first push; `git log -p main..HEAD -- docs \| grep -nE '^\+.*(https?://\|[0-9]{1,3}(\.[0-9]{1,3}){3}\|curl \|Users)'` | Only links to public pages and the text of this plan; no address, request, value or path of the machine; no earlier version of a removed text |
| V14 | #26 to #30 point to the page | `for n in 26 27 28 29 30; do gh issue view $n -R Algorithimo/moto-rental-platform --json number,body --jq '[.number, (.body \| contains("docs/threat-model.md"))] \| @tsv'; done`; the bodies are saved before, and the difference is the new line only | `true` five times |
| V15 | What was kept out was told | `result.md` says that the owner was told in private, or that there was nothing, without the number or the subject of the items; section 1 of the page says only that such a list may exist | The owner was told in the conversation; his answer is not waited for |
| V16 | The whole suite and the pipeline | The six required checks of the pull request | Green; no code changed, so the counts stay 598 and 540 |

In the table, `\|` is how Markdown writes `|`; in the terminal it is a plain `|`, except in `/^\| TM-/`, `/^\| RK-/` and `'^\| RK-[0-9]+'`, where the bar is escaped on purpose.

Each of V2, V3, V4 and V8 is seen failing once on a copy of the page outside the repository (a state changed, an issue taken out, a risk taken out, a file renamed), so that an empty output is known to mean something.

## Not confirmed

- The text and the labels of #26 to #43 and #66 to #70 were not read for this plan: only their titles in [the page of the milestone](../README.md) and in the target architecture. The writer reads their bodies before drawing.
- That GitHub renders a Mermaid drawing with this many nodes legibly. If V6 fails, the drawing is split in two, today and Milestone 2, and together they show every component.
- That the bodies of #26 to #30 all have a section "Approach". If one does not, the line goes at the top.
