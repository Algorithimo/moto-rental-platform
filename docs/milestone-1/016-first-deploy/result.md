# Issue #16: result

## What was done

- `infra/platform.json`, deployed by `infra/platform.sh` with the sign-in of the owner: a Standard container registry with no admin user, a managed identity for the applications with AcrPull on that registry only, a Log Analytics workspace (30 days, daily cap of 0.15 GB) and a Container Apps environment with the Consumption profile alone.
- `infra/api.json`, deployed by `infra/deploy-api.sh`: the API as a container app, public HTTPS on port 8080, from 0 to 1 replica of 0.25 vCPU and 0.5 GiB, with messaging `None`, no database and Swagger on.
- `.github/workflows/deploy.yml`, started by hand: signs in with the federated identity, builds the image, pushes it with the commit as its tag, deploys it and checks the public URL.
- `infra/teardown.sh` also fails when a resource group named after the project is left.

Public URL on 2026-12-22: https://ca-moto-rental-api.victoriousbay-8e2c9249.eastus2.azurecontainerapps.io . It belongs to the environment and changes if the environment is created again.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| GET /health returns 200 at the public URL | `evidence/02-deploy-and-running.txt` (deploy by hand) and `evidence/04-workflow-run.txt` (deploy by the workflow): 200 |
| Swagger UI opens at the public URL | `evidence/05-swagger-public-url.png`, the page in a browser; its document lists 15 routes |
| The service scales to zero when idle | `evidence/02-deploy-and-running.txt`: 1 replica seven minutes after the last request, 0 replicas ("ScaledToZero") at twelve; the next request answered 200 after a start that took 27 seconds |
| Teardown removes everything created here | `evidence/03-teardown.txt`: run against the first deployment; 0 resource groups, 0 resources with the tag, 0 role assignments, the URL stopped answering. Then everything was created again by the scripts |

## What changed from the plan

Nothing in the verification list failed, and the workflow passed at its first run. Two things differ from ADR 0002 and from what was expected, both written in `plan.md` and in the list of decisions (D65 to D70):

- The environment is of the workload profiles type with the Consumption profile only. The type "Consumption only" of the ADR is now called legacy by the documentation.
- The teardown took about 27 minutes, almost all of it waiting for the environment to be deleted. In #13 an empty group went in under two.

Item 11 of the list is open on purpose: the meter "Environment Management Hour" can only be read in the cost analysis two days after the environment was created, from 2026-12-24 on.

## What was learned about the practice

The pyramid paid for itself in the order of the checks. `what-if` showed the exact list of resources before anything was created, which is what the owner had approved; the image started locally with the settings of the cloud showed that the API lives without a database before a single minute of cloud was spent; and the deploy by hand with the script the workflow calls left the pipeline only its own part to prove, the sign-in and the push. The top of the pyramid, the teardown, was the expensive one in time, and it was worth running once: it is the only proof that the cost can be brought back to zero, and creating everything again proved the scripts on an empty subscription.

## For the owner

- **The first request after the idle time takes about 27 seconds.** A visitor who opens the link after some minutes of silence waits that long. It is what scale to zero means with one replica of the smallest size. Keeping one replica always on would use about 657,000 vCPU-seconds a month against a free grant of 180,000. No issue was created for it.
- **The API is public and has no authentication** until #28. Today only `/health`, Swagger and the list of plans answer; the rest needs the database of #18.
- **#19 and #20 stay open.** At the public URL the plans answer 200; the available motorcycles and the notifications need the database.
- The subscription is a free trial with the spending limit on.
- The cost analysis is to be read from 2026-12-24 on, to settle the open point of ADR 0002.
- The registry keeps one image for each deploy; nothing removes old ones yet. Standard includes 100 GB.
- The identity of the pipeline was created again by the teardown test; the four variables of the repository were written again by the script, with new identifiers.
