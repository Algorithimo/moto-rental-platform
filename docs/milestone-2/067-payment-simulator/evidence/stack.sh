#!/usr/bin/env bash
# Checks C3 to C7 of the plan of #67, on the Compose project i67: only the simulator, the receiver and, for the last part,
# the container and the proxy of the client agent. Run from the repository root, with MotorcycleRental/.env written:
#   bash docs/milestone-2/067-payment-simulator/evidence/stack.sh up | events | sandbox | remove
set -euo pipefail
export MSYS_NO_PATHCONV=1
here=docs/milestone-2/067-payment-simulator/evidence
compose() { docker compose -p i67 -f MotorcycleRental/docker-compose.yml -f $here/receiver.yml --profile client-agent "$@"; }
failed=0
same() { if [ "$2" = "$3" ]; then echo "  PASS $1: $2"; else echo "  FAIL $1: $2, and not $3"; failed=1; fi; }

# From the container, and to curl by the standard input: never printed, and in no command line
secret() { compose exec -T payment-simulator printenv "$1" | tr -d '\r\n'; }
send() { # <Charges|Controls> <method> <address> [body]
  { printf 'Authorization: Bearer '; secret "$1__Secret"; } | curl --silent --header @- --request "$2" --write-out ' %{http_code}' ${4:+--data "$4"} "$3"
}
charge() { send Charges PUT "http://127.0.0.1:28090/charges/$1" '{"amountInCents":21000,"currency":"BRL"}'; }
mode() { send Controls PUT http://127.0.0.1:28091/mode "{\"mode\":\"$1\"}"; }
answers() { curl --silent --request PUT --data "$1" http://127.0.0.1:28092/answers >/dev/null; }
deliveries() { curl --silent http://127.0.0.1:28092/deliveries; }
of() { deliveries | node -pe "JSON.parse(require('fs').readFileSync(0)).map(d => $1).join(' ')"; }
wait_for() { for _ in $(seq 1 80); do [ "$(deliveries | node -pe 'JSON.parse(require("fs").readFileSync(0)).length')" -ge "$1" ] && return; sleep 1; done; echo "  FAIL $1 deliveries did not arrive"; failed=1; }
rental() { printf '00000000-0000-4000-8000-0000000000%s' "$1"; }
event() { printf 'evt_0000000000004000800000000000%s' "00$1"; }

case "${1:-}" in
  up) compose up --detach --build --no-deps payment-simulator receiver
      for _ in $(seq 1 30); do curl --silent --output /dev/null http://127.0.0.1:28090/ && curl --silent --output /dev/null http://127.0.0.1:28092/ && break; sleep 1; done ;;

  events)
    ok='{"simulated":true}'
    echo "C3. A charge: one delivery, with a good signature"
    answers '[]'
    same "with no secret" "$(curl --silent --request PUT --write-out ' %{http_code}' "http://127.0.0.1:28090/charges/$(rental 01)")" '{"simulated":true,"error":"The secret of this address is missing or wrong."} 401'
    same "the charge" "$(charge "$(rental 01)")" "$ok 201"
    wait_for 1; same "delivery" "$(of '`${d.id} ${d.signature}`')" "$(event 01) good"
    same "body" "$(of 'JSON.stringify({ ...d.body, timestamp: /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(d.body.timestamp) })')" \
      "{\"type\":\"payment.confirmed\",\"timestamp\":true,\"data\":{\"rentalId\":\"$(rental 01)\",\"amountInCents\":21000,\"currency\":\"BRL\",\"simulated\":true}}"

    echo "C4. The receiver answers 500, 500 and 204: three deliveries with growing waits and one id, and then none"
    answers '[500,500]'; charge "$(rental 02)" >/dev/null
    wait_for 3; sleep 25 # the next wait would be of 20 s
    same "deliveries" "$(of '`${d.id} ${d.signature} ${Math.round(d.waited ?? 0)}`')" "$(event 02) good 0 $(event 02) good 5 $(event 02) good 10"

    echo "C5. Each mode"
    same "an unknown one" "$(mode loud | tail -c 3)" 400
    same "refuse" "$(mode refuse)" '{"simulated":true,"mode":"refuse"} 200'
    answers '[]'; same "a charge refused" "$(charge "$(rental 03)")" '{"simulated":true,"error":"The charge of this rental is refused for good."} 422'
    mode twice >/dev/null; charge "$(rental 04)" >/dev/null
    wait_for 2; same "twice, and nothing of the refused one" "$(of 'd.id + " " + d.signature')" "$(event 04) good $(event 04) good"
    mode outOfOrder >/dev/null; answers '[]'; charge "$(rental 05)" >/dev/null; charge "$(rental 06)" >/dev/null
    wait_for 2; same "outOfOrder, asked 05 and then 06" "$(of 'd.id')" "$(event 06) $(event 05)"
    mode invalidSignature >/dev/null; answers '[400]'; charge "$(rental 07)" >/dev/null
    wait_for 1; mode normal >/dev/null; wait_for 2; same "invalidSignature, and normal before the next attempt" "$(of 'd.id + " " + d.signature')" "$(event 07) bad $(event 07) good"
    mode oldEvent >/dev/null; answers '[]'; charge "$(rental 08)" >/dev/null
    wait_for 1; same "oldEvent, signed an hour before" "$(of 'd.signature + " " + Math.round(d.age / 60) + " min"')" "good 60 min"
    mode normal >/dev/null

    echo "C6. Told to stop with an event that waits for its next attempt; then the same charge again"
    answers '[500,500,500,500]'; charge "$(rental 09)" >/dev/null; wait_for 3
    started=$(date +%s); compose stop --timeout 60 payment-simulator 2>/dev/null; took=$(($(date +%s) - started))
    same "stopped in under 10 s, with exit code" "$([ $took -lt 10 ] && docker inspect --format '{{.State.ExitCode}}' i67_payment_simulator)" 0
    compose start payment-simulator 2>/dev/null; sleep 3
    answers '[]'; same "the same charge" "$(charge "$(rental 09)")" "$ok 201"
    wait_for 1; same "the same id" "$(of 'd.id + " " + d.signature')" "$(event 09) good"

    echo; echo "The log of the receiver"; compose logs --no-log-prefix receiver
    echo; echo "The log of the simulator, the lines of the events"; compose logs --no-log-prefix payment-simulator | grep -E '^ +(Event|The event)' | sed 's/^ *//'
    [ $failed = 0 ] && echo "ALL PASS"; exit $failed ;;

  sandbox)
    compose build client-agent egress-proxy >/dev/null 2>&1
    compose up --detach --no-deps egress-proxy >/dev/null 2>&1; sleep 2
    ask() { # <service of the network it asks from> <address> [arguments of curl]
      compose run --rm --no-deps -T --entrypoint curl "$1" --silent --output /dev/null --write-out '%{http_code} %{errormsg}' --max-time 15 "${@:3}" "$2" 2>/dev/null || true
    }
    echo "From the container of the client agent"
    for port in 8080 8081; do
      echo "  directly, port $port:           $(ask client-agent "http://payment-simulator:$port/mode" --noproxy '*')"
      echo "  through the proxy, port $port:  $(ask client-agent "http://payment-simulator:$port/mode" --proxy http://egress-proxy:8888)"
      echo "  by a tunnel of the proxy, $port: $(ask client-agent "http://payment-simulator:$port/mode" --proxy http://egress-proxy:8888 --proxytunnel)"
    done
    echo "The same image and the same request, in the main network, so the check can fail"
    for port in 8080 8081; do
      echo "  port $port: $(docker run --rm --network i67_motorcycle_rental_network --entrypoint curl i67-client-agent --silent --output /dev/null --write-out '%{http_code} %{errormsg}' "http://payment-simulator:$port/mode")"
    done ;;

  remove)
    compose down --volumes --remove-orphans
    docker rmi i67-payment-simulator i67-client-agent i67-egress-proxy 2>/dev/null || true
    docker ps -a --filter name=i67 --format '{{.Names}}'; docker volume ls --filter name=i67 -q; docker network ls --filter name=i67 -q; docker images -q 'i67*' ;;
  *) echo "usage: bash stack.sh up | events | sandbox | remove"; exit 1 ;;
esac
