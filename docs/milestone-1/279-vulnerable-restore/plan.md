# Plan of #279: fail the pipeline on a package with a known vulnerability, also a transitive one

Approach: verification

## Practice

Verification: a setting of the pipeline, proven by seeing it fail and pass, first locally with the exact command and then on sample pull requests that are never merged. There is no logic to unit test and no behaviour a client of the API perceives.

How it is today, read at 6cbf92a: the restore of `ci.yml` prints `NU1901` to `NU1904` as warnings and passes; SDK 10 already audits transitive packages (`NuGetAuditMode` is `all` for `net10.0`), and the level reported is `low`, the lowest. The gate (`gate.yml`) sees only the direct packages a change adds (RK-21).

## Alternatives considered

| Choice | Chosen, and why | Not chosen |
|---|---|---|
| Where the warnings become errors (D161) | `MotorcycleRental/Directory.Build.props`, only when the property `AuditAsError` is `true`, which the step "Restore" of `ci.yml` passes. It adds to `WarningsAsErrors`, so what the SDK already lists stays; a local restore does not pass it; an exception lives in the same file | `-p:WarningsAsErrors=...` on the command line: it replaces the list of the SDK instead of adding to it. `-warnaserror`: every other warning too. A job of its own: a new required check and a change of the ruleset, which this issue may not touch |
| Advisories that could not be read (D162) | The restore fails: `NU1900` and `NU1905` are in the same list. A check that read nothing does not pass, as the secret scan of the gate. The way out is to run the job again | Pass and only print the warning: an unaudited change would merge, and reach the published environment, with a green check |
| The build of the image (D163) | Unchanged: it restores without the property, so an advisory published between the pipeline and the deploy does not stop a deploy halfway | Fail there too: the pipeline already refused before the deploy starts |

## Verification list

| # | Command or action | Expected |
|---|---|---|
| V1 | `dotnet restore MotorcycleRental/MotorcycleRental.sln -p:AuditAsError=true` on the branch | Exit 0, no exception |
| V2 | The same with a vulnerable direct package | Exit 1, `error NU190x` naming package and advisory |
| V3 | The same with a package that only brings a vulnerable one, in a test project | Exit 1, the brought package and the advisory named |
| V4 | An exception for one advisory, alone and then with a second vulnerable package | Exit 0; then exit 1 naming only the second |
| V5 | The same with an audit source that does not answer | Exit 1, `error NU1900` |
| V6 | `dotnet restore` and `dotnet build` with no property, with a vulnerable package | Warnings only, exit 0, as before |
| V7 | V2 to V5 as sample pull requests | "Build and test" red or green as above; what "Container smoke test" does is observed; each is closed and its branch deleted |
| V8 | The whole suite and the checkers, on the pull request | Green |
