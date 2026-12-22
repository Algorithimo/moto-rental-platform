# Issue #10: result

## What was done

- `.github/dependabot.yml`: weekly version updates for NuGet, the .NET SDK, GitHub Actions and the images of the Compose file; minor and patch updates grouped.
- `.github/workflows/codeql.yml`: CodeQL for C# (from source) and for the workflows, on pull requests, pushes to `main` and weekly; action pinned to a commit.
- Secret scanning and push protection were already on; nothing was changed in the settings of the repository.

## Verification list

| # | Check | Result |
|---|---|---|
| 1 | Secret scanning and push protection are on | `evidence/01-secret-scanning-state.txt`: both "enabled" |
| 2 | CodeQL runs on the pull request | `evidence/02-after-merge.txt`: "Analyze (csharp)" and "Analyze (actions)" passed on #111 |
| 3 | CodeQL results reach the Security tab | Same file: analyses of `refs/heads/main` for both languages; 5 results for C#, 0 for the workflows |
| 4 | Dependabot reads the file | Same file: four update runs on `main` and four pull requests opened within minutes |

## What changed from the plan

- After the first run, the .NET SDK entry ignores major versions: Dependabot proposed .NET 11, and the LTS line is a decision of #4.
- Two pull requests instead of one: checks 3 and 4 only exist after the files are on `main`.

## For the owner (nothing changed, nothing merged)

1. **Five CodeQL alerts, all "log forging", medium:** values that come from the request are written to the log as they arrive (`RequestLoggingMiddleware`, four places; `DriverService`, one). Fixing alerts is out of scope here. Not in the risk register; proposed as a new issue.
2. **Four pull requests of Dependabot are open and were left alone:** #112 (.NET SDK 11, now ignored by the configuration: to close), #113 (PostgreSQL 16 to 19 in the Compose file: a major version of the database, a decision), #114 (three minor or patch NuGet updates) and #116 (FluentValidation, a major). Each merge is yours, or mine if you say so.
3. Dependabot **alerts** for known vulnerabilities, and its security updates, are off in the settings of the repository. The issue did not ask for them; they are one switch each.

## Decisions taken under the standing instruction

D39 and D40 in `docs/milestones.md`.

## What was learned about the practice

- Reading the state first avoided a change: two of the three things asked were already on.
- The first run of an automation is part of its smoke test. It showed a proposal (a new major of the SDK) that contradicted a decision, and the configuration was corrected the same hour.
