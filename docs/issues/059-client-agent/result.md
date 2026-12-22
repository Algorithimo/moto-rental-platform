# Issue #59: result

## What was done

- `MotorcycleRental/client-agent/`: the image of the agent (the Claude Code CLI without a terminal, built from that folder alone), its charter, a forward proxy with an allow-list of one host, and `run.sh`, the one command.
- Compose: the services `client-agent` and `egress-proxy` behind the profile `client-agent`, on an internal network shared only with the API.
- One session was run by the owner on 2026-12-22, as driver, with the token of a subscription: 53 requests, steps 1 to 5 of the path completed, step 6 not.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| One documented command starts the agent against the local stack | `MotorcycleRental/client-agent/README.md`; the session of 2026-12-22 was started with it |
| A first run produces a written report, and each finding is linked to an issue or dismissed with a reason | `evidence/03-first-session-report.md`; the table below |
| Inside the running container, the repository files do not exist | `evidence/01-sandbox-checks.txt`: listing of the filesystem, a search for source files, one mount (`/report`) |
| No credential is stored in the repository or in the image | Same file: history and environment of the image; the credential is read from the shell of the owner at run time |

## Triage of the first report

A finding is what the agent reported. None was reproduced by a test yet; each issue starts with that test.

| Finding | What the agent saw | Goes to |
|---|---|---|
| 4.1 | A text file named `licence.png` is accepted as the licence photo | #24 (existing; RK-03) |
| 4.2 | A driver with no photo can rent | #57 (existing; RK-10) |
| 4.3 | A sign-up without a licence category is stored as category A | #129 (new) |
| 4.4 | A return dated in the future closes the rental at once | Dismissed in #130 by the owner: a rental starts on the day after it is created, so refusing a future date would leave no date to return on the day of the rental (D47) |
| 4.5 | Personal data of a driver is readable without a login | #28, #29 (existing; RK-01) |
| 4.6 | The parts of a late-return quote do not add up to its total | #131 (new) |
| 4.7 | Fees are not explained and the currency sign is a placeholder | #132 (the message), #133 (the rules) |
| 4.8 | A rental starts on the next day and nothing says so; no way to cancel | #133 (the rule in the document). Cancelling: dismissed, it was never a requirement (divergence 6 of `docs/process.md`) |
| 4.9 | A return with no date is answered "before the start date" | #130 (new) |
| 4.10 | A wrong format is answered with class names and byte positions | #132 (new) |
| 4.11 | Two shapes of error; errors reported in rounds | #132 (new) |
| 4.12 | An all-zero id is called "required"; a missing plan is called "invalid" | #132 (new) |
| 4.13 | The address returned for the photo answers 404 | #24 (existing) |
| 4.14 | The published document has no descriptions, required fields, examples or rules; `plan: "7"` is accepted | #133 (the document), #132 (the plan value) |
| Step 6 | No way to see what was recorded about the motorcycle of 2024 | #20 (existing) |

The five new issues were approved by the owner on 2026-12-22: #129, #130 and #131 in Milestone 0, #132 and #133 in Milestone 1.

## Risk register

- Foreseen and now observed from outside: RK-01 (no login), RK-03 (photo accepted by its name), RK-10 (rent without photo).
- Not foreseen: findings 4.3, 4.4 and 4.6. Added as RK-28, with the test plan row that covers it.

## What changed from the plan

- The first session failed at once with a certificate error. The cause was proven before the fix (`evidence/02-certificate-error.txt`): the chain is the real one of the provider and `curl`, `openssl` and Node accept it; the CLI alone refuses it. The image now gives the CLI the certificate store of the system. The check of the sandbox had asked the provider only with `curl`, which is why it did not see this.
- The plan expected a subscription token to need more hosts on the allow-list. It did not: one host was enough.

## For the owner (nothing changed)

1. The agent may write any file inside its container and run any `curl`; what holds it is the network and the empty filesystem, not the list of tools.
2. The report is not deterministic. Two sessions will not find the same things; it never gates the pipeline.
3. The session left its data in a database that was removed with the stack; nothing persists.
4. The version of the agent is not pinned in the image (`CLAUDE_CODE_VERSION=latest`).

## What was learned about the practice (exploratory testing in sessions, first use)

- In 53 requests a stranger found three defects of the rules that 123 scripted tests did not, because every test was written by someone who had read the code and tested what the code meant to do.
- The charter did the work: a mission in the language of the business, a role, a limit, "report only what a request showed" and a fixed form for the report. The report separated what was done, where it got stuck and what it did not test.
- A finding is a claim. It becomes a fact when a test reproduces it; that is why each new issue starts there.
- Checking the sandbox with a stand-in (`curl`) for the program that would run was the mistake of this issue.
