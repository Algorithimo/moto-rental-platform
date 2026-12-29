Approach: verification

# Plan of #267: publish the local ports on the machine itself only

## Practice

Smoke test: a check of the resolved Compose configuration, run by the smoke test of the pipeline, seen failing before the file changes and once on purpose in the pipeline.

## Alternatives considered

- Infrastructure testing pyramid: it is for cloud resources; this file is local.
- A test in the .NET suite that reads the YAML: it would not see what Compose resolves (profiles, long and short syntax).
- A connection to the network address inside the pipeline: it proves only the services the smoke test starts, not pgAdmin or the ones behind a profile. Done once by hand instead.
- `localhost` or `::1` in the file: one address for each port is enough; `127.0.0.1` exists on every system. A second line for `::1` is added only if a `localhost` client fails.

## Verification list

| # | Command or action | Expected |
|---|---|---|
| 1 | `bash MotorcycleRental/check-ports.sh` before and after the change | before: exit 1, five ports named; after: exit 0 |
| 2 | The same check on copies with a port with no address, with `0.0.0.0`, and in a service behind a profile | exit 1 each time |
| 3 | Stack of a temporary copy (other names and ports, same host address): `localhost` to API, management, pgAdmin, database, broker | all answer |
| 4 | The same stack, each of the five ports at the network address of the machine | refused |
| 5 | `smoke-test.sh`, locally in the copy and in the pipeline; red once on a draft sample pull request | passes; red run fails in the check |
| 6 | README steps with the API run by `dotnet` against the containers of the copy | `/health/ready` 200 |
| 7 | Characterization of #4 from a copy against throwaway containers on loopback | same result as recorded |
| 8 | k6 command of `perf/README.md`, rewritten to not use the host address | runs on Windows; the page says Linux was not run |
| 9 | `check-artifacts.mjs`, `check-plan.mjs`, reference checker, whole suite | 0 problems, 0 failures |
