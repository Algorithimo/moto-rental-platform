# Issue #3: plan

## Practice

Documentation by reader need, plus a build comparison, as named in the issue. The reader of the README is someone deciding in two minutes whether the repository is what it says: every claim kept must point to a file, and what the code does not do must be said. Because files are removed, the build is run before and after and compared.

No scenario and no unit test: nothing a client of the API perceives changes.

## Decision inside the issue: retry

The issue asks to either implement retry with Polly or drop the package and the claim.

| Option | Good | Bad |
|---|---|---|
| Drop the package and the claim (chosen) | No behaviour change, which the issue puts out of scope; the README describes the loop that exists | The hand-written loop stays, retrying on any exception |
| Replace the loop with Polly | A real policy (which exceptions, backoff) | Changes behaviour without a test to ask for it; no test exists before #5 |

Chosen under the owner's standing instruction (decision D21 in `docs/milestones.md`).

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Build before and after | `dotnet build MotorcycleRental/MotorcycleRental.sln --no-incremental`, summary lines | Same four projects, 0 errors |
| 2 | No generated file tracked, no `Compile Remove` left | `git ls-files`, `git grep` | 0 |
| 3 | Every path and link of the README exists; every endpoint listed is a route and every route is listed; the sample plate passes the validation; no claim of completeness or readiness | `node docs/issues/003-clean-repository/check.mjs` | 0 problems; seen failing once |
| 4 | No company name in tracked files | Case-insensitive search of all tracked files | 0 |
| 5 | Code references of the pages still point to the right lines | `node docs/issues/001-diagnosis/check-references.mjs` for each page, lines read | 0 broken |
