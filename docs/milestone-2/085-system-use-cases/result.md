# Result of #85: system use cases

2026-12-29. Practice: derived artifact with traceability, by the [plan](plan.md).

## What was done

[`docs/system-use-cases.md`](../../system-use-cases.md), version 1.0: 19 system use cases, 15 detailed and 4 in one line, derived from the business use cases, the requirements, the rules, the decision records and the code at `6465db5`. A [script](evidence/check-use-cases.mjs) compares it with them. No code of the product changed, so no request can show anything and nothing was checked on the Compose stack. The .NET suite was not run here: the pipeline runs it on the pull request.

## Acceptance criteria

| # | Criterion | State | Proof |
|---|---|---|---|
| 1 | Every business use case traces to at least one system use case | Met | 15 of 15 ([01](evidence/01-check.txt)) |
| 2 | Every functional requirement is covered or listed as not covered | Met | 34 of 34: 29 by a detailed use case, 5 only by one not detailed (FR-04, FR-05, FR-07, FR-08, FR-34), 0 not covered ([01](evidence/01-check.txt)) |
| 3 | The document ends with a traceability table and its counts match | Met | Section 10, compared by the script ([01](evidence/01-check.txt)); `check-artifacts.mjs` prints `SUC 19` and 0 problems ([07](evidence/07-checkers.txt)) |
| 4 | No invented usage number; estimates are labelled | Met | Every number with a unit is a rule or a setting ([04](evidence/04-numbers.txt)) |
| 5 | The owner approved the document, recorded in `docs/milestones.md` | Met in part | Registered as pending under LCA ([06](evidence/06-points-and-approval.txt)); the owner looks at #84 to #88 together after the prototype (PA-90) |

## Verification list of the plan

| Check | Result |
|---|---|
| V1 to V4 | 0 differences: business use cases 15 of 15, requirements 34 of 34 (29, 5, 0), system use cases 19 (15, 4), endpoints 17 of 17 and 3 health addresses, 59 sentences ([01](evidence/01-check.txt)) |
| V5 | Nine deliberate breaks, nine exits with 1, each naming what was changed; the untouched page exits 0 ([02](evidence/02-deliberate-breaks.txt)) |
| V6 | Table of the writer ([03](evidence/03-cards-against-code.md)); to be checked by the reviewer |
| V7, V8 | For the reviewer; the open choices named in the page are listed in [05](evidence/05-open-choices.txt) |
| V9, V10, V11 | [04](evidence/04-numbers.txt), [06](evidence/06-points-and-approval.txt) |
| V12 | References 0 broken, roadmap 0 problems, plan 0 problems, architecture 0 differences ([07](evidence/07-checkers.txt)) |
| V13 | Rendered on GitHub: [overview](evidence/08-v13-overview.png), [a long card](evidence/08-v13-card.png), [traceability](evidence/08-v13-traceability.png) |
| V14 | Only the files of the plan changed; the changed pages are valid UTF-8; no path of the machine in the evidence |
| V15 | The required checks of the pull request |

## What differs from the plan

The plan had not read the texts of #27, #41 to #43, #57, #66 and #303, and was written without the failure table of ADR 0003. After reading them:

- **The statuses of the answers to the payment provider are decided in #66**, not in #68: #66 asks for the "expected response codes". The tolerance and the confirmation that never arrives are there too.
- **ADR 0003 already answers two things the plan left open.** A second sign-up of the same person is 409 (SUC-08 E5), and a signed-in person with no registration who tries to rent is 409 (SUC-12 E13), both planned (#29). It also gives the life of the token, what signing out does, and what happens when a role is lost or the provider is down (SUC-01 A2, A3, E4, E5). What stays open is the tolerance of the clock and the status when the keys cannot be read (#28), and where the browser keeps the tokens (#32).
- **#57 asks the owner to confirm the rule of the photo**, so SUC-12 E9 and section 9 say so.
- **Signing out** (#32) is a flow of SUC-01, so that the screen items of V7 have a place.
- **Refusals the facts of the plan did not list:** the invalid `Idempotency-Key` (400, SUC-12 E1 and SUC-15 E1), the form that cannot be read (400, SUC-10 E2), the rental not found (404, SUC-13 E1).
- **Found by reading the threat model to its end:** SUC-13 did not say what the list of the rentals of another driver answers (D150; E2 and a row of section 9), SUC-01 E2 gave 401 to any request with no token although some endpoints stay public, and the row of section 9 about them now names the ones of its question 4.
- **From the review of #315:** section 3 says what repeating a registration or a photo does, which answers store nothing, and the refusals of an unknown address, method and unreadable body; SUC-08 says its duplicates hold for two requests together and for a lost answer; SUC-01 has the provider down and the change of keys (A4, E6).
- The script also checks the sentences of the alternative flows, and the three tables of section 10 against the cards.
- The evidence of V13 is three screenshots and not one.

The other texts (#27, #41 to #43, #303) do not contradict the plan.

## What was learned about the practice

The script caught what it compares: identifiers, endpoints, statuses, sentences and states. It cannot tell the order of two refusals, or that a decision record had already answered what the page called open; that came from reading the sources.

## Open

- PA-92 (the identifier of the sign-up) and PA-93 (who starts the payment), for the plans of #29, #35 and #66.
- The title of #66 calls its record ADR-0005, a number that the record of the architecture principles already has. Nothing was changed; the plan of #66 takes the next free number.
- With #27 in parallel: if it closes before this is merged, the script fails on "planned (#27)" until SUC-01 says what exists.
