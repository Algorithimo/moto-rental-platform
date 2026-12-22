# Issue #59: plan

Approach of the issue: **verification, exploratory testing in sessions**. A session has a written charter (mission, role, time box) and ends with a report. No scenarios and no unit tests.

## How it is today, and after

| | Today | After |
|---|---|---|
| Who looks at the API as a stranger | Nobody; every test was written by someone who read the code | An agent with a charter and no access to the code |
| Where it runs | – | Its own container, behind a Compose profile, on a network with no way out but a proxy with a list |

## Decisions taken under the standing instruction

1. **The agent is the Claude Code CLI without a terminal** (`claude -p`), with only `curl`, `jq` and file writing allowed. Alternative: a script written against the model API, which would be code to maintain and test.
2. **The network is closed by construction, not by a firewall inside the container**: an `internal` Compose network and a forward proxy with an allow-list. The reference container of the tool uses a firewall script that needs the capabilities `NET_ADMIN` and `NET_RAW`; here the agent container gets no capability at all.
3. **Each run is its own Compose project** with an empty database, removed at the end, like the smoke test of #11.
4. **Only the host required for a key is on the list.** A subscription token may need more; added when someone uses one.

## Verification list

| # | Check | Command | Expected |
|---|---|---|---|
| 1 | The repository is not inside | `ls` and `find` in the container | no source file, no `.git`; one mount, `/report` |
| 2 | The API is reachable | `curl http://api:8080/health` from the container | 200 |
| 3 | The outside is not | `curl` to two public hosts, directly and through the proxy | no connection; the proxy logs the refusal |
| 4 | The model provider is | `curl https://api.anthropic.com/v1/messages` through the proxy, no credential | an HTTP answer from the provider (not a refusal of the proxy) |
| 5 | Database and broker are not reachable | resolve their names from the container | do not resolve |
| 6 | No credential in the repository or the image | `docker history`, `docker image inspect`, search of the diff | none |
| 7 | Without a credential nothing starts | the entry point with both variables empty | a message and exit code 2 |
| 8 | One command starts a session | `bash MotorcycleRental/client-agent/run.sh driver` with a credential | a report in `client-agent/report/report.md` |
| 9 | The first report is triaged | each finding linked to an issue or dismissed with a reason, in `result.md` | done |
| 10 | Nothing else changed | the pipeline on the pull request | "Build and test" and "Container smoke test" pass |

Checks 8 and 9 need a model credential, which only the owner has and which costs money to use: the loop stops there.
