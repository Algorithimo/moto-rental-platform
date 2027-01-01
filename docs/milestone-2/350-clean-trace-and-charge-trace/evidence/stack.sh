#!/usr/bin/env bash
# A copy of the stack for the proof of #350, which shares nothing with another one: project i350, names i350_*, every
# published port moved, its own volumes. Run from the repository root:
#   folder=$(bash <this file> up)     writes the copy of the last commit and prints its folder; proof.mjs starts it
#   bash <this file> remove <folder>  removes all of i350 and compares what belongs to others with before
set -euo pipefail
die() { echo "FAIL: $1" >&2; exit 1; }
others() { { docker ps -a --format 'container {{.Names}} {{.State}}'; docker volume ls --format 'volume {{.Name}}'; docker network ls --format 'network {{.Name}}'; } | grep -vE ' (i350|testcontainers)' | sort; }

case "${1:-}" in
  up)
    for port in 45432 45050 45672 45673 40000 44200 48080 48180 48090 48091 48888; do
      ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
    done
    [ -z "$(docker ps -aq --filter label=com.docker.compose.project=i350)$(docker volume ls -q | grep '^i350_' || true)" ] || die "something of i350 exists"
    folder=$(mktemp -d); others > "$folder/before"
    git archive HEAD MotorcycleRental web | tar -x -C "$folder"
    cd "$folder/MotorcycleRental"
    sed -i -E -e '1i name: i350' -e 's/container_name: motorcycle_rental_/container_name: i350_/' -e 's/image: motorcycle-rental-/image: i350-/' \
      -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:4\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:45673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:40000:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:48888:/' \
      -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:4\1:/' docker-compose.yml
    sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:4\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:4\1/g' \
      docker-compose.yml keycloak/import/moto-rental-realm.json
    ! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|18888|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml >&2 || die "the copy still has a name or a port of the real stack"
    echo "$folder" ;;
  remove)
    folder=${2:?the folder that "up" printed}; cd "$folder/MotorcycleRental"
    docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
    docker rmi i350-api i350-worker i350-payment-simulator i350-web >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i350')$(docker volume ls -q | grep '^i350')$(docker images --format '{{.Repository}}' | grep '^i350-')" ] || die "something of i350 is left"
    others | diff "$folder/before" - || die "the containers, volumes or networks of others are not the same"
    echo "ok: nothing of i350 is left, and the containers, volumes and networks of others are the same"
    cd /; rm -rf "${folder:?}" ;;
  *) die "usage: see the top of this file" ;;
esac
