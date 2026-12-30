#!/usr/bin/env bash
# Smoke test of the image: is the stack usable after "docker compose up"?
# Builds the images, starts the API, the worker and the identity provider with their database and broker, and fails when:
#   - a port of the Compose file is published on the network and not on the loopback address (check-ports.sh);
#   - the realm file holds a mistake that Keycloak accepts in silence (check-realm.sh);
#   - GET /health or /health/ready does not answer 200 with no token (the second asks the database and the broker);
#   - the process of the API or of the worker runs as root;
#   - a test person gets no token, or one with another role, audience, issuer or life, or with no id;
#   - the registration of a motorcycle is not refused with no token (401) and to the driver (403), or not accepted
#     from the administrator (the API does not believe the provider, or does not reach the database);
#   - no notification is stored for that motorcycle, which is of the cutoff year (the worker did not send
#     the event from the outbox, or did not handle it);
#   - the identity provider tells another issuer, or an address of the keys that is not internal, inside the network;
#   - the API or the worker is no longer running a little later (the worker stops by itself when it cannot reach the broker).
# It uses its own Compose project, so its volumes are not the ones of the development stack, and removes
# everything at the end. The development stack must be stopped: the names and ports of the containers are the same.
# Usage: bash MotorcycleRental/smoke-test.sh
set -euo pipefail
cd "$(dirname "$0")"

compose() { docker compose -p motorcycle-rental-smoke "$@"; }
url="http://localhost:8080"
issuer="http://localhost:8180/realms/moto-rental"

finish() {
  code=$?
  if [ "$code" -ne 0 ]; then
    echo "--- last lines of the API log ---"
    compose logs --tail 40 api || true
    echo "--- last lines of the log of the identity provider and of the creation of its database ---"
    compose logs --tail 40 keycloak keycloak-db || true
  fi
  compose down --volumes --remove-orphans >/dev/null 2>&1 || true
  exit "$code"
}
trap finish EXIT

fail() { echo "FAIL: $1"; exit 1; }

bash init-env.sh
bash check-ports.sh
bash check-realm.sh
compose up --detach --build --wait api worker keycloak

status=000
for _ in $(seq 1 30); do
  status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$url/health/ready" || true)
  [ "$status" = "200" ] && break
  sleep 2
done
[ "$status" = "200" ] || fail "GET /health/ready answered $status"
status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$url/health" || true)
[ "$status" = "200" ] || fail "GET /health answered $status"
echo "ok: GET /health and /health/ready answered 200 with no token"

uid=$(compose exec -T api id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the API runs as root"
echo "ok: the API runs as user $uid, not root"
uid=$(compose exec -T worker id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the worker runs as root"
echo "ok: the worker runs as user $uid, not root"

# Only the decoded content is read here, and no token is printed: the log of the pipeline is public.
for person in admin driver; do
  claims=$(bash get-token.sh "$person" --claims) || fail "no token for the test $person"
  node -e '
    const [claims, person, issuer] = process.argv.slice(1), c = JSON.parse(claims);
    const wrong = [];
    if (JSON.stringify(c.roles) !== JSON.stringify([person])) wrong.push("roles " + JSON.stringify(c.roles));
    if (![c.aud].flat().includes("moto-rental-api")) wrong.push("aud " + JSON.stringify(c.aud));
    if (c.iss !== issuer) wrong.push("iss " + c.iss);
    if (!c.sub) wrong.push("no sub: the log could not say who called");
    if (c.exp - c.iat !== 300) wrong.push("life of " + (c.exp - c.iat) + " s");
    if (wrong.length) { console.log("in the token of the test " + person + ": " + wrong.join(", ")); process.exit(1); }
  ' "$claims" "$person" "$issuer" || fail "the token of the test $person is not the expected one"
  echo "ok: the test $person gets a token with the role $person alone"
done

# The first token makes the API read the keys of the provider. A token goes to curl by the standard input: it is in no command line.
body='{"identifier":"smoke-1","year":2024,"model":"Smoke","plate":"SMK1A23"}'
register() { # <expected status> <who> [person]
  status=$({ [ -z "${3:-}" ] || printf 'Authorization: Bearer %s' "$(bash get-token.sh "$3")"; } | curl --silent --output /dev/null --write-out '%{http_code}' \
    --header @- --header 'Content-Type: application/json' --data "$body" "$url/api/admin/motorcycles" || true)
  [ "$status" = "$1" ] || fail "registering a motorcycle $2 answered $status, and not $1"
  echo "ok: registering a motorcycle $2 answered $1"
}
register 401 "with no token"
register 403 "as the test driver" driver
register 201 "as the test administrator (database and keys of the provider reached)" admin

stored=0
for _ in $(seq 1 30); do
  stored=$(compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -c 'select count(*) from "MotorcycleEvents"' | tr -d '\r' || true)
  [ "$stored" = "1" ] && break
  sleep 1
done
[ "$stored" = "1" ] || { compose logs --tail 40 worker || true; fail "notifications stored for the motorcycle of the cutoff year: ${stored:-none}"; }
echo "ok: the worker sent the event and stored the notification of the motorcycle"

settings=$(compose exec -T postgres wget -q -O - http://keycloak:8080/realms/moto-rental/.well-known/openid-configuration) || fail "the identity provider does not answer inside the network"
node -e '
  const [settings, issuer] = process.argv.slice(1), s = JSON.parse(settings);
  if (s.issuer !== issuer || !s.jwks_uri.startsWith("http://keycloak:8080/")) { console.log("issuer " + s.issuer + ", keys at " + s.jwks_uri); process.exit(1); }
' "$settings" "$issuer" || fail "inside the network the identity provider tells another issuer or another address of the keys"
echo "ok: inside the network the issuer is the same and the keys are at an internal address"

sleep 15
state=$(compose ps --format '{{.State}}' api)
[ "$state" = "running" ] || fail "the API is $state 15 seconds later"
state=$(compose ps --format '{{.State}}' worker)
[ "$state" = "running" ] || fail "the worker is $state 15 seconds later"
status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$url/health/ready" || true)
[ "$status" = "200" ] || fail "GET /health/ready answered $status 15 seconds later"
echo "ok: the API is still running and healthy 15 seconds later"
echo "SMOKE TEST PASSED"
