#!/usr/bin/env bash
# The checks V4, V5 and V7 of the plan, against the copy of the stack made by local-copy.sh and already up.
# No token and no password is printed: only who called, what was asked and the status.
# Usage (from the repository root): bash <this file> matrix|provider|log <folder of the copy>
set -euo pipefail
folder="$2/MotorcycleRental"; url=http://127.0.0.1:8080; none=00000000-0000-0000-0000-000000000000
compose() { docker compose -p i28 --project-directory "$folder" "$@"; }
token() { bash "$folder/get-token.sh" "$1"; }
ask() { # <token or nothing> <method> <address> [body]
  local kind='application/json'; case "$3" in */cnh-image) kind='multipart/form-data; boundary=b' ;; esac
  { [ -z "$1" ] || printf 'Authorization: Bearer %s' "$1"; } | curl -s -o /dev/null --max-time 30 -w '%{http_code}' -H @- -X "$2" ${4:+-H "Content-Type: $kind" --data-binary "$4"} "$url$3"
}
case "$1" in
  matrix)
    admin=$(token admin); driver=$(token driver); wrong=0
    printf '%-58s %-9s %-7s %s\n' 'request' 'no token' 'driver' 'administrator'
    # "yes" is any answer of the endpoint itself: neither 401 nor 403
    while read -r method address no dr ad body; do
      got="$(ask '' "$method" "$address" "$body") $(ask "$driver" "$method" "$address" "$body") $(ask "$admin" "$method" "$address" "$body")"
      read -r a b c <<< "$got"; mark=
      for pair in "$no $a" "$dr $b" "$ad $c"; do
        read -r want status <<< "$pair"
        case "$want:$status" in yes:401 | yes:403 | yes:5* | yes:000) mark='  NOT AS THE MATRIX' ;; yes:*) ;; *) [ "$want" = "$status" ] || mark='  NOT AS THE MATRIX' ;; esac
      done
      [ -z "$mark" ] || wrong=1
      printf '%-58s %-9s %-7s %s%s\n' "$method ${address//$none/\{id\}}" "$a" "$b" "$c" "$mark"
    done <<ROWS
GET /health yes yes yes
GET /health/ready yes yes yes
GET /api/rentals/plans yes yes yes
GET /swagger/index.html yes yes yes
GET /swagger/v1/swagger.json yes yes yes
GET /health/outbox 401 403 yes
GET /api/admin/motorcycles 401 403 yes
GET /api/admin/motorcycles/$none 401 403 yes
POST /api/admin/motorcycles 401 403 yes {}
PUT /api/admin/motorcycles/$none/plate 401 403 yes {"plate":"ABC1D23"}
DELETE /api/admin/motorcycles/$none 401 403 yes
GET /api/admin/notifications 401 403 yes
GET /api/motorcycles/available 401 yes yes
POST /api/drivers 401 yes 403 {}
POST /api/drivers/$none/cnh-image 401 yes 403 --b--
GET /api/drivers/$none 401 yes yes
GET /api/drivers/by-identifier/nobody 401 yes yes
POST /api/rentals 401 yes 403 {}
POST /api/rentals/$none/simulate-return 401 yes 403 {}
POST /api/rentals/$none/return 401 yes 403 {}
GET /api/rentals/$none 401 yes yes
GET /api/rentals/driver/$none 401 yes yes
GET /nothing-here 401 404 404
PATCH /api/admin/motorcycles 401 405 405
ROWS
    [ $wrong = 0 ] && echo "every row is as the matrix" ;;
  provider)
    good=$(token driver)
    say() { printf '%-62s %s\n' "$1" "$2"; }
    say 'provider up, good token' "$(ask "$good" GET /api/motorcycles/available)"
    compose stop keycloak >/dev/null 2>&1
    say 'F1: provider stopped, keys in memory, good token' "$(ask "$good" GET /api/motorcycles/available)"
    compose restart api >/dev/null 2>&1
    until [ "$(curl -s -o /dev/null -w '%{http_code}' "$url/health")" = 200 ]; do sleep 1; done
    say 'F2: API restarted, no key: good token' "$(ask "$good" GET /api/motorcycles/available)"
    say 'F2: no token' "$(ask '' GET /api/motorcycles/available)"
    say 'F2: the plans, with the good token' "$(ask "$good" GET /api/rentals/plans)"
    say 'F2: readiness' "$(ask '' GET /health/ready)"
    started=$(docker inspect -f '{{.State.StartedAt}}' i28_api)
    compose up -d --wait keycloak >/dev/null 2>&1
    good=$(token driver)
    say 'provider back, good token' "$(ask "$good" GET /api/motorcycles/available)"
    [ "$started" = "$(docker inspect -f '{{.State.StartedAt}}' i28_api)" ] && echo 'the API was not restarted in between' ;;
  log)
    log=$(compose logs --no-log-prefix api)
    echo "one entry of each kind of caller:"
    grep 'Request completed' <<< "$log" | grep -v 'Caller: anonymous' | tail -n 1
    grep 'Request completed' <<< "$log" | grep 'Caller: anonymous' | tail -n 1
    echo "entries of requests: $(grep -c 'Request completed' <<< "$log")"
    for person in admin driver; do
      sub=$(bash "$folder/get-token.sh" "$person" --claims | sed -n 's/.*"sub":"\([^"]*\)".*/\1/p')
      echo "entries whose caller is the sub of the test $person: $(grep -c "Caller: $sub " <<< "$log" || true)"
    done
    echo "lines with an e-mail of a test person, a name of one or a piece of a token: $(grep -cE 'example\.test|Test (Admin|Driver)|eyJ' <<< "$log" || true)" ;;
esac
