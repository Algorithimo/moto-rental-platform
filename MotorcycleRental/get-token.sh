#!/usr/bin/env bash
# Prints an access token of one of the test people of the local identity provider, or its content with --claims.
# Usage: bash MotorcycleRental/get-token.sh admin|driver [--claims]
#   TOKEN=$(bash get-token.sh admin)
# The password comes from ".env" and goes to curl by the standard input: it is in no command line and is not printed.
set -euo pipefail
cd "$(dirname "$0")"

fail() { echo "$1" >&2; exit 1; }
case "$*" in
  admin | driver | "admin --claims" | "driver --claims") person=$1 ;;
  *) echo "usage: bash get-token.sh admin|driver [--claims]" >&2; exit 2 ;;
esac
# 127.0.0.1 and not localhost, which on Windows costs 2 s for each connection. The issuer in the token is the same.
url="${KEYCLOAK_URL:-http://127.0.0.1:8180}"

[ -f .env ] || fail 'There is no ".env" file: run "bash init-env.sh" in this folder first'
case $person in admin) name=TEST_ADMIN_PASSWORD ;; driver) name=TEST_DRIVER_PASSWORD ;; esac
# in the forms init-env.sh accepts: spaces around the name, "export", quotes
password=$(sed -nE "s/^[[:space:]]*(export[[:space:]]+)?$name[[:space:]]*=[[:space:]]*//p" .env | tail -n 1 | tr -d "\"'\r")
[ -n "$password" ] || fail "$name is not in \".env\": run \"bash init-env.sh\" in this folder first"

# The status goes in a last line of its own.
answer=$(printf '%s' "$password" | curl --silent --max-time 10 --write-out '\n%{http_code}' \
  --data grant_type=password --data client_id=moto-rental-cli --data-urlencode "username=$person@example.test" \
  --data-urlencode "password@-" "$url/realms/moto-rental/protocol/openid-connect/token") ||
  fail "Keycloak does not answer at $url. Start it in this folder with: docker compose up -d --wait keycloak"
status=${answer##*$'\n'}
field() { printf '%s\n' "$answer" | sed -n "s/.*\"$1\":\"\([^\"]*\)\".*/\1/p"; }
if [ "$status" != 200 ]; then
  reason=$(field error_description)
  [ "$reason" != "Invalid user credentials" ] ||
    fail "Keycloak refused the password of $person@example.test in \".env\". The one that holds is the one of the first start of this stack: a new \".env\" does not change it"
  fail "Keycloak answered $status (${reason:-no reason given}). Its log, in this folder: docker compose logs keycloak"
fi
token=$(field access_token)
[ -n "$token" ] || fail "Keycloak answered 200 with no access token"

if [ "${2:-}" != "--claims" ]; then echo "$token"; exit 0; fi
content=$(printf '%s' "$token" | cut -d. -f2 | tr '_-' '/+')
while [ $((${#content} % 4)) -ne 0 ]; do content="$content="; done
printf '%s' "$content" | base64 -d
echo
