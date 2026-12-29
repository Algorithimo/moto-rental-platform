# Plan of #273: record the end of Milestone 1

Approach: verification

## Practice

Derived artifact with traceability: each statement of the record comes from an issue, a test or a file, and the counts are checked by script. The practice named by the issue was assessed and is kept.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Write the review from the notes of the tasks | A note is a claim of who wrote it; a statement that was not checked would enter a public page |
| Generate the whole record by script | The reasons of a rating and of a deferral are judgements; only the lists and counts can be compared |

The sentence of the refusal is the only code: its test is changed first and seen failing.

## Verification list

| # | Check | Expected |
|---|---|---|
| V1 | The issues of the review against the issues of milestone 2 of GitHub, by script | Same numbers, same state |
| V2 | Each test cited by the table of requirements against the files of the tests and the results of the run, by script | All exist and passed |
| V3 | Each row of an open risk read against the code on the branch | A rating and a reason dated 2026-12-29, no false statement |
| V4 | Versions: `dotnet list package --outdated`, the registries of the images, the releases of the actions | Each listed with its source and its jump; none applied |
| V5 | The checklist of `CLAUDE.md` holds the rule of the criterion met in part, once | One line |
| V6 | The tests of the refusal with the new sentence, before and after the code | Red with the old sentence, green after; 409 for a rental in progress and for a late one |
| V7 | The document of the API says how a date ending in `Z` is read, test first | Red, then green |
| V8 | PA-64 on the development stack, without stopping, recreating or changing the data of its containers | Each part met, or open with its reason |
| V9 | Characterization before and after the sentence, against containers made for the run and removed | No difference |
| V10 | `node docs/tools/check-artifacts.mjs` and the reference checker on each page that cites a changed file or was edited | 0 problems |
| V11 | `dotnet test MotorcycleRental/MotorcycleRental.sln` | 548 unit and 523 integration or more, 0 failures |
| V12 | The new sentence at the public URL | Pending until the merge deploys it; seen on 2026-12-29 (`result.md`) |
