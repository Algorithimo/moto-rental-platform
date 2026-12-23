# Plan of issue #18: managed PostgreSQL, migrations applied by the pipeline

Approach of the issue: **verification**, with the practice **infrastructure testing pyramid**. One part is code with logic (how the application signs in to the database), and that part follows TDD: the tests are listed below.

Stops of the loop, both answered by the owner on 2026-12-23: creating the server ("pode seguir com a #18"), and the change of region after the first attempt failed ("ok segui com o que recomendou": everything moves to North Central US).

## What happened to the region

The first deployment of the server was refused: "The value of the 'Version' should be in: []". The capabilities of the service for this subscription in East US 2 answer "Subscriptions are restricted from provisioning in this region" (`evidence/01-region.txt`). The subscription is a free trial. East US, West US 2, South Central US and West Europe are restricted too; North Central US, Central US, West US 3, Brazil South and others are not. The owner chose to move the whole environment to North Central US, where the prices of the price list are the same as in East US 2 for the database, Container Apps, the registry, Service Bus and Redis (blob storage is 0.0208 instead of 0.0184 per GB a month). Keeping the API and the database in one region keeps the time of a query out of the path between regions.

That did not hold either. In North Central US the server was accepted and then failed twice with "RegionalAllocationFailed: We do not have sufficient capacity for the requested compute size in this region". The owner allowed trying Central US, West US 3 and Canada Central in that order, with the rest staying where it is; the server was created in Central US at the first attempt. The API (North Central US) and the database (Central US) are in neighbouring regions, and the time of a request is measured at the public URL (item 9).

## What is created

| Resource | Name | Where it is declared |
|---|---|---|
| Registration of the resource provider `Microsoft.DBforPostgreSQL` | – | `infra/database.sh` |
| PostgreSQL flexible server 16, Burstable B1MS, 32 GB with no auto-grow, 7 days of backup, no high availability | `psql-moto-rental-` plus a suffix derived from the resource group | `infra/database.json` |
| Sign-in with Microsoft Entra only (password authentication disabled); administrator: the identity of the pipeline | – | `infra/database.json` |
| Database `motorcycle_rental` | – | `infra/database.json` |
| Firewall rule that admits Azure services (0.0.0.0) | `AllowAllAzureServices` | `infra/database.json` |
| Everything of #13, #14 and #16 again, in North Central US | the same names | the same scripts; `LOCATION` defaults to `northcentralus` |

32 GB is the smallest disk the service offers (the owner asked for less; the list of sizes starts at 32768 MB).

## Decisions taken under the standing instruction or by the owner

1. **No password exists** (owner, 2026-12-23). The server accepts Microsoft Entra tokens only. The application signs in as its managed identity (`id-moto-rental-app`), the pipeline as its own (`id-moto-rental-deploy`); a token lasts minutes. The acceptance criterion "no database credential is versioned" is met by there being none.
2. **Two roles.** The identity of the pipeline is the administrator and applies the migrations. The identity of the applications gets a role that reads and writes rows and cannot create, change or drop a table, nor write the history of the migrations (`infra/database-roles.sql`).
3. **The migrations run in the workflow, before the deploy**, with `dotnet ef database update` (the tool is now in the manifest of the repository). If they fail the job stops and the revision in service is untouched. The API keeps `Database__MigrateOnStartup=false` in the cloud: its role could not apply them anyway.
4. **Network** (owner, 2026-12-23): public endpoint, firewall open to Azure services only, which is where the applications and the runners of the pipeline come from. The documentation says this rule admits "connections from the subscriptions of other customers", so what protects the data is the sign-in: tokens of two identities, TLS required. A private network would bring the fixed charge of the environment.
5. **The setting `Database:Authentication`** (`Password` by default, `ManagedIdentity`), in the style of `Messaging:Provider`. The token source is an interface of `Infrastructure`, so the tests replace it; the real one uses `Azure.Identity`.
6. **The smoke test of a deploy now asks `/health/ready`**, which asks the database: a deploy whose application cannot reach its database fails.
7. **Division of the work**: the code of item 5 and its tests were written by an agent on the branch of the issue; the diff was read in full, the suite and a deliberate break were run again before it was accepted.

## Change of 2026-12-23: the migrations run in a job inside Azure

Item 3 and item 4 above did not hold. The first deploy after the merge stopped at the migrations: the runner could not connect to the server ("Connection timed out"). Item 4 said the runners of the pipeline come from Azure. Since 2026-10-28 that is no longer true: a Linux runner of GitHub [may run outside Azure](https://github.blog/changelog/2026-10-28-github-actions-adds-multi-cloud-compute-to-improve-reliability), and the rule of the firewall admits Azure only. The address of the runner of that run was not read, so this is the cause the documentation gives, not one measured.

The options shown to the owner: a firewall rule for the address of the runner, made and removed at each deploy (what the action of Microsoft for PostgreSQL does, which signs in with a password only); a job inside Azure; the API applying the migrations at its start. The owner chose the job (stop of the loop: it creates a resource) and asked that the security of this path be evaluated before a beta version (RK-29).

| Resource | Name | Where it is declared |
|---|---|---|
| Manual job of Container Apps, 0.25 vCPU and 0.5 GiB, no retry, ten minutes at most, in the environment that exists | `caj-moto-rental-migrate` | `infra/migration-job.json` |

- The image of the job is the target `migrator` of the Dockerfile: `psql`, the migrations as one idempotent SQL script made when the image is built, the grants (`MotorcycleRental/migrator/database-roles.sql`, moved from `infra/`) and `run.sh`. It has no .NET.
- The job signs in to the database with the identity of the pipeline, read from the endpoint of the managed identity, and checks the certificate of the server (`sslmode=verify-full`). It pulls its image with the identity of the applications.
- `infra/migrate-database.sh <image>` deploys the job with the image, starts it, waits for the status of the execution and prints the log of the job, read from the workspace. The workflow builds and pushes the image and calls the script; it no longer needs the .NET SDK.
- A roll back applies no migration.

| # | Layer | Check | Expected |
|---|---|---|---|
| 10 | Static | `bash -n`, the template parses, `validate` and `what-if` of `migration-job.json` | one resource to create |
| 11 | Local | the image of the migrator against a throwaway PostgreSQL 16, twice; with no role; with a host that does not exist | 0 to 5 migrations, then 5 to 5; the grants hold; the two failures exit with an error |
| 12 | Deploy | `infra/migrate-database.sh` by hand, twice, and once with a database that does not exist | the job succeeds and its log is printed; the third fails and prints the message of `psql` |

Items 5 to 9 of the list below stay as they are; item 5 is now proved by the job started by the workflow.

## Test plan of the code (TDD)

| Test | Level | Proves |
|---|---|---|
| `DatabaseAuthenticationSettingTests` | unit | absent means `Password`; `ManagedIdentity` in any letter case; an unknown value stops the start naming the setting |
| `DatabaseSignInRegistrationTests` | unit | with `ManagedIdentity` the token source of the platform is registered, with and without a client id; with `Password` none is |
| `With_a_managed_identity_the_password_of_the_connection_is_the_token_of_the_provider` | integration | a host with no password in the connection string and a fake token source that returns the password of the test container answers `/health/ready` 200 and registers a motorcycle |
| `With_a_managed_identity_a_token_the_database_refuses_leaves_the_API_not_ready` | integration | a wrong token gives 503 |
| `An_unknown_way_of_signing_in_to_the_database_stops_the_start_and_names_the_accepted_ones` | integration | the host does not start |

## Verification list

| # | Layer | Check | Expected |
|---|---|---|---|
| 1 | Static | `bash -n` of the scripts; templates parse; `validate` and `what-if` of `database.json` | only the four resources of the table |
| 2 | Local | `dotnet ef database update` and `database-roles.sql` against a throwaway PostgreSQL 16 | 5 migrations; the role of the applications reads and writes, and is refused on create, drop and on the history |
| 3 | Local | the whole suite, and the new integration test with the token ignored on purpose | 173 and 70 pass; the test fails with 503 |
| 4 | Deploy | teardown of East US 2; bootstrap, identity, platform and database in North Central US | exit 0; resources read back; password authentication disabled |
| 5 | Pipeline | merge of the pull request (criterion 1) | CI, then the deploy: migrations 0 before and 5 after with no manual step, new revision, smoke test with `/health/ready` 200 |
| 6 | Running | create and list a motorcycle at the public URL, restart the revision, list again (criterion 2) | the motorcycle is there after the restart |
| 7 | Static | search of the repository and of the settings of the container app for a password (criterion 3) | none; the server reports `passwordAuth: Disabled` |
| 8 | Running | `/api/motorcycles/available` and `/api/admin/notifications` at the public URL | 200: the open criterion of #19 and #20 |
| 9 | Running | time of a request that reads the database, warm, at the public URL | measured and written in `result.md`; the target of 100 ms is time on the server (NFR-16) |
