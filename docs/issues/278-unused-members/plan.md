Approach: verification

# Plan of #278: remove from the interfaces the members nobody calls

## Practice

Verification by characterization. No behaviour changes and no logic is written, so no scenario and no new test: the
existing suite and the recorded answers of the API (scenario of #4) are the proof, run on `main` and on the branch.

## Alternatives considered

- **Test first (`tdd`)**: there is no behaviour to ask for; a test that a member is absent would only repeat the
  compiler.
- **An architecture test that refuses a member with no caller**: it needs a call graph of the assemblies, and nobody
  asked for a rule of structure. Not chosen.
- **A coverage report to find dead code**: the list is already in the issue; a search for each member and the compiler
  are enough.

## Verification list

| # | Check | Expected |
|---|---|---|
| V1 | Search of `src/` and `tests/` for each member of the issue, before (every caller) and after | after: no declaration, implementation or double, or the recorded reason it stayed |
| V2 | `dotnet test MotorcycleRental/MotorcycleRental.sln` | 0 failures; 559 unit and 538 integration, any difference explained test by test |
| V3 | API and worker started on the branch (the characterization starts both) | both serve: the scenario answers as on `main`, the worker stores the notification |
| V4 | `dotnet ef migrations has-pending-model-changes`; `git diff` of the migrations | no pending change, no new migration |
| V5 | Characterization on `main` and on the branch, on containers made for the run and removed after it | responses, rows, schema and start with no broker identical |
| V6 | `check-references.mjs` read against the text, `check-artifacts.mjs`, `check-roadmap.mjs` | 0 broken references, 0 problems |
