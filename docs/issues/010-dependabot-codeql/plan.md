# Issue #10: plan

## Triage

Label `verification`, practice smoke test: configuration and repository features. The plan is a list of checks.

## What is built

- `.github/dependabot.yml`: weekly version updates for NuGet packages (the projects and the tool manifest), the .NET SDK of `global.json`, the GitHub Actions of the workflows and the images of the Compose file. The `docker` ecosystem (Dockerfiles) is added by #11, when the first Dockerfile exists.
- `.github/workflows/codeql.yml`: CodeQL for C# (from source, no build) and for the workflows, on pull requests, on pushes to `main` and weekly.
- Secret scanning and push protection: read first; changed only if off.

## Verification list

| # | Check | Command or place | Expected |
|---|---|---|---|
| 1 | Secret scanning and push protection are on | `gh api repos/<repo> -q .security_and_analysis` | Both "enabled" |
| 2 | CodeQL runs on the pull request | `gh pr checks` | Two "Analyze" checks pass |
| 3 | CodeQL results reach the Security tab | After the merge: `gh api repos/<repo>/code-scanning/analyses` | Analyses for `refs/heads/main`, for csharp and actions |
| 4 | Dependabot reads the file | After the merge: pull requests opened by Dependabot, or none because nothing is outdated | Pull requests listed, or an explicit "no updates" |

## Learning note

- **Practice:** smoke test of repository automation.
- **Alternative: the default setup of CodeQL (a repository setting).** Not chosen: a workflow file is versioned, reviewed and pinned like the rest of the pipeline.
- **Alternative: daily updates, one pull request per package.** Not chosen: for one person that is noise; weekly and grouped keeps the reading small.

Sources: the options reference of Dependabot and the page on CodeQL for compiled languages, GitHub Docs, read on 2026-12-22 (the ecosystems `nuget`, `dotnet-sdk`, `github-actions`, `docker-compose`; `directories` with wildcards; `groups` with `update-types`; `build-mode: none` for C#).
