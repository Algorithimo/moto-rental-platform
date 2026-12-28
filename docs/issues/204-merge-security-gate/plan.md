# Plan of #204: a gate for what enters `main`

Approach: verification

## Practice

Smoke test of the pipeline, with each check seen red on purpose, as in #9 and #10. The label is right: a free scanner refuses content, git itself answers which file names are ignored, and an action of GitHub reads the advisories. What is left is configuration, so there are no scenarios and no unit tests.

Two people work on this issue, and each step says whose it is:

- **the coder** writes the files, runs the local checks, opens the pull request of the issue and the sample ones;
- **the orchestrator** changes the settings of the repository, applies the rulesets, makes every attempt to merge or to push against a rule, and merges.

State on 2026-12-28, read with `GET`, after this plan was written: the ruleset `main` of the repository (id 30679461, read on 2026-12-28) asks for a pull request with no approval and for two checks, "Build and test" and "Container smoke test", not for a branch up to date with `main`, refuses a force push and the deletion of the branch, and has no bypass. `.github/rulesets/main.json` proposes six checks and a branch up to date, and is **not applied**: M1 updates that ruleset, it does not create one.

This plan and every file of the pull request are scanned by the new check. No text of this issue holds a sample password or a sample path: the samples are made at the moment, by command, and only on the sample branches.

## Alternatives considered

| Subject | Chosen | Not chosen, and why |
|---|---|---|
| Practice | Configuration of ready-made tools | A script of our own with unit tests (`tdd`). It fits only if no free tool refuses a file by its name; `git check-ignore` does |
| Secrets | gitleaks 8.30.1, the binary of the release, its checksum in the workflow | `gitleaks-action`: its licence is no longer MIT and it comments on the pull request, which asks for a write permission. TruffleHog was not researched |
| File names | `git check-ignore` over the names the pull request touches: the `.gitignore` files are the list | A path rule of gitleaks: it skips a binary file before looking at its name, so a `.pfx` passes. A list of patterns in the workflow: a second copy of the one the issue asks for in `.gitignore` |
| Packages | `dependency-review-action`, which compares the pull request with its base | NuGet Audit as an error. See below |
| Where | One new workflow, `gate.yml`, with one job | A job in `ci.yml`: it would need an `if` for the push to `main`, and a red gate there would stop the deploy, which waits for CI. Three jobs: three checkouts for steps of seconds |
| CodeQL | Its check by name, "CodeQL", as the issue asks; it came on #123, #124 and #134 | The rule `code_scanning`: it does not depend on a name, but it repeats what the check already refuses |

### Packages: the change or the whole solution

| | `dependency-review-action` | NuGet Audit as an error (`NU1901` to `NU1904`) |
|---|---|---|
| Looks at | What the pull request adds or changes | Everything the solution restores |
| An advisory published overnight | Stops nobody | Stops every pull request, the ones of Dependabot too, and the push to `main`, so the deploy |
| Transitive NuGet packages | Not seen (documented as not supported) | Seen |
| GitHub Actions | Seen | Not seen |
| Costs | One step | A condition or a property, and a suppression line for each advisory with no fix |

Chosen: the action. The issue asks to look only at the change and says why, and the criterion about transitive packages asks that the result *says* whether they are seen. Running the audit only when a `.csproj` changes was weighed too: it still stops an update of one package because of an advisory in another.

What remains is written in RK-21 and in `result.md`: a vulnerable package brought by another package does not stop a merge. The step "Restore" of "Build and test" already prints it as a warning (`NU190x`), because the audit covers transitive packages by default in .NET 10; nobody is told. See "Decisions for the owner".

### Must a branch be up to date with `main`? Yes

`strict_required_status_checks_policy: true`. What was tested is what enters. The cost: when `main` moves, each other open pull request is updated and waits for its checks again, so a weekly batch of Dependabot is merged one at a time. The project already works like that (`docs/milestones.md`, review of Milestone 0). A second cost: the update is a new commit, and the script that checks the review before a merge asks for it to be read.

## What changes, file by file

All of it is the coder's.

### 1. `.github/workflows/gate.yml` (new)

A starting text; the local checks below decide its final form.

```yaml
name: Pull request gate

# What a pull request may not bring: a secret, a file that .gitignore names, a package with a known
# vulnerability. The name of the job is required by .github/rulesets/main.json: rename both together.
# No path filter and no job-level "if": a required check that does not start blocks for ever, and a
# skipped one counts as passed.
on:
  pull_request:

permissions:
  contents: read

concurrency:
  group: gate-${{ github.ref }}
  cancel-in-progress: true

jobs:
  gate:
    name: Secrets, files and packages
    runs-on: ubuntu-24.04
    timeout-minutes: 10
    env:
      # Always against main, also when the pull request points to another branch.
      RANGE: origin/main..HEAD
    steps:
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          fetch-depth: 0

      - name: Secrets and machine paths, in every commit
        shell: bash
        env:
          VERSION: 8.30.1
          SHA256: 551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb
        run: |
          curl --fail --silent --show-error --location --retry 3 --max-time 120 --output "$RUNNER_TEMP/gitleaks.tar.gz" \
            "https://github.com/gitleaks/gitleaks/releases/download/v$VERSION/gitleaks_${VERSION}_linux_x64.tar.gz"
          echo "$SHA256  $RUNNER_TEMP/gitleaks.tar.gz" | sha256sum --check
          tar -xzf "$RUNNER_TEMP/gitleaks.tar.gz" -C "$RUNNER_TEMP" gitleaks
          commits=$(git rev-list --count "$RANGE")
          echo "Commits to scan: $commits"
          "$RUNNER_TEMP/gitleaks" git . --config .gitleaks.toml --log-opts="--diff-merges=first-parent $RANGE" \
            --redact --verbose --no-banner --ignore-gitleaks-allow

      - name: Files that .gitignore names
        if: ${{ !cancelled() }}
        shell: bash
        run: |
          git log --diff-merges=first-parent --no-renames --diff-filter=d --format= --name-only "$RANGE" \
            | sed '/^$/d' | sort -u > "$RUNNER_TEMP/touched"
          code=0
          git -c core.ignoreCase=true check-ignore --no-index --stdin < "$RUNNER_TEMP/touched" > "$RUNNER_TEMP/refused" || code=$?
          if [ "$code" -eq 1 ]; then echo "No file refused"; exit 0; fi
          if [ "$code" -ne 0 ]; then exit "$code"; fi
          echo "::error::A commit of this pull request brings a file that .gitignore refuses (rule and file below)"
          git -c core.ignoreCase=true check-ignore --no-index --verbose --stdin < "$RUNNER_TEMP/refused"
          exit 1

      - name: Packages with a known vulnerability
        if: ${{ !cancelled() }}
        uses: actions/dependency-review-action@bbc44d14a204704ccc493733616cd1e93a0321ec # v5.0.1
        with:
          fail-on-severity: low
          fail-on-scopes: runtime, development, unknown
```

Why it is written this way:

- `--diff-merges=first-parent`: git shows nothing for a merge commit by default, so a secret typed while solving a conflict would pass. The last commit of the range is the merge GitHub makes, and against its first parent it is the whole pull request.
- `git rev-list` runs first because it fails when the range does not exist; a scanner that reads nothing must not pass.
- `check-ignore` answers 0 (something is ignored), 1 (nothing) or 128 (error). An `if` around it would read an error as "nothing". The decision is taken without `--verbose`, because with it a negated line (`!`) also counts as found.
- The `if: !cancelled()` of the steps lets one run show every problem.
- `fail-on-scopes`: the default is `runtime` alone, and the test projects would pass.

### 2. `.gitleaks.toml` (new)

- `[extend] useDefault = true`; without it the file replaces the rules of the tool.
- **Rule `machine-user-path`**, in every text file. The captured group is the name of the user alone, so `--redact` hides it in the log:

  `(?:[A-Za-z]:[\\/]+Users[\\/]+|/Users/|/home/|[A-Za-z]--Users-)([\p{L}0-9][\p{L}0-9._~-]*)`

  The four forms: Windows, macOS (and Git Bash), Linux, and the folder names the assistant derives from a path. Capturing the whole path may meet an exception of the default rules for paths; see "Not confirmed".
- **Rule `literal-password`**, for what the default rule misses and this repository really had until #15 (short values, names ending in `PASS`):

  `(?i)(?:password|passwd|pwd|[_-]pass)["']?[ \t]*[:=][ \t]*["']?([\w!@#^&+/.~-][^\s"';,<>{}$|()\[\]]{3,})`

  Only in files of settings and of output: `json`, `yml`, `yaml`, `env`, `example`, `config`, `xml`, `ini`, `props`, `sh`, `ps1`, `sql`, `log`, `txt`. In C# and in Markdown the words "password =" are common and are not a value. `[ \t]*` and not `\s*`: with `\s*` the empty lines of `.env.example` match the name on the next line.
- **Exceptions**, each with a comment that says why. Known now: the name `runner` for `machine-user-path`, which is the user of the machines of GitHub and names nobody (the evidence of this issue holds logs of the pipeline). Any other enters only when a run asks for it, with a path **and** a value (`condition = "AND"`). Possible: the fixed `Idempotency-Key` of `MotorcycleRental/docs/Guia_API.md` and of `IdempotencyTests.cs`.
- No folder is excluded. Comments `gitleaks:allow` are turned off by the flag and there is no `.gitleaksignore`, so this file is the only place for an exception.

### 3. `.gitignore` of the root

Add, with a comment that says the gate refuses what these lines name:

- `.env`, `.env.*`, `*.env`, `.envrc`, and `!/MotorcycleRental/.env.example`;
- `*.pem`, `*.key`, `*.pfx`, `*.p12`, `*.ppk`, `*.jks`, `*.keystore`, `*.der`, `*.cer`, `*.crt`, `*.snk`, `id_rsa`, `id_dsa`, `id_ecdsa`, `id_ed25519`;
- `*.publishsettings`, `*.pubxml`, `*.azurePubxml`;
- `.claude/settings.local.json` (`CLAUDE.local.md` is there).

An exception for a file name is a negated line here, with its reason.

### 4. `.github/rulesets/main.json` (new file; the ruleset `main` already exists)

Target: the default branch; `enforcement: active`; `bypass_actors: []`. Rules:

- `deletion` and `non_fast_forward`;
- `pull_request` with 0 approvals and its other parameters false;
- `required_status_checks`, strict, with "Build and test", "Container smoke test", "Analyze (csharp)", "Analyze (actions)", "CodeQL" and "Secrets, files and packages".

The jobs have the integration 15368 (GitHub Actions). "CodeQL" comes from another application: its id is read from a past pull request, never guessed:

`gh api repos/<owner>/<repo>/commits/<head sha>/check-runs --jq '.check_runs[] | [.name, .app.id, .app.slug] | @tsv'`

When GitHub returns parameters the file does not have (for example `allowed_merge_methods`), the file takes the value returned: it must equal what is read back.

### 5. Documents

| File | Change |
|---|---|
| `docs/test-plan.md` | Section 3, Security: #10 and #204. Section 4, RK-11: what the scanner refuses, `#10, #15, #204`. Section 7: the row "From #9" names the ruleset and says since when a red check blocks. Section 9: the pipeline blocks through the ruleset. New version line. No new row in section 4: the new risk is medium |
| `docs/risk-analysis.md` | Notes on RK-11 (what is refused, what still passes: a short password in C# or Markdown, an address with a password inside) and RK-21 (direct packages and actions refused, transitive ones not). Ratings unchanged until the review of the milestone. New row, RK-33: "A change reaches `main`, and from there the published environment, without the gate: a direct push, or a merge with a check red or running". Process, P 1, I 3, 3 Medium, NFR-05 and NFR-06, not foreseen as a risk, #204. What is left: whoever holds the sign-in of the owner can change the ruleset, and a pull request can change its own workflow. Counts, after the merges of `main` of 2026-12-28: 36 risks, 15 medium, Process 3, and the rows "36 of 36" |
| `CLAUDE.md` | Pattern: what the gate refuses, where an exception goes, and that a renamed job is renamed in the ruleset too; "RK 35" becomes 36. The commands to apply the ruleset and read it back go in `docs/guide/testing.md`. Hurdles: only what really cost time |
| `docs/readme-claude-setup.md` | "GitHub setup": the ruleset, its command, the way out below. The tree and the list of files to copy: the three new files |
| `docs/milestones.md` | D108: the choices of this plan, under the standing instruction. The owner asked for the gate itself |
| `docs/roadmap.html` | 204 in `SNAPSHOT.closed`, in the second pull request. The entry is already in `ISSUES` and in `roadmap.md` |

### The way out, for `docs/readme-claude-setup.md`

- **A job is renamed.** The pull request changes the workflow and `main.json` together. Its own checks have the new name, so just before the merge the ruleset is applied from that branch. The other open pull requests are then updated.
- **GitHub Actions is down.** Wait: a merge would gain nothing, because the deploy needs Actions too.
- **It cannot wait.** The owner decides, not the assistant: `gh api --method PUT repos/<owner>/<repo>/rulesets/<id> -f enforcement=disabled`, the merge, and then the command that applies the file, which puts it back.

## Verification list

Evidence goes to `evidence/`. Before each commit of evidence, the coder runs the gate on it; that is also the search for machine paths.

### Local, the coder, before the first push

gitleaks is the binary of the same release for the local system, checked against the checksums file of the release and kept outside the repository. Output in `evidence/01-local.txt`.

| # | Check | Expected |
|---|---|---|
| L1 | **The past of the repository.** The tree of the commit before the merge of #15 (`git archive`, unpacked in a temporary folder), scanned with the default rules and then with `.gitleaks.toml` | With the file, `literal-password` finds the passwords of `docker-compose.yml` and of `appsettings.json`. The difference between the two runs is why the rule exists |
| L2 | **The tree of today**, from `git archive HEAD`, scanned the same way | The three old lines of `docs/issues/001-diagnosis/evidence/01-references.txt`, which no pull request brings. Anything else is read: a false match corrects the rule or gets an exception with its reason |
| L3 | `git ls-files \| git -c core.ignoreCase=true check-ignore --no-index --stdin` | Nothing, exit 1: no versioned file is refused, `MotorcycleRental/.env.example` included |
| L4 | In a throwaway clone, the two shell steps against commits with: a password added and then removed; one typed in a merge commit; a path in each of the four forms; an empty `.env`; a `Server.PFX` with binary content; a file renamed to `x.pem`; a refused file being deleted; text in UTF-16 with a byte order mark; a large image with the bytes of a mark at the start of a line in its middle | All refused except the deletion and the image (only the start of a file tells its encoding). No value and no user name in the output |
| L5 | **They fail closed.** A range that does not exist; a wrong checksum; an address that does not answer; a `.gitleaks.toml` that does not parse | A code other than 0 in each |
| L6 | `node docs/tools/check-plan.mjs` on this plan, `node docs/tools/check-artifacts.mjs`, `git diff --stat` | 0 problems, RK 36, only the lines meant |

### On the pull request of the issue

| # | Whose | Check | Expected |
|---|---|---|---|
| P1 | Orchestrator, before the push | `gh api --method PUT repos/<owner>/<repo>/vulnerability-alerts`, then `.../automated-security-fixes`; read both back; list the open alerts | Enabled; the list in `evidence/02-settings.txt`, and an issue for each alert that needs one |
| P2 | Coder | `gh pr checks <number> --watch` | The six checks pass; the log of the gate says how many commits it scanned, and it is the number of the pull request plus the merge |
| P3 | Coder | `git diff origin/main -- .github/workflows \| grep -E '^\+.*(write\|secrets\.\|pull_request_target)'` and `gh secret list` | Both empty |

### Red on purpose, never against `main`

The orchestrator creates `proof/204-base` from the branch of the issue and then a temporary ruleset, made from `main.json` by changing only the name and the target branch. The branch comes first: the rules would refuse its creation. The coder opens each pull request against it. Evidence in `evidence/03-red-checks.txt` and `evidence/04-ruleset.txt`: the number of the pull request and the line of the log.

| # | Pull request | Expected |
|---|---|---|
| R1 | Commit 1 adds a `.txt` under `docs/issues/204-merge-security-gate/` with two passwords made by `openssl rand -hex 16`: one as a connection string, one under a name ending in `_PASS`. Commit 2 removes the file | Red, both rules named, with file, line and commit. The whole log, searched for the two values, has 0 matches |
| R2 | `docs/.env` with a name and no value, and `infra/sample.key` whose content says it is not a key | Red, both files listed with the line of `.gitignore` |
| R3 | A `.txt` under `docs/issues/` with a made-up Windows path of a user's folder | Red, rule `machine-user-path`, the name redacted |
| R4 | A direct package with a published advisory, in the project of the worker. Proposed: `Newtonsoft.Json` 12.0.3 | Red, the advisory (GHSA) named |
| R5 | A package with no advisory that brings a vulnerable one. Proposed: `Newtonsoft.Json.Bson` 1.0.2. Confirm the case first with `dotnet list package --vulnerable --include-transitive` | An observation, not a pass or fail: what the gate says, and whether "Restore" prints `NU190x`. It goes to `result.md` and RK-21 |
| R6 | A comment added to `MotorcycleRental/.env.example` | Green |

The rules, by the orchestrator, with the credential of the owner:

| # | Attempt | Expected |
|---|---|---|
| G1 | Merge R3 (red) with `gh pr merge --merge`, then with `--admin`, then by the REST endpoint of the merge | Refused three times |
| G2 | Merge R6 while its checks run | Refused |
| G3 | Push a commit straight to `proof/204-base`; push with `--force`; delete the branch | Refused three times |
| G4 | Merge R6 when it is green, by the usual command | Merged with no approval. Without this one, `main` could be closed to everybody |
| G5 | Merge another pull request that is green and now behind the base. R5 serves if it is green; otherwise a second harmless one | Refused until it is updated (`gh pr update-branch`), merged after |

If G1 passes with `--admin`, the criterion is not met: stop before `main` and show the owner. Nothing wrong has reached `main`.

Cleaning, in this order: close the pull requests, delete the temporary ruleset, delete the branches. `gh api repos/<owner>/<repo>/rulesets` then lists only `main`.

### `main`

| # | Whose | Check | Expected |
|---|---|---|---|
| M1 | Orchestrator, after P2 and G1 to G5 | `gh api --method PUT repos/<owner>/<repo>/rulesets/30679461 --input .github/rulesets/main.json` (the ruleset exists: no `POST`) | One ruleset named `main`, with six checks and the branch up to date |
| M2 | Orchestrator | Read it back (`rulesets/<id>`) and compare name, target, enforcement, bypass, conditions and rules with the file, the rules ordered by type; read `rules/branches/main` too | Equal; no bypass; 0 approvals. No wrong push is tried against `main`: the same rules were proven on the temporary branch |
| M3 | Orchestrator | Merge the pull request of the issue by the usual command; follow `deploy.yml` | Merged with green checks and no approval; the deploy passes and the public URL answers |
| M4 | Orchestrator | Update the other open pull requests | Each gets the six checks |
| M5 | Orchestrator | `gh pr checks` on a pull request of Dependabot opened or updated after the merge. Its weekly run is on Monday, 2026-12-28 | The six checks, none waiting |
| M6 | Orchestrator | Turn on `secret_scanning_non_provider_patterns` by `PATCH repos/<owner>/<repo>` and read `security_and_analysis` back | Enabled, or the refusal recorded; either one meets the issue. It is done after the red proofs, so that push protection does not refuse a sample |

### When a part of it fails

| What happens | What the pull request shows, and what is left |
|---|---|
| The gate hangs (download or service) | The job ends at 10 minutes as failed, and the merge is refused. `gh run rerun <id> --failed` |
| The release of gitleaks or the advisory service does not answer | That step is red, the others still run and report. The merge is refused; run it again. Seen in L5 |
| A new push while the gate runs | The old run is cancelled and the new commit has a run of its own; only the checks of the newest commit count |
| The check never comes (Actions down, a conflict with `main`, a renamed job) | "Expected", and the merge is refused with no time limit. A conflict: solve it. The rest: the way out above |
| A real secret is found | Red also after a commit that removes it. Revoke the credential first, then rewrite the branch: a force push is refused on `main` only |
| The command of the ruleset is repeated, or its answer is lost | `PUT` with the same file leaves the same single ruleset. `POST` is not repeated blindly: list the rulesets first, because a second one with the same name may be created. M2 tells the state |
| The answer of `gh pr merge` is lost | `gh pr view <number> --json state,mergedAt` says whether it was merged. Repeating it does not merge twice |
| Two pull requests are ready together | The first enters; the second is refused as out of date, is updated and runs its checks again. Seen in G5 |
| The ruleset was left disabled after an emergency | Nothing warns. M2 is the check, and it is part of the way out |

## Order

1. Orchestrator: P1.
2. Coder: the files, L1 to L6, commits, the pull request, P2, P3.
3. Both: the red proofs, G1 to G5, the cleaning.
4. Orchestrator: M1, M2, M3.
5. Orchestrator: M4, M5, M6.
6. Coder: a second pull request with the evidence of steps 4 and 5, `result.md` and the roadmap. It is the first one born under the rules.

The first pull request says "Part of #204" and the second `Closes #204`, because two criteria can only be seen after the first merge: that it is merged by the usual command with its deploy, and that a pull request of Dependabot gets every check. #10 and #14 also came in two parts.

## Criteria and where each is proven

| Criterion | Proof |
|---|---|
| A generic password, also when removed later; no value in the log | R1, L4 |
| `.env` and a private key refused; `.env.example` not | R2, R6, L3 |
| A path of a user's folder | R3 |
| A vulnerable package, the advisory named; transitive or not | R4, R5 |
| The pull request of the issue passes; each exception has its reason | P2, `.gitleaks.toml` |
| Red merge, running merge and direct push refused | G1, G2, G3 |
| The rules read back are the ones of the file | M2 |
| Merged by the usual command, and the deploy passes | G4, M3 |
| Dependabot gets every check | M5 |
| Alerts and security updates enabled, alerts listed | P1 |
| No secret and no new write permission | P3 |
| Documents, 0 problems | L6 |

## Decisions for the owner

Planned with the recommended option; none stops the work.

1. **A vulnerable package brought by another one.** (a) It is printed as a warning and does not stop a merge (recommended: it is what the issue asks, and unrelated work is not stopped). (b) NuGet Audit as an error in "Build and test": it is seen, and an advisory published overnight stops every pull request and the deploy. (c) Submit the resolved packages to GitHub, so that the alerts of `main` cover them: this is outside this issue and may need a workflow with a write permission.
2. **A branch up to date with `main` before the merge.** Yes (recommended), with the cost written above. Going back is one word in `main.json` and the command.

## Not confirmed

To be answered by the step named; none was read in the code.

- What gitleaks does with `--diff-merges=first-parent` in `--log-opts`, and its exit code when git fails (L4, L5).
- That the default rules of gitleaks have a general exception for text that is a path starting with `/Users/` or `/home/`. It is from memory, and it is the reason to capture the name alone (L4).
- That the redacted output shows no second secret of the same line (R1).
- The matches of the two rules written here, and whether the fixed `Idempotency-Key` is taken for a key (L1, L2).
- That the owner is held by an empty bypass list, also with `--admin` (G1).
- The application id of the check "CodeQL", and that this check comes on a pull request whose base is not `main` (section 4, R6).
- Which parameters GitHub adds to the ruleset it returns (M2).
- That the two packages proposed for R4 and R5 are the cases described.
- That the non-provider patterns are free for this repository (M6).
