# Issue #1: plan

## Practice

Gap analysis, the practice named in the issue and confirmed by the repository owner on 2026-12-21. For each step of the happy path the document states what the goal needs, what the code does today and the gap between the two, and every statement points to a file and line.

Alternatives considered at the start of the milestone: a characterization test suite (it proves behaviour by running it, but it is code and belongs to #5 to #8) and an architecture review by checklist (it covers structure, not the happy path).

## What "checked" means here

Each claim is one of three kinds, and the document says which:

- **Read**: the code was opened and the line is cited. This is the default.
- **Run**: a command was executed; its output is in `evidence/`.
- **Not verified**: stated as such, with what would verify it.

Nothing was started (API, broker or database), so behaviour at run time is "read", not "run".

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | The document covers the six steps | `grep -c "^## Step" docs/diagnosis.md` | 6 |
| 2 | Every reference `path:line` points to an existing file and line | `node docs/issues/001-diagnosis/check-references.mjs` | exit code 0, every reference printed with the line it points to |
| 3 | The cited lines say what the document says | Read the output of check 2 against the text | No mismatch |
| 4 | No usage number or unmeasured result | Read the document; search for digits followed by "%" or "users" | Only percentages that are business rules in the code |
| 5 | The defects named in the issue are recorded | Search for: authentication, RabbitMQ, storage, step-4 endpoints, return date | All five present |
| 6 | The scenario is declared fiction | Search for "fiction" | Present in the introduction |
| 7 | The solution still builds (nothing else was touched) | `dotnet build MotorcycleRental/MotorcycleRental.sln --no-incremental` | 0 errors |
