#!/usr/bin/env bash
# Fails when a port of the Compose file is published without a loopback host address, that is, on the network
# (issue #267). It reads the resolved configuration with every profile on, so no service is left out.
# It needs the ".env" file of this folder ("bash init-env.sh").
# Usage: bash MotorcycleRental/check-ports.sh
set -euo pipefail
cd "$(dirname "$0")"

docker compose --profile '*' config --format json | node -e '
  const { services } = JSON.parse(require("fs").readFileSync(0, "utf8"));
  const ports = Object.entries(services).flatMap(([service, s]) => (s.ports ?? []).map(p => ({ service, ...p })));
  const open = ports.filter(p => p.host_ip !== "127.0.0.1" && p.host_ip !== "::1");
  for (const p of open)
    console.log(`FAIL: the port ${p.published ?? "(any)"} of ${p.service} is published on ${p.host_ip || "every address"}, not on the loopback one`);
  if (open.length) process.exit(1);
  console.log(`ok: the ${ports.length} published ports have a loopback address`);
'
