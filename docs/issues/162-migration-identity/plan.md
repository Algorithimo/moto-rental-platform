# Plan of issue #162: an identity of its own for the migration job

Approach of the issue: **verification**, with the practice **infrastructure testing pyramid** (static, local, deploy, running), kept by the owner on 2026-12-24. On the same day the owner approved creating the identity and changing the administrator of the database. Cost: zero, a user-assigned managed identity has no charge.

## Today and after

| | Today | After |
|---|---|---|
| The job signs in to the database as | `id-moto-rental-deploy`, the identity of the pipeline | `id-moto-rental-migrate`, used by nothing else |
| Role of that identity on the resource group | Contributor | none, on any resource |
| Administrators of the server | `id-moto-rental-deploy` | `id-moto-rental-migrate` |
| Owner of the tables | the administrator | `migrations_owner`, a role with no login that the administrator works as |
| Default privileges for the applications | of the administrator | of `migrations_owner` |

What this does not close: the identity of the pipeline is still Contributor, so through Resource Manager it can deploy the job with another image or add an administrator to the server. The change takes the rights on the group away from what runs inside the job, and the direct sign-in to the database away from the pipeline.

## Where things are declared

- The identity is in `infra/platform.json`, next to the one of the applications. It cannot be in `database.json`: the name of an administrator resource is the object id of the identity, and Resource Manager refuses `reference` in a name (known hurdle of #18), so the identity must exist before that template is deployed.
- The administrator is in `infra/database.json`, as before. Both are deployed with the sign-in of the owner.
- `infra/migration-job.json`, deployed by the pipeline, only references identities.
- The removal of an administrator is `infra/remove-database-administrator.sh`, apart from `infra/database.sh`: a deployment does not remove what its template stopped naming, and running `database.sh` again does not undo a removal (the service drops the role in the server).

## Options

| Option | Outcome |
|---|---|
| A role with no login owns the tables and the administrator works as it | **Chosen.** What the old administrator owns can be handed over by the two administrators alone, and no table depends on who administers |
| Reassign the tables straight to the new identity | The old administrator would have to be a member of the new one, a grant that only a superuser can make here |
| Keep the identity of the pipeline as administrator and take Contributor away from it | The pipeline could not deploy |

A later change of administrator is less than this one, but it is not a single grant: PostgreSQL 16 records who made a grant, so an administrator that granted `migrations_owner` to its successor cannot be removed while that grant exists (tried on a local PostgreSQL 16). The successor then makes another role with no login, reassigns the tables to it and drops `migrations_owner`; after that the old administrator can be removed.

## The transition

Done by `MotorcycleRental/migrator/run.sh` when `PREVIOUS_ADMIN_ROLE` is given. The order matters:

| # | Signed in as | SQL |
|---|---|---|
| 1 | new | `create role migrations_owner nologin`; `grant migrations_owner to <new> with inherit true, set true`; `grant usage, create on schema public to migrations_owner`; only if the previous one still owns something: `grant migrations_owner to <previous> with inherit true, set true` |
| 2 | previous, one transaction | `reassign owned by <previous> to migrations_owner`; `alter default privileges in schema public revoke all on tables from <applications>`; the same for sequences |
| 3 | new | `revoke migrations_owner from <previous>`; a report of what the previous one still owns or has granted, in every database; then the normal run |

`REASSIGN OWNED` asks for the privileges of both roles, so the grant to the previous one needs `inherit true` besides `set true`. `DROP OWNED` was not used: it would also clear the default privileges, but would drop any object still owned. The privileges of the applications on the tables are kept by the reassign, so the API does not lose access at any moment.

In every run, a table of `public` that does not belong to `migrations_owner` stops the job before the migrations, with a message that names `PREVIOUS_ADMIN_ROLE`.

## Verification list

| # | Layer | Check | Expected |
|---|---|---|---|
| 1 | Static | `bash -n` of the scripts; `validate` and `what-if` of the three templates (`evidence/03-static.txt`) | platform: one identity to create; database: one administrator to create; job: identities and settings changed; nothing deleted |
| 2 | Local | `bash docs/issues/162-migration-identity/local-transition-test.sh` with the migrator of before (`evidence/01-local-red.txt`) and with the new one (`evidence/02-local-green.txt`) | fails; then `PASS` |
| 3 | Deploy | the runbook below, steps 1 to 4 | the output of each step |
| 4 | Azure | role assignments of the new identity; administrators; identities of the job (criteria 1 and 2) | none; only `id-moto-rental-migrate`; the ones of the applications and of the migrations |
| 5 | Azure | `platform.sh`, `database.sh`, `migrate-database.sh` and `remove-database-administrator.sh` again (criterion 4) | exit 0, nothing changes |
| 6 | Pipeline | a deploy of `main` after the merge (criterion 3) | the job succeeds with `5 before, 5 after` |
| 7 | Running | `/health/ready` at the public URL; create and list a motorcycle (criteria 3 and 5) | 200; the motorcycle is listed |

What the local test cannot prove: the real privileges of `azure_pg_admin` (the test uses a plain role that owns `public`), the function `pgaadauth_create_principal`, the sign-in with tokens, that the service accepts two administrators of this kind, and how it removes one (the test uses `DROP ROLE` as a superuser). Steps 1 to 4 prove them, and each stops before the next.

## Runbook

Run by the owner's sign-in, from the branch of the issue, **before the merge**: the merge deploys the new template, which needs the identity and the hand-over. From step 2 until the merge, nothing else is merged into `main` and no deploy is started: the migrator of `main` signs in as the old administrator, which no longer reads the tables, so that deploy would stop at the migrations (the revision in service would stay).

### 1. Create the identity and add it as a second administrator

```bash
az login
bash infra/platform.sh
bash infra/database.sh
server=$(az postgres flexible-server list --resource-group rg-moto-rental --query "[0].name" --output tsv | tr -d '\r')
az postgres flexible-server microsoft-entra-admin list --resource-group rg-moto-rental --server-name "$server" --query "[].principalName" --output tsv
```

Expected: `ok: identity id-moto-rental-migrate for the migration job, with no role`; `administrator id-moto-rental-migrate`; then two names, `id-moto-rental-deploy` and `id-moto-rental-migrate`.

To go back: `ADMIN_IDENTITY=id-moto-rental-deploy bash infra/remove-database-administrator.sh id-moto-rental-migrate`. The pipeline works as before all the time.

### 2. The transition: the job with both identities

```bash
registry=$(az acr list --resource-group rg-moto-rental --query "[0].name" --output tsv | tr -d '\r')
image="$registry.azurecr.io/moto-rental-migrator:$(git rev-parse HEAD)"
az acr login --name "$registry"
docker build --target migrator --tag "$image" MotorcycleRental && docker push "$image"
PREVIOUS_ADMIN_IDENTITY=id-moto-rental-deploy bash infra/migrate-database.sh "$image"
```

Expected in the log of the job:

```
ok: role migrations_owner exists, cannot sign in, and id-moto-rental-migrate works as it
ok: what id-moto-rental-deploy owned in motorcycle_rental belongs to migrations_owner
ok: id-moto-rental-deploy owns nothing and has no privilege in any database: it can be removed
ok: migrations applied: 5 before, 5 after
ok: id-moto-rental-app reads and writes rows in motorcycle_rental
```

A line that starts with `CHECK:` instead of the third one names what is left: stop and read it before step 4. Then `/health/ready` at the public URL: 200.

To go back: if the job failed before the second line, the tables still belong to the old administrator and the pipeline works as before; run the step again after the fix. After the second line there is no prepared command to go back, and none is needed for the API, whose privileges did not change: correct and run again. The SQL that undoes it, if it ever were needed, is `grant migrations_owner to "id-moto-rental-deploy" with inherit true, set true` as the new administrator and `reassign owned by migrations_owner to "id-moto-rental-deploy"` as the old one. No row is changed by this step; the server also keeps seven days of backup.

A new identity can take some minutes to be accepted; a refusal of the sign-in in the first minutes is a reason to run again, not to go back.

### 3. The job with the new identity only

```bash
bash infra/migrate-database.sh "$image"
```

Expected: `ok: the job carries id-moto-rental-app id-moto-rental-migrate`; `migrations applied: 5 before, 5 after`; `ok: the migration job succeeded`. The script fails if the old identity stayed in the job (then: `az containerapp job identity remove --resource-group rg-moto-rental --name caj-moto-rental-migrate --user-assigned id-moto-rental-deploy`). This is what the pipeline does from the merge on.

To go back: repeat step 2.

### 4. Remove the identity of the pipeline from the administrators

```bash
bash infra/remove-database-administrator.sh id-moto-rental-deploy
principal=$(az identity show --resource-group rg-moto-rental --name id-moto-rental-migrate --query principalId --output tsv | tr -d '\r')
az role assignment list --all --assignee-object-id "$principal" --query "length(@)" --output tsv
```

Expected: `ok: id-moto-rental-deploy is no longer an administrator of the database`; `ok: administrators: id-moto-rental-migrate`; `0`. If the service refuses the removal, both stay administrators and nothing is lost: run step 2 again and read its report.

To go back: `ADMIN_IDENTITY=id-moto-rental-deploy bash infra/database.sh` adds it again, as an administrator that owns nothing.

### 5. A normal deploy by the pipeline

Merge the pull request; CI and then the deploy run by themselves.

```bash
gh run list --workflow deploy.yml --limit 1
curl --silent --output /dev/null --write-out '%{http_code}\n' "<public URL>/health/ready"
```

Expected: the run succeeded, with `5 before, 5 after` in its log; `200`.

To go back: `gh workflow run deploy.yml --ref main -f tag=<commit>` publishes an older API; it does not touch the database.
