# Result of #344: refuse C# code out of format or with warnings in the pipeline

## What was done

- `MotorcycleRental/.editorconfig` has the rules of C#, and `Directory.Build.props` turns on `EnforceCodeStyleInBuild` and `AnalysisLevel` `latest-recommended`.
- "Build and test" builds with `-warnaserror` and runs `dotnet format --verify-no-changes` (D263).
- The formatting is one commit, `67036761`, only `dotnet format whitespace` (81 files), listed in `.git-blame-ignore-revs` (D264).
- The build went from 15 warnings on `main`, and 1,142 with the new rules, to 0. No test was added or removed.

## The warnings, by rule (D265)

Distinct lines of a full build ([evidence](evidence/01-warning-count.txt)). "Question" is the one of the rule of decision in [plan.md](plan.md).

| Rule | Before (src, tests) | Decision | Question | After |
|---|---|---|---|---|
| CS8618 | 14, 0 | corrected (`= null!`) | 1 | 0 |
| CS8631 | 0, 1 | corrected | 1 | 0 |
| CA1000 | 4, 0 | off in `src/`: the factories of `ApiResponse<T>` | 2 | 0 |
| CA1001 | 1, 16 | corrected (`IDisposable`) | 4 | 0 |
| CA1051 | 2, 0 | corrected | 4 | 0 |
| CA1304, CA1311 | 4, 0 | 2 places with `#pragma`: a culture would change behaviour | 3 | 0 |
| CA1305 | 3, 20 | `src/`: 1 place with `#pragma` (`LogLines`, a culture would change the text of the log) and 1 corrected; `tests/`: corrected | 3, 4 | 0 |
| CA1310 | 0, 7 | corrected | 4 | 0 |
| CA1707 | 0, 911 | off in `tests/`: the names of the tests | 2 | 0 |
| CA1711 | 0, 2 | off in `tests/`: the collections of xUnit | 2 | 0 |
| CA1716 | 2, 0 | corrected (parameter `error` is now `reason`) | 4 | 0 |
| CA1725 | 2, 0 | corrected | 4 | 0 |
| CA1816 | 3, 51 | `src/`: corrected; `tests/`: `suggestion`, left out by size (PA-136) | 4, 5 | 0 |
| CA1822 | 0, 1 | `#pragma`: static would change what the test proves | 3 | 0 |
| CA1848, CA1873 | 82, 2 | off: decided in the plan, before the count | - | 0 |
| CA1859 | 0, 7 | corrected | 4 | 0 |
| CA1861 | 0, 2 | corrected | 4 | 0 |
| CA1869 | 2, 0 | corrected | 4 | 0 |
| CA2201 | 0, 1 | `#pragma`: the test is about that exception | 3 | 0 |
| CA2254 | 2, 0 | `#pragma`: the text of the log would change | 3 | 0 |
| IDE0036, 0040, 0044, 0051, 0052 | 0, 0 | on, as warnings | - | 0 |

About 90 places were edited by hand, below the limit of 150.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| `dotnet format --verify-no-changes` ends with 0 on `main` | in part: 0 on the branch and in the pipeline; `main` is seen after the merge (V21) | [04](evidence/04-build-and-format.txt), [08](evidence/08-pipeline.txt) |
| A file out of format, a compiler warning and an analyzer warning turn "Build and test" red, one at a time | met | [07](evidence/07-samples.txt) |
| 0 warnings in the full build of the pipeline, and each rule turned off has its reason | met | [08](evidence/08-pipeline.txt), `.editorconfig` |
| A local restore and the build of the image only warn about a vulnerable package | met | [06](evidence/06-vulnerable-package.txt) |
| The formatting commit is in `.git-blame-ignore-revs` and the suite is green | met: 878 unit, 881 integration | [02](evidence/02-formatting-commit.txt), [09](evidence/09-suite.txt) |
| `CLAUDE.md` and the testing guide have the command | met | `CLAUDE.md`, "Commands" |

## What differs from the plan

- **The samples** are not draft pull requests from other branches. Each was one commit on the tip of the branch of the issue, pushed to pull request 345, seen red, and taken out with `git reset --hard` and `git push --force-with-lease` before the next. No broken commit is left in the branch and the hash of the formatting commit did not change.
- **`dotnet format` saw what the build did not.** After the corrections it ended with 2 for `CS8618` on the seven `DbSet` properties of `AppDbContext`, which the build does not report. They are `= null!`; the initializer runs before the constructor of `DbContext` fills them.
- `CA1000` was turned off by question 2 (a convention of the repository). Correcting it would change the calls of every service.
- `EventDelivery` is now `IDisposable` and the simulator disposes it when it ends.
- Four references of [diagnosis.md](../../diagnosis.md) moved ([03](evidence/03-references.txt)).

## Merge and other branches

- A revert undoes the change.
- A branch opened before this one meets the formatting when it merges `main`.
- The pull request is merged with a merge commit: a squash or a rebase would leave `.git-blame-ignore-revs` with a hash that `main` does not have.
- No request can show this change: the 55 requests of the guide of the API answer the same, and the suite is green.

## What was learned

Seeing the format check fail on purpose was not enough to know that it passes: the first green run had to be asked for, and it refused what the build accepted. A check of the pipeline is run in both directions before the workflow changes.
