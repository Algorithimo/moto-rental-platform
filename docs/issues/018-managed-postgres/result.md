# Issue #18: result

## What was done

- A PostgreSQL flexible server (16, B1MS, 32 GB) in the resource group of the project, declared in `infra/database.json` and created by `infra/database.sh`. It has no password: it accepts Microsoft Entra tokens only.
- The API signs in with its managed identity (`Database:Authentication=ManagedIdentity`), as a role that reads and writes rows and cannot change a table.
- The migrations are applied before each deploy by a job that runs inside Azure (`infra/migration-job.json`, image of the target `migrator`), signed in as the identity of the pipeline. The workflow builds the image, starts the job through `infra/migrate-database.sh` and waits.
- The smoke test of a deploy asks `/health/ready`, which asks the database. The teardown removes the database with the group.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| A merge that adds a migration applies it with no manual step | The merge of #156 started CI, then the deploy, which built the migrator, started the job and went on only after it succeeded (`evidence/04-pipeline-and-running.txt`). That run found the five migrations applied: the job had applied them, 0 before and 5 after, when it was first started by hand with the same script (`evidence/03-migration-job.txt`). See "For the owner" |
| Creating and listing a motorcycle works at the public URL and survives a restart | Created and listed; the revision was restarted and a new replica listed the same motorcycle (`evidence/04`). The row of the check was removed afterwards |
| No database credential is versioned | There is none to version: the server reports password authentication disabled and no administrator login; the settings of the container app carry a host and the name of a role, and the app has no secret (`evidence/04`) |

The open criterion of #19 and #20 was checked in the same session: `/api/motorcycles/available`, `/api/rentals/plans` and `/api/admin/notifications` answer 200 at the public URL.

## What changed from the plan

Three things did not hold, each written in `plan.md` when it happened.

1. **The region.** East US 2 is closed to a free trial for this service, North Central US had no capacity for the size, and the failed attempt left the name of the server taken. The environment is in North Central US and the database in Central US.
2. **Who reaches the database.** The plan had the workflow connect to the database from the runner. The first deploy timed out there: a runner of GitHub may be outside Azure since 2026-10-28, and the firewall admits Azure only. The owner chose a job inside Azure over opening the firewall to the runner at each deploy.
3. **How the migrations travel.** With the job, `dotnet ef database update` gave way to one idempotent SQL script made when the image is built and applied with `psql`.

## Time of a request

Measured from a machine in Brazil, warm, 12 requests each (`evidence/04`). The wait for the first byte after the handshake was 140 ms at the median for `/health`, which asks nothing, and 157 ms for the list of motorcycles, which makes one query. Most of both is the trip to the region. The query to a database in the neighbouring region adds about 15 ms. This is not the measure of NFR-16, which is time on the server: that one belongs to #138.

## What was learned about the practice

The pyramid paid for itself at the bottom and failed at the top. `validate` and `what-if` caught the template mistakes for nothing. What they cannot see is what the account and the network allow: a region closed to the subscription, a region with no capacity, a firewall that does not admit the caller. Each of those appeared only at the real deployment. Two habits come out of it: ask the service what the subscription may do before choosing where (the capabilities), and check a path with the caller that will use it. The claim that the runner came from Azure was read in a page and never tried.

## For the owner

- **Criterion 1 is proved in two halves.** No merge has added a migration since the job exists. The pipeline starting the job with no manual step is proved, and the job applying migrations to an empty database is proved, in two different runs. The first issue that adds a migration (#56 or #73) proves them together.
- **Security before a beta version**, as asked: the list is in `docs/milestones.md` under IOC, and it is RK-29. In short: the firewall admits every address of Azure, and the job carries the identity of the pipeline, which administers the database and can change the group.
- A deploy takes about four minutes now instead of two: the second image, the job, and the wait for its log.
- The registry keeps two images for each merge.
- Not confirmed: that the twelve free months cover the server in Central US. The cost analysis shows it from 2026-12-24 on (open point of ADR 0002).
- The notifications endpoint answers an empty list in the cloud: there is no broker there until #23.
- The API is public with no sign-in until #28 (RK-01): anyone with the address can register and delete motorcycles.
