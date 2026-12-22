# Issue #4: plan

## Practice

Characterization (golden master), as named in the issue: with no test suite, record what the system does on representative requests, make the change, and compare. It detects change; it does not prove that the recorded behaviour is right.

The alternative was to wait for the tests of #5 to #8 and upgrade after them. It was not taken because those tests are better written once, on the supported runtime, and because the upgrade blocks the container image (#11).

## What is recorded, before and after

`run.sh` starts the API from the build of one target framework against an empty database and saves:

| File | Content |
|---|---|
| `*-responses.json` | Status, content type and body of 35 steps (`scenario.mjs`): every route, with its refusals. Identifiers and timestamps are replaced by stable marks, dates by their distance from today |
| `*-database.txt` | Events stored by the consumer, per year; rows per table |
| `*-schema.sql` | The schema the API creates at start in Development |
| `*-schema-migrations.sql`, `*-migrations.txt` | The schema the migration creates, and whether the tool sees a pending model change |
| `*-no-broker.txt` | What happens when the broker cannot be reached |

## Verification list

| # | Check | Expected |
|---|---|---|
| 1 | Support dates read on the official page | Noted in the pull request |
| 2 | Breaking-change notes of each updated major read | What applies is listed with how it was checked |
| 3 | `dotnet build --no-incremental` on net10.0 | 0 errors |
| 4 | `diff` of each recorded file, before against after | No difference in responses, rows and schema |
| 5 | README prerequisites | State .NET 10 |
