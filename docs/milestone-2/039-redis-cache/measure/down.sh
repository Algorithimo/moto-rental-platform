#!/usr/bin/env bash
# Removes only what up.sh created: containers named bench39-*, their unnamed volumes and the network bench39.
docker ps -aq --filter name='^bench39-' | xargs -r docker rm -fv
docker network rm bench39
