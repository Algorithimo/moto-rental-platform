#!/usr/bin/env bash
# The proof of #41 on Compose, in a copy of the stack that shares nothing with another one: project i41, names i41_*,
# every published port moved, its own ".env", its own volumes. Run from the repository root, in this order:
#   folder=$(bash <this file> up [commit])   starts the copy with that commit (HEAD); prints its folder
#   bash <this file> prove <folder>          C1 and C2 by the API, with the data C4 looks for; prints the address of the trace, for the browser
#   bash <this file> failures <folder>       C5: a rental with the dashboard stopped, and another with it back
#   bash <this file> silent <folder>         C5: the API and the worker stop while the dashboard is silent
#   bash <this file> smoke <folder>          C6: the smoke test in the copy, first with a wrong address, to see it fail
#   bash <this file> remove <folder>         removes all of i41 and compares what belongs to others with before
# No secret and no token is printed.
set -euo pipefail
die() { echo "FAIL: $1" >&2; exit 1; }
ok() { echo "ok: $1"; }
others() { { docker ps -a --format 'container {{.Names}} {{.State}}'; docker volume ls --format 'volume {{.Name}}'; docker network ls --format 'network {{.Name}}'; } | grep -vE ' (i41|testcontainers)' | sort; }
url=http://127.0.0.1:48080
company=12345678000195 licence=12345678901 name="Proof Of The Traces"

as() { # <person> <method> <path> [body] [curl options]: the body, the identifier of the answer and its status in the last lines
  local person=$1 method=$2 path=$3 body=${4:-}; shift $(($# > 4 ? 4 : $#))
  printf 'Authorization: Bearer %s' "$(bash get-token.sh "$person")" | curl --silent --write-out '\n%header{x-request-id}\n%{http_code}' --header @- \
    --request "$method" ${body:+--header 'Content-Type: application/json' --data "$body"} "$@" "$url$path"
}
status() { printf '%s' "$1" | tail -n 1; }
request() { printf '%s' "$1" | tail -n 2 | head -n 1; }
data() { node -e 'const b = JSON.parse(process.argv[1].split("\n").slice(0, -2).join("\n")); console.log(b.data[process.argv[2]])' "$1" "$2"; }
# Several drivers cannot be made with one test person, so each rental is returned before the next
rent() {
  answer=$(as driver POST /api/rentals "{\"motorcycleId\":\"$(cat motorcycle)\",\"plan\":\"Days7\"}")
  [ "$(status "$answer")" = 201 ] || die "renting answered $answer"
}
give_back() {
  local returned; returned=$(as driver POST "/api/rentals/$(data "$answer" id)/return" "{\"returnDate\":\"$(TZ='<-03>3' date -d tomorrow +%F)\"}")
  [ "$(status "$returned")" = 200 ] || die "the return answered $returned"
}
logs_of() { docker compose logs --no-log-prefix api 2>&1 | grep -F "$1" | tr -d '\r'; }

command=${1:-}; [ "$command" = up ] || { folder=${2:?the folder that "up" printed}; cd "$folder/MotorcycleRental"; }
case "$command" in
  up)
    for port in 45432 45050 45672 45673 40000 44200 48080 48180 48090 48091 48888; do
      ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
    done
    [ -z "$(docker ps -aq --filter label=com.docker.compose.project=i41)$(docker volume ls -q | grep '^i41_' || true)" ] || die "something of i41 exists"
    folder=$(mktemp -d); others > "$folder/before"
    git archive "${2:-HEAD}" MotorcycleRental web | tar -x -C "$folder"
    cd "$folder/MotorcycleRental"
    sed -i -E -e '1i name: i41' -e 's/container_name: motorcycle_rental_/container_name: i41_/' -e 's/image: motorcycle-rental-/image: i41-/' \
      -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:4\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:45673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:40000:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:48888:/' \
      -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:4\1:/' docker-compose.yml
    sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:4\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:4\1/g' \
      -e 's/-p motorcycle-rental-smoke/-p i41/' docker-compose.yml smoke-test.sh get-token.sh keycloak/import/moto-rental-realm.json
    ! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|18888|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml >&2 || die "the copy still has a name or a port of the real stack"
    bash init-env.sh >&2
    docker compose up -d --build --wait api worker keycloak payment-simulator telemetry >/dev/null 2>&1 || die "the stack did not start"
    echo "$folder" ;;
  prove)
    answer=$(as admin POST /api/admin/motorcycles '{"identifier":"PRF4A41","year":2024,"model":"Proof","plate":"PRF4A41"}')
    [ "$(status "$answer")" = 201 ] || die "the motorcycle answered $answer"; data "$answer" id > motorcycle
    answer=$(as driver POST /api/drivers "{\"name\":\"$name\",\"cnpj\":\"$company\",\"birthDate\":\"1990-05-15\",\"cnhNumber\":\"$licence\",\"cnhType\":\"A\"}")
    [ "$(status "$answer")" = 201 ] || die "the sign-up answered $answer"; driver=$(data "$answer" id)
    printf '\x89PNG\r\n\x1a\nproof' > photo.png
    answer=$(as driver POST "/api/drivers/$driver/cnh-image" "" --form "file=@photo.png"); [ "$(status "$answer")" = 200 ] || die "the photo answered $answer"
    answer=$(as driver GET "/api/drivers/$driver"); [ "$(status "$answer")" = 200 ] || die "the driver answered $answer"
    rent; id=$(request "$answer")
    echo "C1 (criterion 1): the rental answered 201 with X-Request-ID $id"
    echo "$id" > trace; echo "the trace, for the browser: /traces/detail/$id"
    echo; echo "C2 (criterion 2): the lines of the log of the API with that identifier"
    logs_of "$id"
    [ "$(logs_of "$id" | grep -c "Request completed: POST /api/rentals - Status: 201")" = 1 ] && [ "$(logs_of "$id" | grep -c 'Rental created')" = 1 ] || die "the log has not both lines"
    [ "$(logs_of "$id" | wc -l | tr -d ' ')" = 2 ] || die "a line that is not expected"
    ok "both lines of the request, and no other"
    give_back ;;
  failures)
    docker compose stop telemetry >/dev/null 2>&1; rent; lost=$(request "$answer"); give_back
    ok "with the dashboard stopped a rental answered 201: $lost"
    sleep 10 # a batch leaves every 5 seconds: it has to be tried while nobody is there
    docker compose start telemetry >/dev/null 2>&1; sleep 10; rent; request "$answer" > trace-after; give_back
    ok "with the dashboard back, and nothing else restarted, a rental answered 201: $(cat trace-after)"
    echo "$lost" > trace-lost; sleep 10 ;;
  silent)
    docker compose pause telemetry >/dev/null 2>&1; rent; ok "with the dashboard silent a rental answered 201: $(request "$answer")"; give_back
    SECONDS=0; docker compose stop api worker >/dev/null 2>&1; took=$SECONDS
    codes=$(docker inspect --format '{{.Name}} {{.State.ExitCode}}' i41_api i41_worker | tr '\n' ' ')
    ! grep -q 137 <<< "$codes" || die "killed: $codes"
    ok "both stopped by themselves in $took s with the dashboard silent, with the codes: $codes"
    docker compose unpause telemetry >/dev/null 2>&1 ;;
  smoke)
    docker compose down --volumes >/dev/null 2>&1
    cp docker-compose.yml whole.yml
    sed -i '/^  worker:/,/^  keycloak-db:/ s#http://telemetry:18890#http://telemetri:18890#' docker-compose.yml
    if bash smoke-test.sh > smoke-red.log 2>&1; then die "the smoke test passed with a wrong address in the worker"; fi
    grep -E '^(worker sends|FAIL)' smoke-red.log
    mv whole.yml docker-compose.yml
    echo; bash smoke-test.sh 2>&1 | grep -E '^(ok|FAIL|SMOKE)' ;;
  remove)
    docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
    docker rmi i41-api i41-worker i41-payment-simulator i41-web >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i41')$(docker volume ls -q | grep '^i41')" ] || die "something of i41 is left"
    others | diff "$folder/before" - || die "the containers, volumes or networks of others are not the same"
    ok "nothing of i41 is left, and the containers, volumes and networks of others are the same"
    cd /; rm -rf "${folder:?}" ;;
  *) die "usage: see the top of this file" ;;
esac
