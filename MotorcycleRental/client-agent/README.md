# Client agent

An exploratory tester that plays a customer of the API (issue #59). It is an AI agent, the Claude Code CLI run without a terminal, shut in a container that holds no source code and can reach only the API, the identity provider and the model provider. It finds what scripted tests did not predict: unclear errors, missing steps, wrong documentation. Its result is not deterministic, so it never gates the pipeline.

## Run it

From the repository root, with Docker running and the development stack stopped:

```bash
ANTHROPIC_API_KEY=<your key> bash MotorcycleRental/client-agent/run.sh driver
```

The role is `driver` (default) or `administrator`. The script builds the images, starts the API and the identity provider with an empty database in its own Compose project, runs one session, copies the report to `MotorcycleRental/client-agent/report/` (ignored by git) and removes everything. Copy a report worth keeping to the `evidence/` folder of the issue it belongs to.

Optional variables: `AGENT_MODEL`, `AGENT_MAX_TURNS` (default 60), `AGENT_MAX_BUDGET_USD`.

**When:** before closing a milestone, and after a change to the endpoints or their error messages. Every finding of the report becomes an issue or is dismissed with a reason, in the `result.md` of the issue that ran it.

## The credential

The model credential is read from the shell that starts the script and handed to the container as an environment variable. It is not in the repository, in the image or in the Compose file. Two kinds work without a browser, by the official documentation (read on 2026-12-22):

| Variable | What it is | Who pays |
|---|---|---|
| `ANTHROPIC_API_KEY` | A key of the Claude Console | The documentation calls it "API-based billing" through the Console; it is an account apart from a subscription. In a run without a terminal this key is used whenever it is set |
| `CLAUDE_CODE_OAUTH_TOKEN` | A long-lived token made with `claude setup-token` | "This token authenticates with your Claude subscription and requires a Pro, Max, Ultra, Team, or Enterprise plan" |

If both are set, the key wins. `AGENT_MAX_BUDGET_USD` passes `--max-budget-usd`, which the documentation describes as a client-side estimate that can differ from the bill.

Sources: <https://code.claude.com/docs/en/authentication>, <https://code.claude.com/docs/en/headless>, <https://code.claude.com/docs/en/cli-reference>, <https://code.claude.com/docs/en/network-config>.

## What the sandbox guarantees, and how it was checked

| Guarantee | How |
|---|---|
| No source code inside | The image is built from this folder alone and nothing of the repository is mounted; the only volume is `/report` |
| Only the API, the identity provider (#28) and the model provider are reachable | The agent is on a Compose network marked `internal`, with the API, Keycloak and a forward proxy; the proxy refuses every host that is not in `proxy/allowed-hosts` (today: `api.anthropic.com`). The database and the broker are not on that network |
| The agent can only ask and write | It is started with `curl`, `jq` and file writing allowed, as a user without privileges |
| No credential kept | Passed at run time; the image has none. The passwords of the two test people, random and of this machine, are given to the container too: with them it asks for its tokens |

The checks, with their output, are in [docs/issues/059-client-agent/evidence](../../docs/issues/059-client-agent/evidence/01-sandbox-checks.txt). The allow-list holds one host, `api.anthropic.com`. The first session (2026-12-22) ran with the token of a subscription and needed no other.

## The charter

[charter.md](charter.md) is what the agent is told: the mission in the language of the business, the role, the limits and the form of the report. It names no endpoint: the agent finds them in the documentation the API publishes.
