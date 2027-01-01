#!/usr/bin/env bash
# Smoke test of the image: is the stack usable after "docker compose up"?
# Builds the images, starts the API, the worker, the payment simulator, the identity provider and the front end with
# their database, broker and storage, and fails when:
#   - a port of the Compose file is published on the network and not on the loopback address (check-ports.sh);
#   - the realm file holds a mistake that Keycloak accepts in silence (check-realm.sh);
#   - GET /health or /health/ready does not answer 200 with no token (the second asks the database and the broker);
#   - the process of the API, of the worker, of the payment simulator or of the front end runs as root;
#   - the payment simulator shares a network with the client agent, takes a charge with no secret, does not take one with
#     it and say that it is simulated, or has its controls at the address of the charges;
#   - the address the API or the worker sends its telemetry to is not the service that receives it, or that service shares
#     a network with the client agent. It is not started here: both have to start and serve with nobody at the address;
#   - a line of the log of the API, other than the entry of the request, has not the identifier the client was answered;
#   - the API takes an event with no signature, or does not acknowledge the first attempt of one of the simulator
#     (the two do not have the same secret of the events, or the simulator does not reach the API);
#   - a test person gets no token, or one with another role, audience, issuer or life, or with no id;
#   - the registration of a motorcycle is not refused with no token (401) and to the driver (403), or not accepted
#     from the administrator (the API does not believe the provider, or does not reach the database);
#   - no notification is stored for that motorcycle, which is of the cutoff year (the worker did not send
#     the event from the outbox, or did not handle it);
#   - the line of the log of the worker about that event has not the identifier of the registration (the trace was lost
#     in the outbox or in the message);
#   - a licence photo sent by the test driver is not read back with the same bytes, or is given with no token
#     (the API does not reach the storage);
#   - the front end does not serve its page at its root and at the address of a screen, or serves it for a file that is
#     not there; does not send its headers, or its policy lets the page call another address than itself, the API and the
#     identity provider; does not give the addresses of its settings in /config.json, or its image holds the config.json of "ng serve";
#   - the identity provider does not let the page exchange its code for tokens, does not take the address the page asks it to send
#     the person back to, or takes the same address at 127.0.0.1;
#   - the API accepts another origin than the one of the page, or does not accept that one;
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
    echo "--- last lines of the log of the payment simulator ---"
    compose logs --tail 40 payment-simulator || true
    echo "--- last lines of the log of the front end ---"
    compose logs --tail 40 web || true
  fi
  rm -rf "${photo:-}"
  compose down --volumes --remove-orphans >/dev/null 2>&1 || true
  exit "$code"
}
trap finish EXIT

fail() { echo "FAIL: $1"; exit 1; }

bash init-env.sh
bash check-ports.sh
bash check-realm.sh

# The client agent decides by itself what to do, the simulator can say that a rental was paid, and who receives the telemetry asks for no key.
docker compose --profile '*' config --format json | node -e '
  const { services } = JSON.parse(require("fs").readFileSync(0, "utf8"));
  const [agent, ...others] = ["client-agent", "payment-simulator", "telemetry"].map(name => Object.keys(services[name].networks));
  const shared = others.flat().filter(network => agent.includes(network));
  if (shared.length || others.some(networks => !networks.length) || !agent.length) { console.log("networks of both: " + shared); process.exit(1); }
' || fail "the payment simulator or the telemetry shares a network with the client agent"
echo "ok: the payment simulator and the telemetry are in no network of the client agent"

docker compose config --format json | node -e '
  const { services } = JSON.parse(require("fs").readFileSync(0, "utf8"));
  for (const name of ["api", "worker"]) {
    const address = services[name].environment.Telemetry__OtlpEndpoint ?? "";
    if (address !== "http://telemetry:18890") { console.log(name + " sends to \"" + address + "\""); process.exit(1); }
  }
' || fail "the telemetry is sent to another address than the one of the service that receives it"
echo "ok: the API and the worker send their telemetry to the service that receives it"

compose up --detach --build --wait api worker keycloak payment-simulator web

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
uid=$(compose exec -T payment-simulator id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the payment simulator runs as root"
echo "ok: the payment simulator runs as user $uid, not root"
uid=$(compose exec -T web id -u | tr -d '\r')
[ "$uid" != "0" ] || fail "the front end runs as root"
echo "ok: the front end runs as user $uid, not root"

# The front end (#31). "localhost" and "127.0.0.1" are two origins to a browser: the page is at the first.
page="http://localhost:4200"
asked() { curl --silent --write-out '\n%{http_code}' "$page$1" || true; }
home=$(asked /)
case "$home" in *'<app-root>'*200) ;; *) fail "GET / of the front end answered ${home##*$'\n'}, or not the page" ;; esac
[ "$(asked /any/screen)" = "$home" ] || fail "the address of a screen does not answer the page"
missing=$(asked /missing.js)
[ "${missing##*$'\n'}" = "404" ] || fail "a file that does not exist answered ${missing##*$'\n'}, and not 404"
case "$missing" in *'<app-root>'*) fail "a file that does not exist answered the page" ;; esac
echo "ok: the front end serves its page at / and at the address of a screen, and 404 for a file that is not there"

config=$(curl --silent --fail "$page/config.json") || fail "the front end has no /config.json"
api=$(node -e 'console.log(JSON.parse(process.argv[1]).apiUrl)' "$config") || fail "/config.json is not JSON"
# With another issuer than the one of the tokens nobody signs in (#32, RK-67)
provider=$(node -e 'console.log(JSON.parse(process.argv[1]).issuer)' "$config")
[ "$provider" = "$issuer" ] || fail "/config.json has the issuer $provider, and the tokens have $issuer"
for path in / /config.json /missing.js; do
  headers=$(curl --silent --dump-header - --output /dev/null "$page$path" | tr -d '\r')
  policy=$(printf '%s\n' "$headers" | sed -n 's/^Content-Security-Policy: //Ip')
  case "; $policy;" in
    # The slash at the end: without it a browser allows that one address, and nothing under it
    *"; default-src 'none';"*"; connect-src 'self' $api $provider/;"*) ;;
    *) fail "the policy of $path is not the expected one: ${policy:-none}" ;;
  esac
  printf '%s\n' "$headers" | grep -qix 'X-Content-Type-Options: nosniff' || fail "$path has no nosniff"
  printf '%s\n' "$headers" | grep -qix 'X-Frame-Options: DENY' || fail "$path may be put in a frame"
done
echo "ok: the page, /config.json and a 404 carry the headers, and the page may call itself, $api and $provider only"

# The file that "ng serve" reads has another address. It must not be in the image: when nginx cannot write its
# template, the default of the image would serve it, and the container would pass for healthy with that address.
compose exec -T web sh -c '[ ! -e /usr/share/nginx/html/config.json ]' || fail "the image holds the config.json of ng serve"
[ "$api" = "http://localhost:8080" ] || fail "/config.json has the address $api, and not the one of the setting"
echo "ok: /config.json has the address of the API of the setting, and the issuer of the tokens"

# The origin that the API says it accepts, with the address the page was given: empty when it accepts none.
allowed() { # <origin> [preflight]
  if [ -z "${2:-}" ]; then set -- "$api/health" --header "Origin: $1"
  else set -- "$api/api/motorcycles/available" --request OPTIONS --header "Origin: $1" \
    --header 'Access-Control-Request-Method: GET' --header 'Access-Control-Request-Headers: authorization'; fi
  headers=$(curl --silent --dump-header - --output /dev/null --retry 10 --retry-delay 1 --retry-all-errors "$@" | tr -d '\r') || fail "the API does not answer"
  printf '%s\n' "$headers" | sed -n 's/^Access-Control-Allow-Origin: //Ip'
}
for preflight in "" preflight; do
  given=$(allowed "$page" $preflight)
  [ "$given" = "$page" ] || fail "the API does not accept the origin of the page ${preflight:+in a preflight} (answered '$given')"
  for other in https://evil.example http://127.0.0.1:4200; do
    given=$(allowed "$other" $preflight)
    [ -z "$given" ] || fail "the API accepts the origin $other ${preflight:+in a preflight} (answered '$given')"
  done
done
echo "ok: the API accepts the origin of the page and no other"

# What a browser asks of the provider when somebody presses "Sign in" (#32)
# The document of the provider is given to any origin, so it is the exchange of the code that tells whether the page is known
given=$(curl --silent --dump-header - --output /dev/null --header "Origin: $page" "$provider/protocol/openid-connect/token" \
  --data client_id=moto-rental-web --data grant_type=authorization_code --data code=none --data-urlencode "redirect_uri=$page/signin/callback" \
  | tr -d '\r' | sed -n 's/^Access-Control-Allow-Origin: //Ip')
[ "$given" = "$page" ] || fail "the identity provider does not let the page exchange its code for tokens (answered '$given')"
sign_in_from() { # <origin of the page>
  curl --silent --output /dev/null --write-out '%{http_code}' --get "$provider/protocol/openid-connect/auth" \
    --data client_id=moto-rental-web --data response_type=code --data scope=openid --data code_challenge_method=S256 \
    --data "code_challenge=$(printf 'A%.0s' $(seq 43))" --data-urlencode "redirect_uri=$1/signin/callback" || true
}
status=$(sign_in_from "$page")
[ "$status" = "200" ] || fail "the identity provider answered $status to a sign-in that comes back to $page, and not 200"
status=$(sign_in_from http://127.0.0.1:4200)
[ "$status" = "400" ] || fail "the identity provider answered $status to a sign-in that comes back to 127.0.0.1, and not 400"
echo "ok: the identity provider lets the page exchange its code, and sends a person back to $page and not to 127.0.0.1"

# The secret goes to curl by the standard input: it is in no command line. Its container is started, not healthy: it may still not listen.
charge_secret=$(sed -n 's/^PAYMENT_CHARGE_SECRET=//p' .env)
simulator="http://localhost:8090"
at_simulator() { # <expected status> <what> <method> <path> [with the secret]
  answer=$({ [ -z "${5:-}" ] || printf 'Authorization: Bearer %s' "$charge_secret"; } | curl --silent --write-out '\n%{http_code}' \
    --retry 10 --retry-delay 1 --retry-all-errors --header @- --request "$3" --data '{"amountInCents":21000,"currency":"BRL"}' "$simulator$4" || true)
  [ "${answer##*$'\n'}" = "$1" ] || fail "the payment simulator answered ${answer##*$'\n'} to $2, and not $1"
  case "$answer" in *'"simulated":true'*) ;; *) fail "the answer of the payment simulator to $2 does not say that it is simulated" ;; esac
  echo "ok: the payment simulator answered $1 to $2, and says that it is simulated"
}
charge="/charges/00000000-0000-4000-8000-000000000067"
at_simulator 401 "a charge with no secret" PUT "$charge"
at_simulator 201 "a charge with the secret" PUT "$charge" secret
at_simulator 404 "the address of the controls, at the port of the charges" GET /mode secret

# The event of that charge (#68). Its rental does not exist: the API acknowledges it, and it is not sent again.
delivery=
for _ in $(seq 1 30); do
  delivery=$(compose logs payment-simulator 2>&1 | grep -o "rental ${charge#/charges/}, attempt .*" | head -n 1 | tr -d '\r' || true)
  [ -n "$delivery" ] && break
  sleep 1
done
[ "${delivery##*, }" = "attempt 1: 204" ] || fail "the API did not acknowledge the event of the simulator: ${delivery:-none was sent}"
status=$(curl --silent --output /dev/null --write-out '%{http_code}' --data '{"type":"payment.confirmed"}' "$url/api/webhooks/payments" || true)
[ "$status" = "400" ] || fail "an event with no signature was answered $status, and not 400"
echo "ok: the API acknowledges an event signed by the simulator at its first attempt, and refuses one with no signature"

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
  answer=$({ [ -z "${3:-}" ] || printf 'Authorization: Bearer %s' "$(bash get-token.sh "$3")"; } | curl --silent --dump-header - --output /dev/null --write-out '%{http_code}' \
    --header @- --header 'Content-Type: application/json' --data "$body" "$url/api/admin/motorcycles" | tr -d '\r' || true)
  status=${answer##*$'\n'}
  [ "$status" = "$1" ] || fail "registering a motorcycle $2 answered $status, and not $1"
  echo "ok: registering a motorcycle $2 answered $1"
}
register 401 "with no token"
register 403 "as the test driver" driver
register 201 "as the test administrator (database and keys of the provider reached)" admin

# One identifier in the header and in every line of the log of that request (#41)
request=$(printf '%s\n' "$answer" | sed -n 's/^X-Request-ID: //Ip')
[ -n "$request" ] || fail "the answer has no X-Request-ID"
lines=$(compose logs --no-log-prefix api 2>&1 | grep -F "$request" || true)
printf '%s\n' "$lines" | grep -q 'Motorcycle created' || fail "the line of the log about the motorcycle has not the identifier $request of the answer"
echo "ok: the identifier of the answer is in the lines of the log of its request"

stored=0
for _ in $(seq 1 30); do
  stored=$(compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -c 'select count(*) from "MotorcycleEvents"' | tr -d '\r' || true)
  [ "$stored" = "1" ] && break
  sleep 1
done
[ "$stored" = "1" ] || { compose logs --tail 40 worker || true; fail "notifications stored for the motorcycle of the cutoff year: ${stored:-none}"; }
echo "ok: the worker sent the event and stored the notification of the motorcycle"

# The line of who consumed the event, and not one of who sent it, which has the identifier also with no trace in the message (#42).
# It is written after the notification is stored.
handled=
for _ in $(seq 1 10); do
  handled=$(compose logs --no-log-prefix worker 2>&1 | grep 'Motorcycle created event .* handled' | grep -F "$request" || true)
  [ -n "$handled" ] && break
  sleep 1
done
[ -n "$handled" ] || fail "the line of the log of the worker about the event has not the identifier $request of the registration"
echo "ok: the identifier of the registration is in the log of the worker, in the line about its event"

# The file has the signature of a PNG and nothing else: what is compared is that the bytes come back as they went.
photo=$(mktemp -d ./.smoke-photo.XXXXXX)
printf '\x89PNG\r\n\x1a\nsmoke test' > "$photo/sent.png"
as_driver() { printf 'Authorization: Bearer %s' "$(bash get-token.sh driver)" | curl --silent --show-error --header @- "$@"; }
driver=$(as_driver --header 'Content-Type: application/json' --data '{"name":"Smoke Test","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}' "$url/api/drivers" \
  | node -e 'console.log(JSON.parse(require("fs").readFileSync(0, "utf8")).data.id)') || fail "the test driver does not sign up"
address="$url/api/drivers/$driver/cnh-image"
status=$(as_driver --output /dev/null --write-out '%{http_code}' --form "file=@$photo/sent.png" "$address" || true)
[ "$status" = "200" ] || fail "sending a licence photo answered $status, and not 200"
status=$(as_driver --output "$photo/read.png" --write-out '%{http_code}' "$address" || true)
[ "$status" = "200" ] || fail "reading the licence photo answered $status, and not 200"
cmp "$photo/sent.png" "$photo/read.png" || fail "the licence photo read is not the one sent"
status=$(curl --silent --output /dev/null --write-out '%{http_code}' "$address" || true)
[ "$status" = "401" ] || fail "reading the licence photo with no token answered $status, and not 401"
echo "ok: a licence photo is stored, read back with the same bytes by its driver, and refused with no token"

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
