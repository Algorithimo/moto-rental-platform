# Plan of issue #16: first deploy, the API on a public URL

Approach of the issue: **verification**, with the practice **infrastructure testing pyramid**. No scenario and no unit test: the deliverable is cloud resources and a pipeline. The checks go from the cheapest to the one against the running resource.

Stop of the loop "creating or changing any Azure resource": shown to the owner on 2026-12-22 with the list and the cost; the owner answered "pode seguir".

## What is created

| Resource | Name | Where it is declared |
|---|---|---|
| Registration of the resource providers `Microsoft.App` and `Microsoft.ContainerRegistry` | – | `infra/platform.sh` |
| Container registry, Standard, no admin user, no anonymous pull | `crmotorental` plus a suffix derived from the resource group | `infra/platform.json` |
| Managed identity of the applications, with AcrPull on the registry only | `id-moto-rental-app` | `infra/platform.json` |
| Log Analytics workspace, 30 days, daily cap of 0.15 GB | `log-moto-rental` | `infra/platform.json` |
| Container Apps environment, Consumption profile only | `cae-moto-rental` | `infra/platform.json` |
| Container app of the API: public HTTPS, port 8080, 0 to 1 replica, 0.25 vCPU and 0.5 GiB | `ca-moto-rental-api` | `infra/api.json` |
| Workflow started by hand: build, push, deploy, check of the URL | `.github/workflows/deploy.yml` | – |

The API runs with `Messaging__Provider=None`, `Database__MigrateOnStartup=false` and `Swagger__Enabled=true`, and with no connection string: the database is #18.

## Decisions taken under the standing instruction

1. **Two templates, split by who may deploy them.** `platform.json` grants a role (AcrPull), which Contributor cannot do, so it is deployed by `infra/platform.sh` with the sign-in of the owner. `api.json` grants nothing and is deployed by `infra/deploy-api.sh`, the same script for the pipeline and for a person. The identity of the pipeline keeps Contributor on the group and no more.
2. **Resource Manager templates in JSON, deployed by the CLI.** The Container Apps commands of the CLI are an extension that would have to be downloaded, and Bicep is a download too; a JSON template needs neither, is declarative and is validated before it is applied (`validate`, `what-if`). Terraform stays for Milestone 3 (#44).
3. **A workload profiles environment with the Consumption profile only**, not the type "Consumption only" named in ADR 0002: the documentation now calls that type legacy and the other the default, and says "You aren't billed any plan management charges unless you use a Dedicated workload profile in your environment" ([billing](https://learn.microsoft.com/en-us/azure/container-apps/billing), [environments](https://learn.microsoft.com/en-us/azure/container-apps/environment), read on 2026-12-22).
4. **The image is pulled with a managed identity of the application**, as ADR 0002 says: the registry has no admin user, and nothing stores a password ([image pull with managed identity](https://learn.microsoft.com/en-us/azure/container-apps/managed-identity-image-pull)).
5. **The teardown is proven by running it**, then everything is created again by the scripts. That also proves the scripts on an empty subscription.
6. **Two pull requests.** The identity of the pipeline trusts `main` only, so the workflow cannot run before its file is on `main`. The first pull request carries the scripts, already proven with a deploy made by hand; the second closes the issue with the evidence of the run of the workflow.

## Verification list

| # | Layer | Check | Expected |
|---|---|---|---|
| 1 | Static | `bash -n` on the scripts; the templates parse as JSON; the workflow parses as YAML | no error |
| 2 | Static | `az deployment group validate` and `what-if` of each template | Succeeded; only the resources of the table are created |
| 3 | Local | The image started with the settings of the cloud and no database | `/health` 200, Swagger 200, the process is not root |
| 4 | Deploy | `infra/platform.sh`, twice | exit 0 both times; one resource group in the subscription; AcrPull on the registry only |
| 5 | Deploy | Image pushed, `infra/deploy-api.sh` | prints the public URL |
| 6 | Running | `GET /health` at the public URL (criterion 1) | 200 |
| 7 | Running | Swagger UI and its document at the public URL (criterion 2) | 200, the routes listed |
| 8 | Running | Replicas of the revision after the idle time, then a request (criterion 3) | 0 replicas; the request is answered after a start from zero |
| 9 | Running | `infra/teardown.sh --yes` (criterion 4) | 0 groups, 0 resources with the tag, 0 role assignments, the URL stops answering |
| 10 | Pipeline | `gh workflow run deploy.yml --ref main` | success; the app runs the image of that commit; the URL answers |
| 11 | Cost | The meter "Environment Management Hour" of ADR 0002 | read in the cost analysis two days after the environment was created |
