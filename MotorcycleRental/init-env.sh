#!/usr/bin/env bash
# Writes in the file ".env", which the Compose file reads, a random password for each local service and test person,
# the three secrets of the payment simulator, the key of the storage of the photos and the token of the page of the telemetry.
# In a file that exists it adds only what is missing or empty, so the passwords of a database that already has data are kept.
# Usage: bash MotorcycleRental/init-env.sh
set -euo pipefail
cd "$(dirname "$0")"

random() { head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n'; }
# The form of Standard Webhooks (ADR 0012). 24 bytes need no "=" at the end.
event_secret() { printf 'whsec_%s' "$(head -c 24 /dev/urandom | base64)"; }
# The key of a storage account is in base64, of 64 bytes.
storage_key() { head -c 64 /dev/urandom | base64 | tr -d '\n'; }

# The new file is made beside the old one and takes its place at the end: an interrupted run leaves the old one whole.
umask 077
new=$(mktemp .env.XXXXXX)
trap 'rm -f "$new"' EXIT
if [ -f .env ]; then
  cat .env > "$new"
  [ -z "$(tail -c 1 "$new")" ] || echo >> "$new"
else
  echo "# Written by init-env.sh. Local values of this machine; never commit this file." > "$new"
fi

# Letters and digits only: Keycloak puts the ones of the test people inside the realm file as they are.
added=
for name in POSTGRES_PASSWORD RABBITMQ_PASSWORD PGADMIN_PASSWORD \
  KEYCLOAK_ADMIN_PASSWORD KEYCLOAK_DB_PASSWORD TEST_ADMIN_PASSWORD TEST_DRIVER_PASSWORD \
  PAYMENT_CHARGE_SECRET PAYMENT_CONTROL_SECRET PAYMENT_WEBHOOK_SECRET STORAGE_KEY TELEMETRY_DASHBOARD_TOKEN; do
  # also in the other forms Compose reads: spaces around the name, "export", quotes
  key="^[[:space:]]*(export[[:space:]]+)?$name[[:space:]]*="
  if ! grep -Eq "$key[[:space:]]*[\"']?[^\"'[:space:]]" "$new"; then
    sed -i -E "/$key/d" "$new"
    case "$name" in
      PAYMENT_WEBHOOK_SECRET) value=$(event_secret) ;;
      STORAGE_KEY) value=$(storage_key) ;;
      *) value=$(random) ;;
    esac
    echo "$name=$value" >> "$new"
    added="$added $name"
  fi
done

if [ -z "$added" ]; then
  echo ".env already has every password, kept as it is"
  exit 0
fi
mv "$new" .env
echo ".env: random passwords written for$added"
