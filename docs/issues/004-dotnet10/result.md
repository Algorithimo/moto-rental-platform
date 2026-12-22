# Issue #4: result

## What was done

- The four projects target `net10.0`. `global.json` at the root pins the SDK to 10.0.x (`10.0.100` with roll-forward to the latest feature band).
- Packages: Microsoft.AspNetCore.OpenApi, EF Core (with Design and Tools) and every Microsoft.Extensions.* to 10.0.16, which also ends the mix of 8.x and 9.x; the Npgsql provider to 10.0.4; Swashbuckle.AspNetCore from 6.9.0 to 10.3.1. No source file needed a change.
- The README states .NET 10 and what was actually run.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| `dotnet build` succeeds with zero errors on net10.0 | `evidence/00-comparison.txt`: 0 errors, 13 warnings, as before |
| The API starts and the motorcycle, driver and rental endpoints answer as before | `evidence/00-comparison.txt`: the 35 steps, the rows, the schema and the start with no broker are identical in `before-*` and `after-*` |
| README prerequisites state .NET 10 | `README.md`, "Como rodar localmente" |

Support dates and the breaking-change notes read: `evidence/01-sources.txt`.

## What changed from the plan

- The issue asks for "the manual scenario in the README". The scenario was written as a script instead, so that it can be repeated and compared by `diff`; it stays in the folder and is listed under "Commands".
- Added to the record: the schema, the migration path and the start with no broker. The last one was a conclusion of the diagnosis reached by reading; it is now observed, and it was right.

## Limits of this proof

- Identical output on 35 steps says the upgrade changed nothing that these steps see. It says nothing about concurrency, load or the paths the steps do not take.
- The comparison was not seen failing, because nothing differed. What was seen is that the marks hide only identifiers, timestamps and relative dates: amounts, messages and status codes are compared as they are.
- Both builds ran on the same machine and SDK; no clean machine was used.

## Found while running, for the owner (nothing changed)

1. Creating a motorcycle, a driver or a rental answers 200, not 201. The scenario guide says 201. Proposal: decide with the API tests of #7 which is right against the statement.
2. `Microsoft.AspNetCore.OpenApi` is referenced and not used (the document comes from Swashbuckle). Proposal: remove it in #15, where startup is reworked.
3. Serilog and FluentValidation were not updated: they are outside the list of the issue and work unchanged; #10 (Dependabot) will propose their updates.
4. The `dotnet-ef` tool on this machine is 9.0.8 and warns that it is older than the runtime. It works; updating it is a local step for the owner.
5. The temporary storage writes under the folder the API is started from. The folder is now ignored by git, so a photo cannot be committed by accident.

## What was learned about the practice (characterization)

- Writing the scenario was most of the work, and the upgrade itself was a change of version numbers. The value of the record is that the next risky change (#15, #64) can reuse it.
- The marks decide what the comparison is blind to. Replacing dates by their distance from today kept the price rules comparable across days.
- A golden master records the defects too: the early return, the photo accepted by name and the answer 200 on creation are all in the file as "expected". It must not be read as a specification.
