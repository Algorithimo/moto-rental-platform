# Result of #267: the local stack answers on the machine only

## What was done

- The five published ports of `MotorcycleRental/docker-compose.yml` are on `127.0.0.1`. The numbers did not change. The issue says six; the file has five (database, AMQP, management page, pgAdmin, API).
- `MotorcycleRental/check-ports.sh` reads the resolved configuration with every profile on and refuses a port whose host address is not a loopback one. The smoke test runs it before building.
- README: the stack answers only on the machine, a running stack keeps its old ports, and the variables of the API run by `dotnet` use `127.0.0.1`.
- `perf/outbox-baseline.sh`: `127.0.0.1` instead of `localhost`.
- On Linux the loopback address keeps other machines out from Docker Engine 28.0.0 on; the README and RK-41 say so ([Docker documentation](https://docs.docker.com/engine/network/port-publishing/)).
- The smoke test now needs Node on the machine; the README says so.
- RK-41 points to NFR-03, which is about secrets: no requirement is closer to who can reach a local service, so it was left.
- `perf/README.md`: k6 joins the network of the API container instead of asking the address of the host.
- RK-41 in the register; D139 to D141; PA-64 and PA-65.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| Loopback address on every published port, every profile | met | [before](evidence/01-check-before.txt), [after](evidence/02-check-after.txt), [open forms refused](evidence/03-check-refuses.txt) |
| `localhost` answers; database and broker accept | in part (PA-64): other host ports for the database and the broker | [04](evidence/04-localhost-and-network.txt) |
| No port at the network address | in part (PA-64): same copy | [04](evidence/04-localhost-and-network.txt) |
| Pipeline fails on an open port, passes on the final file | met: failure seen; the pass is the check of the pull request | [09](evidence/09-pipeline-red.txt) |
| `smoke-test.sh` passes locally and in the pipeline | in part (PA-64): locally in the copy; the pipeline runs the real file | [05](evidence/05-smoke-local.txt) |
| README steps with the API outside the containers | in part (PA-64): same copy | [06](evidence/06-api-outside-containers.txt) |
| Local measurement of `perf/README.md` | met on Windows with Docker Desktop, with the container name of the copy; the page says Linux and macOS were not run | [08](evidence/08-k6-local.txt) |
| Risk row and 0 problems | met | [10](evidence/10-suite-and-checkers.txt) |

The characterization connects and gives the database and no-broker outputs already recorded ([07](evidence/07-characterization.txt)). `perf/outbox-baseline.sh` now gives `127.0.0.1` in its two lines of variables, so that a new measurement stays comparable with the recorded baseline, and ran with exit 0 from a copy against throwaway containers published on `127.0.0.1` ([11](evidence/11-outbox-baseline.txt)). That proves the connection; it is not a measurement. The characterization script still uses `localhost` (PA-65).

## Not checked at the public URL

The published environment does not use the Compose file, so no request to the public URL can show this change. The deploy after the merge still has to pass.

## What differs from the plan

- The plan said a line for `::1` would be added if a `localhost` client failed. None failed, but on Windows a client that tries `::1` first waits about 2 s for each new connection (first `/health/ready` 2.90 s with `localhost`, 0.83 s with `127.0.0.1`). The README was changed instead of the file (D139).

## What was learned about the practice

The smoke test is where the check fits: it fails in seconds, before any image is built. A check of the resolved configuration covers the services the smoke test never starts, which a connection test would not.
