# Result of #273: the record of the end of Milestone 1

The review, the tests per requirement, the risks rated again and the new versions are in [milestones.md](../../milestones.md) and [risk-analysis.md](../../risk-analysis.md). The refusal of a return dated before today now ends in "Send today's date". The decision to close the milestone and to start Milestone 2 is the owner's and is pending.

| Acceptance criterion | State | Proof |
|---|---|---|
| The review names every issue and matches GitHub (54 closed, 16 open and #273) | Met | `evidence/05-checks.txt` |
| Each requirement delivered has its tests named, and each exists and passed | Met; FR-13 is partial in the product, and three non-functional ones have no automated test, told as such | `evidence/05-checks.txt` |
| Every open risk has a rating with a reason dated 2026-12-29, no false statement in its row | Met; the ratings are to be confirmed by the owner (D148) | register, section 6; each row was read, and `check-artifacts.mjs` checks the counts, not the sentences |
| The versions are listed with their source | Met | milestones.md |
| The rule of the criterion met in part is in `CLAUDE.md`, once | Met | checklist before merging |
| 409 with the new sentence, rental in progress and late; test seen failing before | Met | `evidence/01-red.txt`, `02-suite.txt` |
| Each part of PA-64 met, or open with its reason | Met: ports at `localhost` and at the network addresses checked; three parts stay open | `evidence/04-pa64-real-stack.txt` |
| Checkers at 0 problems and the whole suite green | Met: 548 unit, 524 integration | `evidence/05-checks.txt`, `06-final-suite.txt` |
| The new sentence is seen at the public URL | Met for a rental in progress (2026-12-29, merge c1c510b); no rental already late exists there, so that case is proved by the tests only | `evidence/07-public-url.txt` |

## Different from the plan and the issue

- The sentence about a date with an offset is in the description of `ApiDocument.cs`, not in an XML comment; it gained "One that ends in "Z" is read as the day written", with a test seen failing.
- The limits of the final review were not written down when it was made, so the page says that.
- The exploratory session of the client agent was not repeated before this close; it needs the credential of the owner. Recorded in the review.
- Lowering the probability of the mitigated risks moved them down: 7 high, 19 medium and 13 low, against 17, 16 and 6. RK-15 and RK-30 are high because both are true today (#281, #275).
- The section of #268 in the progress page was also numbered T47; it is now T48.
- The development database holds 7 of the 8 migrations (the index of #268 is missing). Nothing was applied to it.

- #274 to #282 were created while the record was written. #274 to #281 are in the review; none of them is in `roadmap.html` or `roadmap.md` yet: the owner asked for them to be registered by the first pull request after this one, which postpones none of them.
- The first review refused the record for three points: the new issues, the reason of RK-30 and requirements missing from the table of tests.

## What was learned about the practice

Comparing the lists of the page with GitHub and with the results of the run by script is cheap and catches what reading does not. A script cannot tell whether a sentence of a risk is still true; that took reading each row.

## Verification at the public URL

On 2026-12-29, after the deploy of the merge of pull request #283 (c1c510b): a return dated the day before, after the start, answered 409 "Return date cannot be before today. Send today's date" and left the rental as it was; the return of the day completed it. The published document holds the sentence about "Z" (`evidence/07-public-url.txt`).
