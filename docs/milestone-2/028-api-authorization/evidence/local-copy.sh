#!/usr/bin/env bash
# A copy of the local stack that shares nothing with the one of this machine: names i28*; the database, pgAdmin and the broker on other ports,
# project i28, its own ".env". The API stays on 8080 and Keycloak on 8180, which the realm file fixes, the front end on 4200, and the payment simulator on 8090 and 8091. Every check of #28 that starts a container runs in it.
# Run from the repository root:
#   folder=$(bash <this file> make [commit])     a new temporary folder with that commit (HEAD); prints it
#   bash <this file> change <folder> [commit]    puts another commit in the same folder and keeps its ".env"
#   bash <this file> remove <folder>             removes all of i28 and compares what belongs to others with before
set -euo pipefail
die() { echo "$1" >&2; exit 1; }
mine() { docker ps -aq --filter label=com.docker.compose.project=i28; }

others() {
  docker ps -a --format 'container {{.Names}} {{.State}}' | grep -v '^container i28' | sort || true
  docker volume ls --format 'volume {{.Name}}' | grep -v '^volume i28' | sort || true
  docker network ls --format 'network {{.Name}}' | grep -v '^network i28' | sort || true
  docker images --format 'image {{.Repository}}:{{.Tag}}' | grep -vE '^image (i28|quay.io/keycloak/)' | sort || true
}

unpack() { # <folder> <commit>
  # "web" is there since #31: an older commit has no such folder
  git archive "$2" MotorcycleRental $(git ls-tree -d --name-only "$2" web) | tar -x -C "$1"
  cd "$1/MotorcycleRental"
  sed -i -E -e '1i name: i28' -e 's/container_name: motorcycle_rental_/container_name: i28_/' \
    -e 's/image: motorcycle-rental-/image: i28-/' \
    -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:2\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:35672:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:38888:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:30000:/' docker-compose.yml
  sed -i "s/-p motorcycle-rental-smoke/-p i28/" smoke-test.sh
  # every published port and every fixed name of the copy has to be the one of the copy
  ! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|18888|10000):|container_name: motorcycle|image: motorcycle' docker-compose.yml || die "the copy still has a name or a port of the real stack"
}

case "${1:-}" in
  make)
    [ -z "$(mine)" ] || die "there are containers of i28 already"
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i28')" ] || die "a container named i28 exists"
    [ -z "$(docker volume ls -q | grep '^i28_')" ] || die "a volume of i28 exists"
    for port in 25432 25050 25672 35672 38888 30000 4200 8080 8180 8090 8091; do
      ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
    done
    folder=$(mktemp -d); others > "$folder/before"
    (unpack "$folder" "${2:-HEAD}")
    echo "$folder" ;;
  change) (unpack "$2" "${3:-HEAD}") ;;
  remove)
    docker compose -p i28 --profile client-agent down --volumes --remove-orphans 2>/dev/null
    docker rmi i28-api i28-worker i28-payment-simulator i28-web i28-client-agent i28-egress-proxy >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i28')$(docker volume ls -q | grep '^i28')$(docker network ls --format '{{.Name}}' | grep '^i28')$(docker images -q 'i28*')" ] || die "something of i28 is left"
    echo "nothing of i28 is left"
    others | diff "$2/before" - && echo "the containers, volumes, networks and images of others are the same"
    rm -rf "${2:?}" ;;
  *) die "usage: bash local-copy.sh make [commit] | change <folder> [commit] | remove <folder>" ;;
esac
