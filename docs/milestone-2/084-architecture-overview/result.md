# #84: architecture overview, result

## What was done

- [docs/architecture.md](../../architecture.md), version 1.0: parts, local deployment, data model, endpoints, decision records, qualities, why each part is here, limits and traceability.
- [evidence/check-architecture.mjs](evidence/check-architecture.mjs): compares the page with the code, both ways.
- The target page, the study guide and the review page no longer say or suggest that Milestone 2 ends in Azure; decisions D187 to D189, the pending approval, PA-90 and PA-91 are recorded.

No code changed. No request can show a document, so nothing was checked on the Compose stack.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| Every endpoint listed exists or names its issue | met | [01](evidence/01-check.txt): 20 and 20; [02](evidence/02-deliberate-breaks.txt): a removed and an invented endpoint fail |
| Every non-functional requirement is addressed or listed as open | met | [01](evidence/01-check.txt): 16 and 16 (4 addressed, 10 planned, 2 open) |
| Traceability table with counts that match | met | section 10, compared by the script |
| No invented usage number | met | [03](evidence/03-numbers.txt) |
| Approved by the owner, with the date | **in part** | the approval is pending and written as pending in [milestones](../../milestones.md) (PA-90) |

The other checks of the plan: services [04](evidence/04-compose-services.txt), proofs of section 8 [05](evidence/05-proofs-of-section-8.txt), target page and pending approval [06](evidence/06-target-and-approval.txt), checkers [07](evidence/07-checkers.txt), files and text [08](evidence/08-files-and-text.txt), drawings on GitHub [parts](evidence/09-drawing-parts.png), [data](evidence/10-drawing-data.png), [target](evidence/11-drawing-target.png). The whole suite (V16) is the one of the pipeline; it was not run locally.

## What changed from the plan

- Proofs of section 8, after opening each one: the outbox also cites the run of #56 before the change; the idempotency key and the lists cite their failing tests and not the result pages, which do not show the limitation; the limit of requests cites the plan of #161, which says how it was before; the worker also cites ADR 0008; the traces cite the program and the result.
- The study guide no longer names the emulator of the file storage, because #24 does not name one. It gained a row for the new page.
- V11 was to be seen with no sign-in: the browser of Playwright had a session of GitHub open, and only read the public pages. The screenshots are cut to the drawings.
- The first view of the parts drawing, after scrolling, showed its lower node cut off; a fresh load shows it whole.

## Second round, after the review of 43c8f9a

- The screenshot of the data model was blank: it was cut from a full page capture without being opened. Taken again and opened, with the other two.
- Section 5 gained the planned reading of the licence photo (#24), says that `/health` stays anonymous (#28), marks what is missing of FR-13, FR-14 (#24) and FR-20 (#57), and leaves the reading of rentals by the administrator to #28 and #29. The states of the other requirements cited in sections 4 and 5 were compared with the specification.
- The script now fails when an existing endpoint cites a requirement not met and its row does not name the issue; an eighth deliberate break shows it.
- The drawing has the arrow of the worker to traces and metrics; who asks the payment simulator for a charge is said to be not decided.
- NFR-16 is planned (#312), not addressed, against the first answer of the plan: the list of the available motorcycles misses the target as the table grows.

## What was learned about the practice

A derived page is kept true by comparing it in both directions: the deliberate breaks show that a missing row, an invented one and a closed issue given as planned all fail. What the script cannot check is the sentence beside each row (who may call, why a part exists); that was done by opening each source.
