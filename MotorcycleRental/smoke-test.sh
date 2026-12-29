#!/usr/bin/env bash
# Smoke test of the image: is the stack usable after "docker compose up"?
# Builds the images, starts the API and the worker with their database and broker, and fails when:
#   - a port of the Compose file is published on the network and not on the loopback address (check-ports.sh);
#   - GET /health/ready does not answer 200 (it asks the database and the broker);
#   - the process of the API or of the worker runs as root;
#   - a motorcycle cannot be registered (the API does not reach the database);
#   - no notification is stored for that motorcycle, which is of the cutoff year (the worker did not send
#     the event from the outbox, or did not handle it);
#   - the API or the worker is no longer running a little later (the worker stops by itself when it cannot reach the broker).
# It uses its own Compose project, so its volumes are not the ones of the development stack, and removes
# everything at the end. The development stack must be stopped: the names and ports of the containers are the same.
# Usage: bash MotorcycleRental/smoke-test.sh
set -euo pipefail
cd "$(dirname "$0")"

compose() { docker compose -p motorcycle-rental-smoke "$@"; }
url="http://localhost:8080"

finish() {
  code=$?
  if [ "$code" -ne 0 ]; then
    echo "--- last lines of the API log ---"
    compose logs --tail 40 api || true
  fi
  compose down --volumes --remove-orphans >/dev/null 2>&1 || true
  exit "$code"
}
trap finish EXIT

fail() { echo "FAIL: $1"; exit 1; }

bash init-env.sh
bash check-ports.sh
compose up --detach --build --wait api worker

status=000
for _ in $(seq 1 30); do
  status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$url/health/ready" || true)
  [ "$status" = "200" ] && break
  sleep 2
done
[ "$status" = "200" ] || fail "GET /health/ready answered $status"
echo "ok: GET /health/ready answered 200"

uid=$(compose exec -T api id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the API runs as root"
echo "ok: the API runs as user $uid, not root"
uid=$(compose exec -T worker id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the worker runs as root"
echo "ok: the worker runs as user $uid, not root"

body='{"identifier":"smoke-1","year":2024,"model":"Smoke","plate":"SMK1A23"}'
status=$(curl --silent --output /dev/null --write-out '%{http_code}' \
  --header 'Content-Type: application/json' --data "$body" "$url/api/admin/motorcycles" || true)
[ "$status" = "201" ] || fail "registering a motorcycle answered $status"
echo "ok: a motorcycle was registered (database reached)"

stored=0
for _ in $(seq 1 30); do
  stored=$(compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -c 'select count(*) from "MotorcycleEvents"' | tr -d '\r' || true)
  [ "$stored" = "1" ] && break
  sleep 1
done
[ "$stored" = "1" ] || { compose logs --tail 40 worker || true; fail "notifications stored for the motorcycle of the cutoff year: ${stored:-none}"; }
echo "ok: the worker sent the event and stored the notification of the motorcycle"

sleep 15
state=$(compose ps --format '{{.State}}' api)
[ "$state" = "running" ] || fail "the API is $state 15 seconds later"
state=$(compose ps --format '{{.State}}' worker)
[ "$state" = "running" ] || fail "the worker is $state 15 seconds later"
status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$url/health/ready" || true)
[ "$status" = "200" ] || fail "GET /health/ready answered $status 15 seconds later"
echo "ok: the API is still running and healthy 15 seconds later"
echo "SMOKE TEST PASSED"
