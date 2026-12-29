# Issue #133: result

State on 2026-12-27: the document of the API describes every operation, field and answer, and the tests keep it so. The
document at the public URL is the one of the evidence.

## What was done

- The comments of the actions, requests, answers and enumerations are published. Only what `OpenApi/DocumentFacts` names is
  filled in from the code: plans and prices, photo formats, sizes, the page size, the notified year, the time zone and the
  date of the examples. The ages (18, 100), the lengths of texts, the digits of the company number and of the licence
  (14, 11) and the year 1900 are text in the comments: a validator that changes one leaves the document wrong with every
  test of the document green, so the comment changes with it.
- Required fields are asked of the validators; every success and refusal has a schema; every JSON request has an example
  the API accepts.
- `ApiDocumentTests` is new and `EveryEndpointTests` now states the status codes of each of the 17 operations (it listed 8)
  and proves the 413 and the 429. No test was removed or skipped.
- The counts before and after are in [evidence/09-counts.md](evidence/09-counts.md).

## Proof

| Criterion of the issue | State |
|---|---|
| Every endpoint, request field and answer has a description; required fields are marked | Met: items 1, 4 and 8 of the plan |
| The rules are stated in the document | Met: item 2 |
| A new session of the client agent no longer reports them as missing | Met: item 13, [evidence/15](evidence/15-client-session.md) |
| Verified at the public URL | Met: item 14, [evidence/17](evidence/17-public-url.txt) |

Run again on 2026-12-27, on the branch rebased on `main` (no conflict): build with `--no-incremental`, 0 errors and 16
warnings; 420 unit and 352 integration tests pass (`main`: 418 and 313); references of the diagnosis (98), the
requirements (27) and the process (28), 0 broken; `check-artifacts.mjs`, 0 problems; `check-plan.mjs` on the plan,
0 problems.

Not run again: the characterization (item 10) and the published output and image (item 11). Their evidence is from the
branch before the rebase, and `main` changed nothing under `MotorcycleRental/` since the commit they compare with. The
smoke test of the container was not run locally; the pipeline runs it.

## What changed from the plan

- The document did not say which company number is refused (half of BR-08). The line was added after the rest, with its
  check seen failing first ([evidence/14](evidence/14-red-company-number.txt)).
- #201 reached `main` while the branch was open and asks each new plan for its form: the plan gained the line of the
  approach and the section of the alternatives.

## After the review and the client session

- An action marked `[Idempotent]` that declares no 409 broke the whole document (`KeyNotFoundException`); it now gets a 409
  about the key. Test: `IdempotencyDocumentationTests`.
- The document said what the API does not do, or left it to be guessed: request schemas said `additionalProperties: false`
  although an unknown field is ignored; the notification was "moments later" although a separate process stores it; "who may
  rent" did not say that the photo is not required. Each has a test in `ApiDocumentTests`, seen failing first.

| Finding of the session | Triage |
|---|---|
| 4.1 A return dated in the future | Dismissed: D47 |
| 4.2 and open question 7: a mistyped year is priced in millions; a date earlier than the real day of the return makes the driver pay less | A date earlier than the day the return is registered: #206, also found by the security audit of the milestone. A mistyped year (a date far ahead) stays out of it: the plan of #130 records that option as not chosen by the owner on 2026-12-22 |
| 4.3 A text file accepted as the photo | #24 |
| 4.4 A rental with no photo | The rule: #57. The text: corrected here |
| 4.5 A start date sent by the driver is ignored | Corrected here (the document) |
| 4.6 No cancellation | Dismissed: divergence 6 of [the process](../../process.md), "cancellation was never a requirement" |
| 4.7 A repeated sign-up names only the company number | Dismissed: a sign-up with several repeated fields is refused for one at a time, and telling an anonymous caller more about who is registered goes against the security audit |
| 4.8 Decimals of the amounts; the message of a broken JSON | Dismissed: no wrong amount and no wrong status |

## What is still open

- Nothing of this issue. The ages, the lengths of texts and the digits stated in the document are written by hand (PA-51 of
  [the progress record](../../roadmap-andamento.md)).

## What was learned about the practice

Verification of a document for a reader can be written largely as tests: that every part is described, that each rule
appears where it is met and that each example is accepted. They were seen failing, and then broken on purpose
([evidence/08](evidence/08-broken-on-purpose.txt)). The test of the rules knows only the rules listed in it: it passed
while half of BR-08 was missing. Whether a reader understands the text is not proved by a test; that is item 13, whose
session found what the tests did not: statements that the API does not keep.
