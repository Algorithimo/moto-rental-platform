# Issue #3: result

## What was done

- Removed the three generated files tracked in the Domain project and the `Compile Remove` entries that hid them; removed the empty class in `Domain/Services` and the empty `ServiceExtensions`, with the `using` that pointed to its namespace.
- Retry: dropped the Polly package, which no code used, and the claim. The README now describes the hand-written loop and where it is used (decision D21).
- README: from 498 lines to 185. Every technology, rule and endpoint points to a file; the state of the project and the main divergences from the statement are said; the sample plate is valid; the link to the database diagram works. Sections that claimed completeness, readiness for production and a catalogue of design patterns were removed. It stays in Portuguese: the language of the final README belongs to #50.
- The original statement (`MotorcycleRental/docs/README.md`) no longer names the company, its form or its Swagger address; the rules are kept as written.
- `docs/diagnosis.md`: the four rows this issue resolves say so, and the references to `Program.cs` follow the line that was removed.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `git ls-files` shows no generated assembly files | `evidence/04-tracked-generated-files.txt`: 0 |
| Solution builds | `evidence/01-build-before.txt` and `evidence/02-build-after.txt`: the same four projects, 0 errors, 13 warnings in both |
| Every README claim maps to a file; no "production ready" or percentage claims | `evidence/03-readme-check.txt`: 23 paths and 8 links exist, 14 routes of the controllers equal the 14 endpoints listed, the sample plate passes the validation, no forbidden claim; `evidence/05-check-seen-failing.txt`. The percentages left are the penalty rates of the business rule. **Limit of the proof**: the script proves that each cited file exists and that the endpoints match; that each sentence describes its file correctly was checked by reading, against the diagnosis and the process model |
| No company name left in README or docs/ | `evidence/06-company-name.txt`: 0 in all tracked files |

## What changed from the plan

- The first build after the removal failed with one error: `Program.cs` imported the namespace of the empty class. The `using` was removed and the build repeated; the saved file is the second run. This is what the build comparison is for.
- One line less in `Program.cs` moved six code references of the diagnosis by one line. They were corrected and each printed line was read.
- The evidence of #1 quoted two lines that named the company; those two quotations were replaced by a note.

## Not done, and why

- `MotorcycleRental/docs/Guia_API.md` (524 lines of scenarios) was not checked against the code. The README says so where it links to it. It names no company.
- `MotorcycleRental.Api.http` still calls a `/weatherforecast` route that does not exist. It is outside the list of the issue; removing it is proposed to the owner.
- The steps to run locally were checked by reading, not by running; the README says so. They are run in #11.
- The company name remains in the git history and in the address of the old fork. Removing it from history would rewrite every commit; not proposed.

## Decisions taken under the standing instruction

- D21: drop the unused Polly package and the claim; keep the hand-written loop until a test asks for a change.

## What was learned about the practice (build comparison)

- Comparing the build before and after caught a break that reading the diff had not: an import of a namespace that only the removed file declared.
- Removing a line from a file that the documents cite by line moves every later reference. The reference checker says a line exists, not that it is the right one, so the printed lines have to be read.
