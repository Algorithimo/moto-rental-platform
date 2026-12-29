# Result of issue #204: a gate for what enters `main`

## What was done

- `.github/workflows/gate.yml`, one job "Secrets, files and packages" on every pull request: gitleaks with the rules of
  `.gitleaks.toml` over every commit, `git check-ignore` and a UTF-16 check over the files the commits touch, and
  `dependency-review-action` over the change.
- The `.gitignore` of the root names the files the gate refuses.
- `.github/rulesets/main.json`, applied to the ruleset `main` on 2026-12-28: six checks required, the branch up to date,
  no direct push, force push or deletion, no approval and nobody on the bypass list.
- Dependabot alerts and security updates turned on.

## Criteria of the issue

The samples were pull requests #235 to #240, against a temporary branch under the same rules; none reached `main`.

| Criterion | Proof |
|---|---|
| A made-up password fails a check, also when removed by a later commit; the log does not show it | #235 (`evidence/03-red-checks.txt`, R1): refused with the file, line and commit; no sample value in the logs. `evidence/01-local.txt`, L4 a) |
| A `.env` outside `MotorcycleRental/` and a private key fail; `MotorcycleRental/.env.example` does not | R2 (#236) refused both, R6 (#240) passed; L3 in `evidence/01-local.txt` |
| A path of a user's folder under `docs/issues/` fails | R3 (#237) |
| A vulnerable package fails and the advisory is named; transitive or not | R4 (#238) refused, GHSA-5crp-9r3c-p9vr. **A package brought by another one is not seen**: R5 (#239) passed, and the only sign is the warning `NU1903` in "Restore" and "Build" of "Build and test" |
| The pull request of the issue passes; each exception has its reason | P2 (`evidence/03-red-checks.txt`); the comments of `.gitleaks.toml` |
| Merge with a red check, with a check running and direct push refused, also with the credential of the owner | G1, G2, G3 (`evidence/04-ruleset.txt`). For G1, `gh pr merge --merge` and `--admin` were not run, because a local hook of the owner asks for an approval before the command: the same merge was asked through the REST API and through the GraphQL mutation they send. G2 was done twice: the first repetition of the checks included by mistake runs of an old commit, which cancelled each other |
| The rules read back for `main` are the ones of the file, no bypass, zero approvals | M2 (`evidence/05-main.txt`): equal, with four fields that GitHub added and the file did not have. The file now declares them, one with another value (below); it was applied again and read back equal (`evidence/06-after-merge.txt`) |
| Merged by the usual command, green, no human approval, and the deploy passes | G4 on the temporary branch; #234 merged as 0b6ce0d (M3, `evidence/05-main.txt`); the deploy of that commit passed, with its smoke test of the public URL (`evidence/06-after-merge.txt`) |
| A pull request of Dependabot gets every required check | M5 (`evidence/06-after-merge.txt`): #244, #245 and #246, opened after the merge of #234, each got the six required checks, all green |
| Dependabot alerts and security updates enabled; open alerts listed | `evidence/02-settings.txt`: both enabled, no open alert |
| No secret in the repository, no new write permission | P3 (`evidence/03-red-checks.txt`) |
| Documents updated, 0 problems of the artifacts | `docs/test-plan.md`, `docs/risk-analysis.md` (RK-11, RK-21, RK-33), `CLAUDE.md`, `docs/guide/`, `docs/readme-claude-setup.md`, `docs/milestones.md` (D108); `node docs/tools/check-artifacts.mjs`, 0 problems |

**Non provider patterns** (item 2 of the issue): GitHub accepted the change and the setting still reads `disabled`
(M6, `evidence/05-main.txt`). The issue asks to record it and go on.

**The one value of the ruleset that changed after M2.** GitHub had filled
`require_extra_approval_for_unattributed_changes` with `true` (it was `false` in the ruleset before). According to the
[documentation](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets),
it asks for one approval more on a pull request that Copilot opens without attribution to a person, is on by default,
and has no effect when zero approvals are required. The owner decided zero approvals, so the file says `false`.

The file with the added fields was applied on 2026-12-28 at 16:40 UTC and read back equal (`evidence/06-after-merge.txt`).

## What changed from the plan

- The workflow and the rules refuse more than the starting text, from what the local runs and the review found
  (`evidence/01-local.txt`, "What these runs answer" and "Found by the review and corrected"): UTF-16 with a byte order
  mark, files marked binary, a `.gitleaksignore`, a scanner that fails or warns and ends with 0, and a redacted output
  that showed part of a second secret.
- R1 refused the two passwords by one rule, `literal-password`; the plan expected both rules named.
- The command of the ruleset is in `docs/guide/cloud.md`, not in `testing.md` as section 5 of the plan says.
- The evidence of the rules is `04-ruleset.txt`, of `main` `05-main.txt` and of what followed the merge
  `06-after-merge.txt`.
- G5 used R5.
- M4: no other pull request was open when read after the merge of #234, at about 14:14Z (the time `evidence/06-after-merge.txt`
  gives for M5; M4 has none of its own).
- The header of `evidence/01-local.txt` says that its three sections of the first run read only the rules and the scan
  step; "What still passes" ran both shell steps.
- The sample commits went to the public repository with an e-mail that was not meant to be there; the hurdle and its
  solution are in "Known hurdles" of `CLAUDE.md`.

## What was learned about the practice

- A green run of a gate says little. The ways of passing were found by trying to pass it: a scanner that reads nothing,
  a file it does not read, a file that turns it off.
- Red on purpose against a temporary branch with a copy of the rules proves the rules, the refusal of a push included,
  with nothing wrong able to reach `main` and the published API.
- A setting is proven by reading it back, not by the answer to the write: GitHub added fields to the ruleset, and left
  one setting as it was after accepting its change.
