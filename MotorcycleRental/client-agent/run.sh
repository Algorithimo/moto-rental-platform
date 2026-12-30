#!/usr/bin/env bash
# One exploratory session of the client agent against a fresh local stack.
#
#   ANTHROPIC_API_KEY=...  bash MotorcycleRental/client-agent/run.sh [administrator|driver] [output folder]
#   (or CLAUDE_CODE_OAUTH_TOKEN=..., made with "claude setup-token")
#
# The credential is read from the environment of this shell and passed to the container; it is written nowhere.
# The stack runs in its own Compose project with an empty database, and is removed at the end.
# The development stack must be stopped: the names and ports of the containers are the same.
set -euo pipefail
cd "$(dirname "$0")/.."

role="${1:-driver}"
out="${2:-client-agent/report}"
compose() { docker compose -p motorcycle-rental-agent --profile client-agent "$@"; }

if [ -z "${ANTHROPIC_API_KEY:-}" ] && [ -z "${CLAUDE_CODE_OAUTH_TOKEN:-}" ]; then
  echo "Set ANTHROPIC_API_KEY or CLAUDE_CODE_OAUTH_TOKEN before running." >&2
  exit 2
fi

finish() { code=$?; compose down --volumes --remove-orphans >/dev/null 2>&1 || true; exit "$code"; }
trap finish EXIT

bash init-env.sh
compose build
compose up --detach --wait api worker keycloak egress-proxy
status=0
AGENT_ROLE="$role" compose run --name motorcycle_rental_client_agent client-agent || status=$?

mkdir -p "$out"
docker cp motorcycle_rental_client_agent:/report/. "$out/" || true
docker rm motorcycle_rental_client_agent >/dev/null 2>&1 || true
echo "Report copied to $out (exit code of the session: $status)"
exit "$status"
