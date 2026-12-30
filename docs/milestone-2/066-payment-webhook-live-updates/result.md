# Result of #66: ADR 0012, payment confirmed by a signed event, and live updates

## What was done

[ADR 0012](../../adr/0012-payment-events-and-live-updates.md), and the pages that waited for it. Nothing of it is built: no file of `MotorcycleRental/`, `infra/` or `.github/` changed. No request can show this change; the proof is the verification list of the [plan](plan.md).

## Acceptance criteria

| Criterion | State | Where |
|---|---|---|
| The record states the stories, the options with the good and bad of each, the decision and its cost | met | Record, "Context and problem", "Options considered", "Decision", "Consequences", "Pros and cons" |
| Every claim about a cloud service links to the official page consulted, with the date | met | Record; [links opened](evidence/02-links-opened.txt) |
| The record says plainly that the payment provider is a simulator | met | First sentence of the record |

PA-104 (a rental never paid) and PA-105 (more is built than anything measured asks for) stay open; the record follows the recommended option of each. They change no criterion.

Decided later, by the owner on 2026-12-30: PA-104 and PA-105 (the screens first ask from time to time, then are told by the channel and keep asking as a reserve); the record says it in its last section.

## Verification

| Lines | Result | Evidence |
|---|---|---|
| V1, V3, V5, V7 to V10 | as expected | [outputs](evidence/03-v1-v3-v5-v7-v8-v9-v10.txt) |
| V2, V6, V11 | read, no difference | [notes](evidence/07-v2-v6-v9-v11-read.txt) |
| V4 | 31 links answered 200 | [links](evidence/02-links-opened.txt) |
| V12 | 0 differences in the five checkers | [outputs](evidence/04-v12-checkers-of-pages.txt) |
| V13 | 0 problems, 0 broken | [outputs](evidence/05-v13-checkers-of-repository.txt) |
| V14 | seen failing: `planned issues: #66 is closed`, exit 1 | [output](evidence/06-v14-seen-failing.txt) |
| V15, V17 | empty; exit 0 | [outputs](evidence/08-v15-v17.txt) |
| V16, V18 | the search before the push found no line; the six checks are the ones of the pull request | the pull request |

## What differs from the plan

- The record says that the page of SignalR recommends Azure SignalR Service for apps hosted on Azure, which counts against the choice, and keeps it as a question for the migration. It also says that the same page recommends the Redis backplane for an app on its own infrastructure.
- The sentence about an empty list of origins says why #69 has to test it: ASP.NET Core lets every origin in by default.
- The pages say "as ADR 0012 decides" where "decided in #66" would have been caught by V10.
- The record cites only the date each page was read, not the date the page shows: for some pages the two readings gave different dates.
- Task T68 in the progress page: T67 was left to #29, in progress at the same time. The gap is deliberate if #29 takes T67.
- The choice that changed during planning: between processes, a table of changes and not `LISTEN` and `NOTIFY`, because commits that notified wait for each other.

## Sent back by the review

The review refused commit `c1c88e2` of pull request 322 with four corrections of text.

| Refused | What changed |
|---|---|
| Each instance of the API reading a table every second is work in the background, against D91, and the record said the outbox works the same way | The record says it is an exception and why it fits, in the decision and as a "Bad"; D210 and PA-105 carry it; the sentence about the outbox is corrected |
| A good signature with a body that cannot be read answered 400, against the rule of the answers | 204, nothing stored, an Error in the log; the table of the plan too |
| "Azure SignalR Service exists only in the cloud" | Microsoft has a local emulator, for serverless only; said with its link and date |
| It was not said where the reading starts, nor what happens to the table with nobody connected | Both said, as an accepted limit, and in the text for #69 |

Cause of the first: the plan did not compare the choice with D91. Also added: the row of a good event of a `Refused` charge, the two dates of the sources, and more in the texts for #67 and #69. `docs/architecture.md` keeps "none decided": it is said of the paths, which the record does not decide.

## What was learned about the practice

The list of failures (F1 to F29) written before the code gives each following issue its tests, and showed two flows with no use case: a charge refused for good and an event with another amount (#320 and #68 write them).

## Texts for the issues

- **#66**, after "Approach": "Plan: docs/milestone-2/066-payment-webhook-live-updates/plan.md. Record: docs/adr/0012-payment-events-and-live-updates.md."
- **#67:** "By ADR 0012: the charge is `PUT /charges/{rentalId}`; a repeat with the same amount answers 200, with another amount 409, and when the charge was confirmed and its event is not on its way the event is sent again with the same id; a test control makes it refuse for good (422). The controls ask for a secret of their own. The time in the signature is the one of the attempt. The id of an event has no full stop. The secret of the events is `whsec_` and 24 to 64 random bytes in base64, made by `init-env.sh`. Decide whether the simulator keeps its charges when it restarts: F6 and F18 of the record lean on it."
- **#68:** "By ADR 0012: the states, the answers and the 5 minutes; a tolerance of zero is refused at the start and never turns the check off. The change of state stores its row of the table of changes, once #69 has made the table. An event with another amount than the one due changes nothing and needs a flow (SUC-17) and a case."
- **#320:** "By ADR 0012: only 422 ends the attempts; one hour after it was accepted, and each hour after, a charge with no confirmation is asked for again. A charge refused for good needs a flow (SUC-16) and a case."
- **#69:** "By ADR 0012: one address for each role, over WebSocket only; each change is a row stored with its fact, read every second by each instance, with no trip more in the creation of a rental. Tested: two instances; the worker as the origin of a notification; rows committed out of order; a slow screen that does not hold the others; the connection that ends with its token; the token in no log, in Development too; an `Origin` that is not ours refused, with an empty list too. The reading is an exception to D91: the first round of an instance, and the first after nobody was connected, start a minute before now; with nobody connected nothing is removed, and the next round removes the old rows in a command apart from the reading. `TokenAuthentication.cs` returns before waiting for the keys when there is no `Authorization` header, so F22 asks to change that; `paymentChanged` to the driver alone asks for an `IUserIdProvider` by the `sub`, because `MapInboundClaims` is false."
- **#70:** "By ADR 0012: the page opens the connection again with no end, also after a first failure or a close by the server, with a new token, and reads the state after each opening. A payment can be refused for good; the prototype has no such state. The screen decides when a confirmation is late."
