#!/usr/bin/env bash
# Writes the file ".env" that the Compose file reads, with a random password for each local service.
# It does nothing when the file exists, so the passwords of a database that already has data are kept.
# Usage: bash MotorcycleRental/init-env.sh
set -euo pipefail
cd "$(dirname "$0")"

if [ -f .env ]; then
  echo ".env already exists: kept as it is"
  exit 0
fi

random() { head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n'; }

umask 077
{
  echo "# Written by init-env.sh. Local values of this machine; never commit this file."
  echo "POSTGRES_PASSWORD=$(random)"
  echo "RABBITMQ_PASSWORD=$(random)"
  echo "PGADMIN_PASSWORD=$(random)"
} > .env
echo ".env written with new random passwords"
