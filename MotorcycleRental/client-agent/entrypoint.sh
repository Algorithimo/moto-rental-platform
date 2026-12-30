#!/usr/bin/env bash
# Starts one exploratory session and leaves the report in /report.
set -euo pipefail

role="${AGENT_ROLE:-driver}"
base_url="${API_BASE_URL:-http://api:8080}"
max_turns="${AGENT_MAX_TURNS:-60}"

# How to sign in, one file of curl for each person: the agent gets a token and never needs to write a password
for person in admin driver; do
  password="TEST_${person^^}_PASSWORD"
  cat > "/tmp/sign-in-$person" <<EOF
silent
url = "$TOKEN_URL"
data = "grant_type=password&client_id=moto-rental-cli&username=$person@example.test&password=${!password}"
EOF
done

if [ -z "${ANTHROPIC_API_KEY:-}" ] && [ -z "${CLAUDE_CODE_OAUTH_TOKEN:-}" ]; then
  echo "No model credential. Set ANTHROPIC_API_KEY or CLAUDE_CODE_OAUTH_TOKEN in the shell that starts the container." >&2
  exit 2
fi

prompt=$(sed -e "s|{{BASE_URL}}|$base_url|g" -e "s|{{ROLE}}|$role|g" -e "s|{{MAX_TURNS}}|$max_turns|g" /opt/client-agent/charter.md)

args=(-p "$prompt" --allowedTools "Bash(curl *)" "Bash(jq *)" "Write" --max-turns "$max_turns" --output-format text)
[ -n "${AGENT_MODEL:-}" ] && args+=(--model "$AGENT_MODEL")
[ -n "${AGENT_MAX_BUDGET_USD:-}" ] && args+=(--max-budget-usd "$AGENT_MAX_BUDGET_USD")

claude "${args[@]}" | tee /report/session.txt

[ -s /report/report.md ] || { echo "The session ended without a report." >&2; exit 3; }
echo "Report written to /report/report.md"
