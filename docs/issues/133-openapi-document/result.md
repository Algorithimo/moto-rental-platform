# Issue #133: result

State on 2026-12-27: the document of the API describes every operation, field and answer, and the tests keep it so. Two
criteria of the issue are still open (items 13 and 14 of the plan).

## What was done

- The comments of the actions, requests, answers and enumerations are published; the numbers of the business and of the
  settings are filled in from the code.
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
| A new session of the client agent no longer reports them as missing | Open: item 13 |
| Verified at the public URL | Open: item 14 |

Run again on 2026-12-27, on the branch rebased on `main` (no conflict): build with `--no-incremental`, 0 errors and 16
warnings; 418 unit and 349 integration tests pass (`main`: 418 and 313); references of the diagnosis (98), the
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

## What is still open

- Item 13, the session of the client agent: it needs the credential of the provider, which stays with the owner.
- Item 14, the document at the public URL: only after the merge and the deploy.

## What was learned about the practice

Verification of a document for a reader can be written largely as tests: that every part is described, that each rule
appears where it is met and that each example is accepted. They were seen failing, and then broken on purpose
([evidence/08](evidence/08-broken-on-purpose.txt)). The test of the rules knows only the rules listed in it: it passed
while half of BR-08 was missing. Whether a reader understands the text is not proved by a test; that is item 13.
