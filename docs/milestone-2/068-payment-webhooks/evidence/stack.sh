#!/usr/bin/env bash
# The proof of #68 on Compose, in a copy of the stack that shares nothing with another one: project i68, names i68_*,
# every published port moved, its own ".env", its own volumes. It removes all of it at the end, and only it.
# Run from the repository root: bash docs/milestone-2/068-payment-webhooks/evidence/stack.sh [commit]
# The secrets are read from the containers, go by the standard input and are never printed.
set -euo pipefail
die() { echo "FAIL: $1"; exit 1; }
ok() { echo "ok: $1"; }

for port in 45432 45050 45672 45673 40000 44200 48080 48180 48090 48091; do
  ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
done
[ -z "$(docker ps -aq --filter label=com.docker.compose.project=i68)$(docker volume ls -q | grep '^i68_' || true)" ] || die "something of i68 exists"

folder=$(mktemp -d)
others() { { docker ps -a --format 'container {{.Names}}'; docker volume ls --format 'volume {{.Name}}'; } | grep -vE ' (i68|testcontainers)' | sort; }
others > "$folder/before"
git archive "${1:-HEAD}" MotorcycleRental web | tar -x -C "$folder"
cd "$folder/MotorcycleRental"
sed -i -E -e '1i name: i68' -e 's/container_name: motorcycle_rental_/container_name: i68_/' -e 's/image: motorcycle-rental-/image: i68-/' \
  -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:4\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:45673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:40000:/' \
  -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:4\1:/' docker-compose.yml
sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:4\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:4\1/g' \
  -e 's/-p motorcycle-rental-smoke/-p i68/' docker-compose.yml smoke-test.sh get-token.sh keycloak/import/moto-rental-realm.json
! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml || die "the copy still has a name or a port of the real stack"

finish() {
  code=$?
  [ "$code" = 0 ] || docker compose logs --tail 30 worker api || true
  docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
  docker rmi i68-api i68-worker i68-payment-simulator i68-web >/dev/null 2>&1 || true
  others | diff "$folder/before" - && echo "ok: the containers and volumes of others are the same"
  cd /; rm -rf "$folder"
  exit "$code"
}
trap finish EXIT

bash init-env.sh | sed 's/ written for.*/ written/'
# Short waits, by settings only: the event right after the charge, its first repeat after 1 s, the charge asked again after 5 s
cat > docker-compose.override.yml <<'Y'
services:
  payment-simulator:
    environment:
      Webhook__ConfirmAfterSeconds: "0"
      Webhook__FirstRetrySeconds: "1"
  worker:
    environment:
      Payments__AskAgainAfterSeconds: "5"
Y
docker compose up -d --build --wait api worker keycloak payment-simulator >/dev/null 2>&1 || die "the stack did not start"
ok "the stack is up"

url=http://127.0.0.1:48080
worker_secret() { docker exec i68_worker printenv Payments__Secret | tr -d '\r\n'; }
control_secret() { docker exec i68_payment_simulator printenv Controls__Secret | tr -d '\r\n'; }
as() { # <person> <method> <path> [body] [curl options]: the body of the answer, and the status in a last line
  local person=$1 method=$2 path=$3 body=${4:-}; shift $(($# > 4 ? 4 : $#))
  printf 'Authorization: Bearer %s' "$(bash get-token.sh "$person")" | curl --silent --write-out '\n%{http_code}' --header @- \
    --request "$method" ${body:+--header 'Content-Type: application/json' --data "$body"} "$@" "$url$path"
}
status() { printf '%s' "${1##*$'\n'}"; }
data() { node -e 'const b = JSON.parse(process.argv[1].slice(0, process.argv[1].lastIndexOf("\n"))); console.log((b.data ?? b)[process.argv[2]])' "$1" "$2"; }
sql() { docker compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -F ' ' -c "$1" | tr -d '\r'; }
payment() { sql "select \"$2\" from \"Payments\" where \"RentalId\" = '$1'"; }
until_is() { # <seconds> <expected> <command...>
  local limit=$((SECONDS + $1)) expected=$2; shift 2
  while [ "$("$@")" != "$expected" ]; do [ $SECONDS -lt $limit ] || die "not in time: $* is not $expected, but $("$@")"; sleep 1; done
}
register() { # <plate>: a motorcycle of the cutoff year; prints its id
  local answer; answer=$(as admin POST /api/admin/motorcycles "{\"identifier\":\"$1\",\"year\":2024,\"model\":\"Proof\",\"plate\":\"$1\"}")
  [ "$(status "$answer")" = 201 ] || die "the motorcycle $1 answered $answer"; data "$answer" id
}
# The days of the business, whose time zone is the one of the setting of the API
day() { TZ="<-03>3" date -d "$1" +%F; }
tomorrow=$(day tomorrow)
rent() { local answer; answer=$(as driver POST /api/rentals "{\"motorcycleId\":\"$motorcycle\",\"plan\":\"Days7\"}"); [ "$(status "$answer")" = 201 ] || die "renting answered $answer"; data "$answer" id; }
body="{\"returnDate\":\"$tomorrow\"}"
give_back() { as driver POST "/api/rentals/$1/return" "$2" "${@:3}"; } # <rental> <body> [curl options]
returned() { # <rental>: returns it and checks the answer, one day used and six with a penalty of 20 per cent: 30.00 + 36.00
  local answer; answer=$(give_back "$1" "$body"); [ "$(status "$answer") $(data "$answer" finalAmount)" = "200 66" ] || die "the return answered $answer"
}
mode() { control_secret | sed 's/^/Authorization: Bearer /' | curl --silent --fail --output /dev/null --header @- --request PUT --data "{\"mode\":\"$1\"}" http://127.0.0.1:48091/mode || die "the mode $1"; }
events_secret() { docker exec i68_api printenv Payments__Webhook__Secret | tr -d '\r\n'; }
said() { local answer; answer=$(as driver GET "/api/rentals/$1"); [ "$(status "$answer")" = 200 ] || die "the rental answered $answer"; data "$answer" paymentStatus; }
row() { sql "select \"Status\", \"EventId\", \"ConfirmedAt\", \"UpdatedAt\" from \"Payments\" where \"RentalId\" = '$1'"; }
sent() { docker compose logs --no-log-prefix payment-simulator 2>&1 | grep -oE "Event [^ ]+ of the rental $1, attempt [0-9]+: .*" | tr -d '\r' || true; }
answers() { sent "$1" | sed 's/.*: //' | sort -u | tr '\n' ' '; }
count() { sent "$1" | wc -l | tr -d ' '; }
# <rental> <cents> <how many>: signs events and sends them at the same moment; the secret comes by the standard input
deliver() { events_secret | node -e '
  const [url, rentalId, cents, times] = process.argv.slice(1), { createHmac, randomUUID } = require("crypto");
  const key = Buffer.from(require("fs").readFileSync(0, "utf8").slice(6), "base64"), id = "evt_" + randomUUID(), time = Math.floor(Date.now() / 1000);
  const body = JSON.stringify({ type: "payment.confirmed", timestamp: new Date().toISOString(), data: { rentalId, amountInCents: +cents, currency: "BRL" } });
  const headers = { "webhook-id": id, "webhook-timestamp": time, "webhook-signature": "v1," + createHmac("sha256", key).update(`${id}.${time}.${body}`).digest("base64") };
  Promise.all(Array.from({ length: +times }, () => fetch(url, { method: "POST", headers, body }).then(a => a.status))).then(all => console.log(all.join(" ")));
' "$url/api/webhooks/payments" "$@"; }
charge_by_hand() { worker_secret | sed 's/^/Authorization: Bearer /' | curl --silent --output /dev/null --write-out '%{http_code}' --header @- --request PUT --data "{\"amountInCents\":$2,\"currency\":\"BRL\"}" "http://127.0.0.1:48090/charges/$1"; }

motorcycle=$(register PRF1A20)
answer=$(as driver POST /api/drivers '{"name":"Proof","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}')
driver=$(data "$answer" id)
printf '\x89PNG\r\n\x1a\nproof' > photo.png
answer=$(as driver POST "/api/drivers/$driver/cnh-image" "" --form "file=@photo.png")
[ "$(status "$answer")" = 200 ] || die "the photo answered $answer"

echo; echo "C1 (criterion 1): a return is paid by itself, once"
r1=$(rent); returned "$r1"; until_is 15 Paid said "$r1"
[ "$(sql "select count(*) from \"Payments\" where \"Status\" = 'Paid' and \"EventId\" is not null and \"ConfirmedAt\" is not null")" = 1 ] || die "the row of C1"
ok "the driver returned the rental, 66.00, and reads paymentStatus \"Paid\"; the table has one event and one time: $(row "$r1")"

echo; echo "C2 (criteria 2 and 5): the same event twice"
mode twice; r2=$(rent); returned "$r2"; until_is 15 2 count "$r2"
sent "$r2"; [ "$(answers "$r2")" = "204 " ] && [ "$(sent "$r2" | cut -d' ' -f2 | sort -u | wc -l)" = 1 ] || die "not one event with two answers 204"
docker compose logs api 2>&1 | grep -q "The rental $r2 was already paid" || die "the second delivery is not in the log"
before=$(row "$r2"); sleep 2; [ "$(row "$r2")" = "$before" ] || die "the row changed"
ok "sent twice, answered 204 twice, and the row was written once"
mode normal; docker compose stop worker >/dev/null 2>&1
r3=$(rent); returned "$r3"; [ "$(said "$r3")" = Waiting ] || die "paid with no event"
given=$(deliver "$r3" 6600 2); [ "$given" = "204 204" ] || die "two at once: $given"
[ "$(docker compose logs api 2>&1 | grep -c "The rental $r3 was paid")" = 1 ] || die "not one change"
ok "two deliveries of one event at the same moment: $given, one change: $(row "$r3")"

echo; echo "C6: an event of another amount"
r4=$(rent); returned "$r4"; given=$(deliver "$r4" 6601 1)
[ "$given $(said "$r4")" = "204 Waiting" ] || die "another amount: $given"
ok "answered 204, and the rental of 6600 cents still waits after an event of 6601"
docker compose start worker >/dev/null 2>&1; until_is 60 Paid said "$r4"; ok "the worker started, and the event of the right amount paid it"

echo; echo "C3 (criterion 3): an event with a wrong signature, and an old one"
for wrong in invalidSignature oldEvent; do
  mode "$wrong"; rental=$(rent); returned "$rental"; until_is 15 "400 " answers "$rental"
  [ "$(said "$rental")" = Waiting ] || die "$wrong was believed"; refused=$(count "$rental")
  mode normal; until_is 60 Paid said "$rental"
  ok "mode $wrong: answered 400 ($refused so far) with the rental waiting; back to normal the same rental was paid"
done

echo; echo "C4 (criterion 4): an event of a rental that does not exist"
nobody=00000000-0000-4000-8000-000000000068
[ "$(charge_by_hand "$nobody" 6600)" = 201 ] || die "the charge by hand"
until_is 15 1 count "$nobody"; sleep 5
[ "$(sent "$nobody" | sed 's/.*, //')" = "attempt 1: 204" ] || die "it was sent again: $(sent "$nobody")"
ok "$(sent "$nobody"); 5 s later, with a first repeat after 1 s, it was not sent again"

echo; echo "C7: no secret and no body in any log"
docker exec i68_api sh -c 'echo word-of-control-68 > /proc/1/fd/1'
docker compose logs > all.log 2>&1
grep -q word-of-control-68 all.log || die "the search would not see what is written"
for secret in "$(events_secret)" "$(worker_secret)" "$(control_secret)"; do [ -n "$secret" ] || die "an empty secret"; ! printf '%s\n' "$secret" | grep -qF -f - all.log || die "a secret is in the log"; done
found=$(grep -oE '.{0,60}(payment\.confirmed|amountInCents|v1,[A-Za-z0-9+/]{43}=).{0,20}' all.log | head -n 3 || true)
[ -z "$found" ] || die "a body or a signature is in the log: $found"
ok "$(wc -l < all.log) lines of all the containers: the word of control is there, and no secret, body or signature"
docker compose down --volumes >/dev/null 2>&1

echo; echo "C5 (criterion 5): the smoke test, in this same copy. First with two different secrets of the events, to see it fail"
printf 'services:\n  api:\n    environment:\n      Payments__Webhook__Secret: whsec_%s\n' "$(openssl rand -base64 32)" > docker-compose.override.yml
if bash smoke-test.sh > smoke-red.log 2>&1; then die "the smoke test passed with two secrets"; fi
grep '^FAIL: the API did not acknowledge' smoke-red.log || die "it failed for another reason: $(grep '^FAIL' smoke-red.log)"
rm docker-compose.override.yml
echo; bash smoke-test.sh 2>&1 | grep -E '^(ok|FAIL|SMOKE)'
echo; echo "STACK PROOF PASSED"
