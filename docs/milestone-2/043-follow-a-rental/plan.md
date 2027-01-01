# Plan of #43: follow one rental end to end

Approach: verification

Issue: [#43](https://github.com/Algorithimo/moto-rental-platform/issues/43). It depends on #42, which is closed. The deliverable is a page, checked on the local stack. One part is code (PA-131, decided by the owner on 2026-12-30), and it has a test plan of its own.

## Practice

Documentation by reader need (Diataxis). The page is a **how-to guide**: its reader operates the system, has just done an operation and wants to see it. It is not a tutorial, because it teaches nothing by itself, and not an explanation, because why the traces are as they are is in ADR 0005, ADR 0008 and D261. The metrics are a reference table at the end of the same page, apart from the steps, so that the steps stay short.

## How it is today

| Subject | Today |
|---|---|
| A saved query | The dashboard of the local stack (Aspire 17.0.1) saves none |
| An id of a rental or of a motorcycle in a trace | None, on purpose (D261): it does not change |
| The id and the trace together | In the logs of `api` and `worker`, in the same line |

So the saved query is a small versioned script, `MotorcycleRental/follow.sh <id>`, beside `get-token.sh`: it reads `docker compose logs api worker`, finds the traces of the lines that have the id, and prints each one in the order of time, with its lines and its address in the dashboard. The id has to have the form of a GUID before it is used. The script neither opens nor prints `.env`; `docker compose` loads it by itself and fails without it.

## Alternatives considered

| Option | Why not |
|---|---|
| The id as an attribute of the spans, searched in the dashboard | Undoes D261: an identifier of a record would leave in every trace |
| The steps by hand, with `docker compose logs` and a search | It is not a saved query, and a rental has several traces to put in order |
| A tutorial that creates a rental step by step | The reader of the criterion has already performed the operation |
| Two pages, the steps and the metrics | The table of the metrics is short, and one address is easier to link |

## Verification list

| # | Check | Expected |
|---|---|---|
| V1 | On a disposable copy of the stack (project `i43`): a motorcycle, a driver with photo, a rental, its return, the charge and its confirmation | Every operation answers as the API says; the rental ends paid |
| V2 | `bash follow.sh <rental id>` and `bash follow.sh <motorcycle id>`, and the script with an id that is not one | One block for each trace, in the order of time, with its address; the wrong id is refused before any command |
| V3 | Each step of the page done as written, output kept in `evidence/` | The reader reaches the trace of the operation (first criterion) |
| V4 | A trace opened in the dashboard and photographed; the picture read | A real trace of the local stack (second criterion) |
| V5 | Each metric of the table looked for in the dashboard | Seen with the exact name |
| V6 | `bash evidence/check-follow.sh` (the script with a `docker` of the test in the `PATH`) | Passes, and fails with the script changed on purpose |
| V7 | Build with `-warnaserror`, `dotnet format`, the whole suite, the checkers of the guides | Green |

## Test plan (TDD)

PA-131: `/health/charges` also says how many charges the provider accepted and nobody confirmed, and for how many seconds the oldest of them has waited since it was accepted: `unconfirmed` and `oldestUnconfirmedAgeSeconds`. Only numbers. No migration: both come from columns that exist. Integration tests, in `ChargeStateEndpointTests`, against the real database.

| # | Test | First red |
|---|---|---|
| 1 | The existing test, with the two fields: accepted and then failing counts as unconfirmed; never accepted and refused do not; with no charge both are 0; the age is from the acceptance | The answer has no such fields |
| 2 | A charge accepted and then paid, and one accepted and then refused, stop being counted | Seen red by dropping the status from the filter |
| 3 | A charge accepted again keeps the age of the first time | The age is the one of the last acceptance |

Test 3 asks for a choice (D278): `AcceptedAt` was rewritten each time the charge was asked again, one hour later by default, so the age would never pass about an hour and a charge stuck for days would look new. The column now keeps the first acceptance. Nothing else read its value.

## Out of this issue

- Alerting.
- Any new attribute of a trace, and who opens the view once it is published (TM-56, #308).
- PA-134, PA-135 and PA-141 wait for the owner and stay as they are.
