#!/usr/bin/env bash
# The proof of #69 on Compose, in a copy of the stack that shares nothing with another one: project i69, names i69_*,
# every published port moved, its own ".env", its own volumes. It removes all of it at the end, and only it.
# Run from the repository root: bash docs/milestone-2/069-live-updates/evidence/stack.sh [commit]
# The tokens go by the standard input and are never printed. Made from the one of #68.
set -euo pipefail
die() { echo "FAIL: $1"; exit 1; }
ok() { echo "ok: $1"; }
here=$(cd "$(dirname "$0")" && pwd)

for port in 45432 45050 45672 45673 40000 44200 48080 48180 48090 48091 48888; do
  ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
done
[ -z "$(docker ps -aq --filter label=com.docker.compose.project=i69)$(docker volume ls -q | grep '^i69_' || true)" ] || die "something of i69 exists"

folder=$(mktemp -d)
others() { { docker ps -a --format 'container {{.Names}}'; docker volume ls --format 'volume {{.Name}}'; } | grep -vE ' (i69|testcontainers)' | sort; }
others > "$folder/before"
git archive "${1:-HEAD}" MotorcycleRental web | tar -x -C "$folder"
cd "$folder/MotorcycleRental"
sed -i -E -e '1i name: i69' -e 's/container_name: motorcycle_rental_/container_name: i69_/' -e 's/image: motorcycle-rental-/image: i69-/' \
  -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:4\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:45673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:40000:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:48888:/' \
  -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:4\1:/' docker-compose.yml
sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:4\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:4\1/g' \
  docker-compose.yml get-token.sh keycloak/import/moto-rental-realm.json
! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|18888|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml || die "the copy still has a name or a port of the real stack"
# The copy has a second driver, with the password of the first
node -e 'const fs = require("fs"), file = "keycloak/import/moto-rental-realm.json", realm = JSON.parse(fs.readFileSync(file));
  const one = realm.users.find(u => u.username === "driver@example.test"), name = "driver2@example.test";
  realm.users.push({ ...one, username: name, email: name }); fs.writeFileSync(file, JSON.stringify(realm));'
sed -i -e 's/admin | driver | /admin | driver | driver2 | /' -e 's/ driver) name=/ driver | driver2) name=/' get-token.sh

pages=()
finish() {
  code=$?
  [ "$code" = 0 ] || docker compose logs --tail 30 worker api | sed -E 's/access_token=[^ "&]+/access_token=<redacted>/g' || true
  [ ${#pages[@]} = 0 ] || kill "${pages[@]}" 2>/dev/null || true
  docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
  docker rmi i69-api i69-worker i69-payment-simulator i69-web >/dev/null 2>&1 || true
  others | diff "$folder/before" - && echo "ok: the containers and volumes of others are the same"
  cd /; rm -rf "$folder"
  exit "$code"
}
trap finish EXIT

bash init-env.sh | sed 's/ written for.*/ written/'
printf 'services:\n  payment-simulator:\n    environment:\n      Webhook__ConfirmAfterSeconds: "0"\n' > docker-compose.override.yml
docker compose up -d --build --wait api worker keycloak payment-simulator > up.log 2>&1 || { tail -n 20 up.log; die "the stack did not start"; }
ok "the stack is up"; SECONDS=0

url=http://127.0.0.1:48080 page=http://localhost:44200
for person in admin driver driver2; do bash get-token.sh $person > "$person.token"; done
as() { # <person> <method> <path> [body] [curl options]: the body of the answer, and the status in a last line
  local person=$1 method=$2 path=$3 body=${4:-}; shift $(($# > 4 ? 4 : $#))
  { printf 'Authorization: Bearer '; cat "$person.token"; } | curl --silent --write-out '\n%{http_code}' --header @- \
    --request "$method" ${body:+--header 'Content-Type: application/json' --data "$body"} "$@" "$url$path"
}
status() { printf '%s' "${1##*$'\n'}"; }
data() { node -e 'const b = JSON.parse(process.argv[1].slice(0, process.argv[1].lastIndexOf("\n"))); console.log((b.data ?? b)[process.argv[2]])' "$1" "$2"; }
register() { # <plate>: a motorcycle of the cutoff year; prints its id
  local answer; answer=$(as admin POST /api/admin/motorcycles "{\"identifier\":\"$1\",\"year\":2024,\"model\":\"Proof\",\"plate\":\"$1\"}")
  [ "$(status "$answer")" = 201 ] || die "the motorcycle $1 answered $answer"; data "$answer" id
}
opens() { # <name> <person> <role of the address> [origin]: an open page, which writes what it is told in <name>.told
  node "$here/page.mjs" listen "$url/api/live/$3" "$1.told" "${@:4}" < "$2.token" & pages+=($!)
  told "$1" open
}
told() { # <page> <message>: waits until the page was told it
  local limit=$((SECONDS + 15))
  until grep -qxF "$2" "$1.told" 2>/dev/null; do [ $SECONDS -lt $limit ] || die "$1 was not told: $2. It has: $(cat "$1.told")"; sleep 0.2; done
}
never() { ! grep -F "$2" "$1.told" || die "$1 was told of $2"; }
asked() { node "$here/page.mjs" status "$url/api/live/$1" "${@:2}"; } # <role> [origin], the token by the standard input
is() { [ "$2" = "$3" ] || die "$1: $2, and not $3"; ok "$1: $2"; }

answer=$(as driver POST /api/drivers '{"name":"Proof","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}')
driver=$(data "$answer" id)
printf '\x89PNG\r\n\x1a\nproof' > photo.png
is "the photo of the licence" "$(status "$(as driver POST "/api/drivers/$driver/cnh-image" "" --form "file=@photo.png")")" 200

echo; echo "L1 (criterion 4, S7): no good token"
is "no token" "$(asked driver < /dev/null)" 401
is "a token changed after it was signed" "$(sed 's/\.[^.]*$/.AAAA/' driver.token | asked driver)" 401
echo; echo "L2 (criterion 4, S8): the address of another role"
is "a driver at the address of the administrator" "$(asked administrator < driver.token)" 403
is "an administrator at the address of the drivers" "$(asked driver < admin.token)" 403
echo; echo "L3 (S9): the page of another site"
is "another site, with a good token" "$(asked driver http://another.example < driver.token)" 403
is "the API itself, which serves no page that needs it" "$(asked driver "$url" < driver.token)" 403
is "the page of the front end" "$(asked driver "$page" < driver.token)" 101
is "a program, with no origin" "$(asked driver < driver.token)" 101

opens D1 driver driver "$page"; opens D1-again driver driver "$page"; opens D3 driver2 driver "$page"; opens A1 admin administrator "$page"
ok "four pages are open: two of D1, one of D3 and one of the administrator"

echo; echo "L4 (criterion 3, S5): a new notification"
motorcycle=$(register PRF1A20); limit=$((SECONDS + 15))
until grep -q notificationAdded A1.told; do [ $SECONDS -lt $limit ] || die "the administrator was not told"; sleep 0.2; done
notification=$(sed -n 's/^notificationAdded {"notificationId":"\(.*\)"}$/\1/p' A1.told)
[[ "$(as admin GET /api/admin/notifications)" == *"$notification"* ]] || die "$notification is not in the list"
ok "the administrator was told notificationAdded $notification, which is in GET /api/admin/notifications"

echo; echo "L5 (criterion 2, S4): a motorcycle rented, and then returned"
# The days of the business, whose time zone is the one of the setting of the API
tomorrow=$(TZ="<-03>3" date -d tomorrow +%F)
rent() { local answer; answer=$(as driver POST /api/rentals "{\"motorcycleId\":\"$1\",\"plan\":\"Days7\"}"); [ "$(status "$answer")" = 201 ] || die "renting answered $answer"; data "$answer" id; }
rental=$(rent "$motorcycle")
for p in D1 D1-again D3; do told $p "availabilityChanged {\"motorcycleId\":\"$motorcycle\",\"available\":false}"; done
is "the return" "$(status "$(as driver POST "/api/rentals/$rental/return" "{\"returnDate\":\"$tomorrow\"}")")" 200
for p in D1 D1-again D3; do told $p "availabilityChanged {\"motorcycleId\":\"$motorcycle\",\"available\":true}"; done
ok "the pages of both drivers were told not available, and then available"

echo; echo "L6 (criterion 1, S1 and S6): the payment, by the simulator"
for p in D1 D1-again; do told $p "paymentChanged {\"rentalId\":\"$rental\",\"status\":\"Paid\"}"; done
# A later notice of each proves that the payment would have come before it
second=$(register PRF1A21); rent "$second" > /dev/null
told D3 "availabilityChanged {\"motorcycleId\":\"$second\",\"available\":false}"
limit=$((SECONDS + 15)); until [ "$(grep -c notificationAdded A1.told)" = 2 ]; do [ $SECONDS -lt $limit ] || die "no second notification"; sleep 0.2; done
for p in D3 A1; do never $p paymentChanged; never $p "$rental"; done
for p in D1 D1-again D3; do never $p notificationAdded; never $p "$driver"; done; never A1 availabilityChanged
ok "both pages of D1 were told Paid, and neither D3 nor the administrator, who had a later notice each"
echo "what D1 was told:"; sed 's/^/  /' D1.told; echo "what D3 was told:"; sed 's/^/  /' D3.told; echo "what the administrator was told:"; sed 's/^/  /' A1.told

echo; echo "L7: the API stops with the four pages open"
before=$SECONDS; docker compose stop api > /dev/null 2>&1
is "the code it ends with" "$(docker inspect -f '{{.State.ExitCode}}' i69_api)" 0
for p in D1 D1-again D3 A1; do grep -q '^closed' $p.told || die "$p is still open"; done
ok "every page was closed, in $((SECONDS - before)) s"

echo; echo "L8: no token in any log"
docker compose logs --no-log-prefix api > api.log 2>&1; docker compose logs > all.log 2>&1
grep -qF '/api/live/driver' api.log || die "the search would not see the request"
for person in admin driver driver2; do
  signature=$(sed 's/.*\.//' $person.token); [ ${#signature} -gt 100 ] || die "no token of $person"
  ! printf '%s\n' "$signature" | grep -qF -f - all.log || die "the token of $person is in a log"
done
! grep -q 'access_token' all.log || die "the query is in a log"
grep -F '/api/live/' api.log | sed -E 's/^[^/]*(\/api)/\1/' | cut -c1-110 | sort | uniq -c | sort -rn | head -n 8
ok "$(wc -l < all.log) lines of all the containers: the requests of the channel are there by their path, and no token"
echo; echo "the checks took $SECONDS s, with the stack up"
echo "STACK PROOF PASSED"
