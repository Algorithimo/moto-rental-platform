#!/usr/bin/env bash
# The proof of #320 on Compose, in a copy of the stack that shares nothing with another one: project i320, names i320_*,
# every published port moved, its own ".env", its own volumes. It removes all of it at the end, and only it.
# Run from the repository root: bash docs/milestone-2/320-charge-request/evidence/stack.sh [commit]
# The secrets are read from the containers, go by the standard input and are never printed.
set -euo pipefail
die() { echo "FAIL: $1"; exit 1; }
ok() { echo "ok: $1"; }

for port in 45432 45050 45672 45673 40000 44200 48080 48180 48090 48091; do
  ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
done
[ -z "$(docker ps -aq --filter label=com.docker.compose.project=i320)$(docker volume ls -q | grep '^i320_' || true)" ] || die "something of i320 exists"

folder=$(mktemp -d)
others() { { docker ps -a --format 'container {{.Names}}'; docker volume ls --format 'volume {{.Name}}'; } | grep -vE ' (i320|testcontainers)' | sort; }
others > "$folder/before"
git archive "${1:-HEAD}" MotorcycleRental web | tar -x -C "$folder"
cd "$folder/MotorcycleRental"
sed -i -E -e '1i name: i320' -e 's/container_name: motorcycle_rental_/container_name: i320_/' -e 's/image: motorcycle-rental-/image: i320-/' \
  -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:4\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:45673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:40000:/' \
  -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:4\1:/' docker-compose.yml
sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:4\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:4\1/g' \
  -e 's/-p motorcycle-rental-smoke/-p i320/' docker-compose.yml smoke-test.sh get-token.sh keycloak/import/moto-rental-realm.json
! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml || die "the copy still has a name or a port of the real stack"

finish() {
  code=$?
  [ "$code" = 0 ] || docker compose logs --tail 30 worker api || true
  docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
  docker rmi i320-api i320-worker i320-payment-simulator i320-web >/dev/null 2>&1 || true
  others | diff "$folder/before" - && echo "ok: the containers and volumes of others are the same"
  cd /; rm -rf "$folder"
  exit "$code"
}
trap finish EXIT

bash init-env.sh | sed 's/ written for.*/ written/'
docker compose up -d --build --wait api worker keycloak payment-simulator >/dev/null 2>&1 || die "the stack did not start"
ok "the stack is up"

url=http://127.0.0.1:48080
worker_secret() { docker exec i320_worker printenv Payments__Secret | tr -d '\r\n'; }
control_secret() { docker exec i320_payment_simulator printenv Controls__Secret | tr -d '\r\n'; }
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
accepted() { sql "select \"AcceptedAt\" is not null from \"Payments\" where \"RentalId\" = '$1'"; }
notified() { sql "select count(*) from \"MotorcycleEvents\" where \"MotorcycleId\" = '$1'"; }
register() { # <plate>: a motorcycle of the cutoff year; prints its id
  local answer; answer=$(as admin POST /api/admin/motorcycles "{\"identifier\":\"$1\",\"year\":2024,\"model\":\"Proof\",\"plate\":\"$1\"}")
  [ "$(status "$answer")" = 201 ] || die "the motorcycle $1 answered $answer"; data "$answer" id
}
# The days of the business, whose time zone is the one of the setting of the API
day() { TZ="<-03>3" date -d "$1" +%F; }
tomorrow=$(day tomorrow); yesterday=$(day yesterday)
rent() { local answer; answer=$(as driver POST /api/rentals "{\"motorcycleId\":\"$motorcycle\",\"plan\":\"Days7\"}"); [ "$(status "$answer")" = 201 ] || die "renting answered $answer"; data "$answer" id; }
body="{\"returnDate\":\"$tomorrow\"}"
give_back() { as driver POST "/api/rentals/$1/return" "$2" "${@:3}"; } # <rental> <body> [curl options]
returned() { # <rental>: returns it and checks the answer, one day used and six with a penalty of 20 per cent: 30.00 + 36.00
  local answer; answer=$(give_back "$1" "$body"); [ "$(status "$answer") $(data "$answer" finalAmount)" = "200 66" ] || die "the return answered $answer"
}
mode() { control_secret | sed 's/^/Authorization: Bearer /' | curl --silent --fail --output /dev/null --header @- --request PUT --data "{\"mode\":\"$1\"}" http://127.0.0.1:48091/mode || die "the mode $1"; }
charge_by_hand() { worker_secret | sed 's/^/Authorization: Bearer /' | curl --silent --output /dev/null --write-out '%{http_code}' --header @- --request PUT --data "{\"amountInCents\":$2,\"currency\":\"BRL\"}" "http://127.0.0.1:48090/charges/$1"; }
health() { local answer; answer=$(as admin GET /health/charges); [ "$(status "$answer")" = 200 ] || die "/health/charges answered $answer"; printf '%s' "${answer%$'\n'*}"; }

motorcycle=$(register PRF1A20)
answer=$(as driver POST /api/drivers '{"name":"Proof","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}')
driver=$(data "$answer" id)
printf '\x89PNG\r\n\x1a\nproof' > photo.png
answer=$(as driver POST "/api/drivers/$driver/cnh-image" "" --form "file=@photo.png")
[ "$(status "$answer")" = 200 ] || die "the photo answered $answer"

echo; echo "C1 (criterion 1): a return is charged by itself, of the amount it answered"
r1=$(rent); returned "$r1"; until_is 10 t accepted "$r1"
[ "$(sql "select \"AmountInCents\", \"Status\", \"Attempts\" from \"Payments\" where \"RentalId\" = '$r1'")" = "6600 Waiting 0" ] || die "the payment of C1"
[ "$(charge_by_hand "$r1" 6600) $(charge_by_hand "$r1" 6601)" = "200 409" ] || die "the provider has another amount"
ok "the return answered 66.00; the payment has 6600 cents and was accepted; the provider says 200 to 6600 and 409 to 6601"

echo; echo "C2 and C9 (criteria 2 and 9): the provider is stopped"
docker compose stop payment-simulator >/dev/null 2>&1
r2=$(rent); returned "$r2"; sleep 20
attempts=$(payment "$r2" Attempts); [ "$attempts" -ge 2 ] || die "only $attempts attempts"
ok "the return answered 200 with 66.00; 20 s later: $attempts attempts, last error \"$(payment "$r2" LastError)\""
echo "/health/charges to the administrator: $(health)"
[ "$(status "$(as driver GET /health/charges)")" = 403 ] || die "the driver reads /health/charges"
ok "/health/charges answers 403 to the driver"
docker compose start payment-simulator >/dev/null 2>&1
until_is 90 t accepted "$r2"; ok "the provider is back, and the charge was accepted with nobody doing anything; now $(health)"

echo; echo "C3 (criterion 3): a repeated return, and two at once"
r3=$(rent)
first=$(give_back "$r3" "$body" --header "Idempotency-Key: proof-320"); again=$(give_back "$r3" "$body" --header "Idempotency-Key: proof-320" --dump-header headers.txt)
[ "$first" = "$again" ] && [ "$(status "$first")" = 200 ] && grep -qi '^Idempotency-Replayed: true' headers.txt || die "the repeated return: $again"
r4=$(rent); token=$(bash get-token.sh driver)
for i in 1 2; do printf 'Authorization: Bearer %s' "$token" | curl --silent --output /dev/null --write-out '%{http_code}\n' --header @- --header 'Content-Type: application/json' --data "$body" "$url/api/rentals/$r4/return" > "two.$i" & done; wait
[ "$(sort two.1 two.2 | tr -d "\r" | tr "\n" " ")" = "200 409 " ] || die "two returns at once: $(cat two.1 two.2)"
[ "$(sql "select count(*) from \"Payments\" where \"RentalId\" in ('$r3', '$r4')")" = 2 ] || die "not one payment for each"
ok "with the key the same answer came back, replayed; two at once: 200 and 409; one payment for each rental"

echo; echo "C4 (criterion 4, in part): the same charge asked for again"
until_is 10 t accepted "$r3"
before=$(payment "$r3" AcceptedAt); sql "update \"Payments\" set \"NextAttemptAt\" = now() where \"RentalId\" = '$r3'" >/dev/null
sleep 4; [ "$(payment "$r3" AcceptedAt)" != "$before" ] || die "it was not asked for again"
docker compose logs worker 2>&1 | grep -q "charge of rental $r3: answered 200" || die "the log has no 200"
ok "asked for again, the provider answered 200: it had that charge. The lost answer itself is test 37"

echo; echo "C5 (criterion 5): what is not a return asks for nothing"
r5=$(rent); rows=$(sql 'select count(*) from "Payments"')
[ "$(status "$(as driver POST "/api/rentals/$r5/simulate-return" "$body")")" = 200 ] || die "the simulation"
[ "$(status "$(give_back "$r5" "{\"returnDate\":\"$yesterday\"}")")" = 409 ] || die "a return of yesterday was not refused"
[ "$(sql 'select count(*) from "Payments"')" = "$rows" ] || die "a payment was stored"
ok "a simulation answered 200 and a return of yesterday 409; no payment was stored"

echo; echo "C6 and C8 (criteria 6 and 8): the worker is stopped, and the client sends an amount"
docker compose stop worker >/dev/null 2>&1
answer=$(give_back "$r5" "{\"returnDate\":\"$tomorrow\",\"finalAmount\":1,\"amount\":1,\"amountInCents\":1}")
[ "$(status "$answer") $(data "$answer" finalAmount) $(payment "$r5" AmountInCents) $(payment "$r5" Attempts)" = "200 66 6600 0" ] || die "C8: $answer"
ok "the return with an amount of 1 answered 66.00 and stored 6600 cents, with 0 attempts while no worker runs"
docker compose start worker >/dev/null 2>&1; until_is 60 t accepted "$r5"; ok "the worker started, and the charge was accepted"

echo; echo "C7 (criterion 7): a notification does not wait for the provider"
prompt() { # <plate> <how the provider is>
  local id started=$SECONDS; id=$(register "$1"); until_is 10 1 notified "$id"
  [ "$(accepted "$waiting")" = f ] || die "no charge was waiting"
  ok "with the provider $2 and a charge waiting, the notification was stored in $((SECONDS - started)) s; last error \"$(payment "$waiting" LastError)\""
}
docker compose stop payment-simulator >/dev/null 2>&1
waiting=$(rent); returned "$waiting"; sleep 6; prompt PRF1A21 stopped
docker compose start payment-simulator >/dev/null 2>&1; until_is 90 t accepted "$waiting"
docker compose pause payment-simulator >/dev/null 2>&1
waiting=$(rent); returned "$waiting"; sleep 12; prompt PRF1A22 "paused (silent)"
docker compose unpause payment-simulator >/dev/null 2>&1; until_is 90 t accepted "$waiting"
printf 'services:\n  worker:\n    environment:\n      Payments__Secret: not-the-secret\n' > wrong.yml
docker compose -f docker-compose.yml -f wrong.yml up -d --no-deps worker >/dev/null 2>&1
waiting=$(rent); returned "$waiting"; sleep 6; prompt PRF1A23 "refusing the secret"
docker compose logs worker > wrong.log 2>&1
grep -qiE '(fail|error|crit).*' wrong.log && grep -q "charge of rental $waiting was not accepted in attempt 1: answered 401" wrong.log || die "no 401 in the log"
docker compose up -d --no-deps worker >/dev/null 2>&1; until_is 90 t accepted "$waiting"
ok "with the secret corrected the charge was accepted, with nobody touching the row"

echo; echo "C10 (FT-120): the provider refuses the charge for good"
mode refuse; r6=$(rent); returned "$r6"; until_is 10 Refused payment "$r6" Status
mode normal; sleep 12
[ "$(sql "select \"Status\", \"Attempts\", \"LastError\" from \"Payments\" where \"RentalId\" = '$r6'")" = "Refused 1 answered 422" ] || die "asked for again"
ok "refused, with 1 attempt and no other 12 s later, with the provider back to normal; now $(health)"
r7=$(rent); returned "$r7"; until_is 10 t accepted "$r7"; ok "the driver rented again, and that charge was accepted"

echo; echo "C9 (criterion 9): no secret in any log"
docker exec i320_worker sh -c 'echo word-of-control-320 > /proc/1/fd/1'
docker compose logs > all.log 2>&1; cat wrong.log >> all.log
grep -q word-of-control-320 all.log || die "the search would not see what is written"
for secret in "$(worker_secret)" "$(control_secret)" not-the-secret; do ! printf '%s\n' "$secret" | grep -qF -f - all.log || die "a secret is in the log"; done
[ "$(sql "select count(*) from \"Payments\" where \"LastError\" like '%ecret%'")" = 0 ] || die "a secret in the table"
ok "$(wc -l < all.log) lines of all the containers: the word of control is there, and none of the secrets"

echo; echo "C11 (criterion 10): the smoke test, in this same copy"
docker compose down --volumes >/dev/null 2>&1
bash smoke-test.sh 2>&1 | grep -E '^(ok|FAIL|SMOKE)'
echo; echo "STACK PROOF PASSED"
