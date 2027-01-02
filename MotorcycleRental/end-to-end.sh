#!/usr/bin/env bash
# The end-to-end test (#38): starts a new stack with passwords of this run, follows the whole path in a real browser
# (web/e2e) and removes the stack. It uses its own Compose project, so its volumes are not the ones of the development
# stack, which must be stopped: the names and ports of the containers are the same.
# Before: "npm ci" and "npx playwright install --only-shell chromium" in web/e2e.
# Usage: bash MotorcycleRental/end-to-end.sh
set -euo pipefail
cd "$(dirname "$0")"

compose() { docker compose -p motorcycle-rental-e2e "$@"; }

# A variable of the shell wins over ".env" in Compose, so Keycloak and the test get the same values. Never printed.
random() { head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n'; }
TEST_ADMIN_PASSWORD=$(random)
TEST_DRIVER_PASSWORD=$(random)
export TEST_ADMIN_PASSWORD TEST_DRIVER_PASSWORD
# the payment screen opens 3 s after the return: with the 2 s of the Compose file it could be paid before that
export PAYMENT_CONFIRM_AFTER_SECONDS=10

finish() {
  code=$?
  if [ "$code" -ne 0 ]; then
    echo "--- last lines of the logs ---"
    compose logs --tail 40 api worker keycloak payment-simulator web || true
  fi
  compose down --volumes --remove-orphans >/dev/null 2>&1 || true
  exit "$code"
}
trap finish EXIT

bash init-env.sh
# what a killed run left has the passwords of that run
compose down --volumes --remove-orphans
compose up --detach --build --wait api worker keycloak payment-simulator web

status=000
for _ in $(seq 1 30); do
  status=$(curl --silent --output /dev/null --write-out '%{http_code}' http://localhost:8080/health/ready || true)
  [ "$status" = "200" ] && break
  sleep 2
done
[ "$status" = "200" ] || { echo "FAIL: GET /health/ready answered $status"; exit 1; }

cd ../web/e2e
# --no-install: with no "npm ci" before, npx would download another version
status=0
npx --no-install playwright test || status=$?
cd ../../MotorcycleRental
exit "$status"
