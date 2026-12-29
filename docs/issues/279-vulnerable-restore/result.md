# Result of #279: the pipeline fails on a package with a known vulnerability, also a transitive one

Approach: verification. Plan in [plan.md](plan.md).

## What was done

- `MotorcycleRental/Directory.Build.props`: with `AuditAsError=true`, `NU1900` to `NU1905` are errors; the exceptions live there, none today.
- `.github/workflows/ci.yml`: the step "Restore" passes the property. `gate.yml`, the ruleset and the Dockerfile are unchanged.
- The way out: ["When an advisory stops the pipeline"](../../guide/cloud.md#when-an-advisory-stops-the-pipeline), with a pointer in `CLAUDE.md`.
- Decisions D161 to D163, RK-21 (register 1.32), PA-76.

## Acceptance criteria

| Criterion | Result | Proof |
|---|---|---|
| A vulnerable direct package fails in the restore, package and advisory named | Met: `NU1903`, `Newtonsoft.Json` 12.0.3, GHSA-5crp-9r3c-p9vr | #290 in [03](evidence/03-pipeline.txt) |
| The same with a package with no advisory that brings one | Met: `Newtonsoft.Json.Bson` 1.0.2 brings `Newtonsoft.Json` 12.0.1; the brought one is named, not the one that brings it (`dotnet nuget why` tells) | #291 in 03; V3 in [01](evidence/01-local.txt) |
| An exception lets one advisory pass and refuses another; not merged | Met: alone, "Build and test" is green (#292); with `log4net` 2.0.8 only its advisories are named (#293). Both were closed | 03 |
| `main` passes with no exception | Met: no exception exists | V1 in 01; the pipeline of this pull request |
| A restore that could not read the advisories says so; what then is decided | Met: `NU1900` and `NU1905` name the source, and the restore fails (D162) | #294 in 03; V5 in 01 |
| A local restore and build work as before | Met: restore with no audit message, build 0 errors and 16 warnings; with a vulnerable package, warnings only | [04](evidence/04-local-build-and-tests.txt); V6 in 01 |
| The publication by hand of an image in the registry does not depend on this restore | Met: written; `deploy.yml` with a tag only finds and deploys the image | the cloud guide |
| RK-21 and the list of decisions say what changed since #204 | Met | `risk-analysis.md`, `milestones.md` (D161) |

## What the samples showed besides

- "Container smoke test" stayed green in all five: the build of the image restores without the property and only warns (D163).
- The gate and the restore do not see the same things: #291 passed the gate and failed the restore; #292 passed the restore and was refused by the gate, which does not read the exceptions of the restore. An exception of the gate is the input `allow-ghsas` of its action, which `gate.yml` does not have: it would have to be added.

## What differs from the plan

- The first push did not change `ci.yml`: the edit of the step did not land, and the local proofs, which pass the property by hand, could not tell. The samples did: "Build and test" was green with only the warning. That run is kept as the "before" ([02](evidence/02-before.txt)), the step was fixed and the five samples run again.
- V3 was first tried in the unit tests, where another package brings a newer `Newtonsoft.Json`, so nothing was reported; it was run again in the worker. That first try was not saved in `evidence/`.

## What changes for who calls the public URL

Nothing: no code, package or image of the API changed, so the characterization of #4 was not run and no request can show this change. The deploy after the merge still has to pass.

## Not covered

The .NET tools and the base images are not audited (PA-76). Nothing checks the date of an exception. When the restore fails, the step of the coverage report, which runs even so, fails after it; the first red step is the one to read.

## What was learned

A setting of the pipeline is proven only in the pipeline: a local run with the same flag proves the flag, not that the workflow passes it.
