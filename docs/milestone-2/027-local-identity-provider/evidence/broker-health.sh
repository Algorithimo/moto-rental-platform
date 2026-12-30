#!/usr/bin/env bash
# Is a RabbitMQ that a health check calls healthy already listening? Throwaway containers, removed at the end.
# Run: bash broker-health.sh "ping" ; bash broker-health.sh "-q check_port_connectivity"
set -euo pipefail
name=i27-broker-health; trap 'docker rm -fv $name >/dev/null 2>&1' EXIT
for round in 1 2 3 4 5; do
  docker run -d --name $name rabbitmq:3-management-alpine >/dev/null
  # Before the server wrote its cookie, a diagnostics command would write one that the server cannot read.
  docker exec $name sh -c "until [ -s /var/lib/rabbitmq/.erlang.cookie ]; do sleep 0.1; done
    until rabbitmq-diagnostics $1 >/dev/null 2>&1; do sleep 0.2; done
    tries=0; until nc -z 127.0.0.1 5672; do tries=\$((tries + 1)); sleep 0.1; done
    echo \"round $round, $1: healthy; connections refused after that, one each 0.1 s: \$tries\""
  docker rm -fv $name >/dev/null
done
