# Issue #162: result

## What was done

- A managed identity of its own for the migrations, `id-moto-rental-migrate`, with no role assignment anywhere (declared in `infra/platform.json`, deployed with the sign-in of the owner). It is the only Microsoft Entra administrator of the database server; the identity of the pipeline is no longer one.
- The tables belong to a group role with no login, `migrations_owner`, created by the new administrator. The migrator always works as that role, so a table made later is owned by it, and the default privileges of the role of the applications are declared for it.
- The migrator hands over what a previous administrator owned (`PREVIOUS_ADMIN_ROLE`): it reassigns the ownership, takes away the default privileges of the previous role and reports what is left. It runs only when asked, in one transaction, and deletes nothing. A normal run stops before the migrations when a table has another owner.
- The migration job carries the new identity and the one that pulls the image; `infra/migrate-database.sh` checks it. `infra/remove-database-administrator.sh` takes an administrator out, as a separate and explicit step.

## What was created in Azure, and its cost

One user-assigned managed identity (no charge) and one administrator entry of the database server (no charge). Approved by the owner on 2026-12-24 before anything was run.

## Proof

| Criterion | Proof |
|---|---|
| The job has no identity with a role on the resource group | `evidence/07-step4.txt`: 0 role assignments of `id-moto-rental-migrate`; the job carries `id-moto-rental-app` and `id-moto-rental-migrate` |
| The identity of the pipeline is no longer an administrator of the database | `evidence/07-step4.txt`: administrators: `id-moto-rental-migrate` |
| A deploy by the pipeline still applies the migrations and the API reads and writes | `evidence/06-step3.txt` (the job with the new identity alone: 5 before, 5 after); `evidence/09-pipeline-and-public-url.txt` after the merge |
| Running the scripts again changes nothing | `evidence/08-again.txt` |
| Verified at the public URL: `/health/ready` 200 | `evidence/09-pipeline-and-public-url.txt` |

The pyramid, from the bottom: `validate` and `what-if` of the three templates (`evidence/03-static.txt`); the transition on a throwaway PostgreSQL 16 with two administrators that are not superusers, red before and green after (`evidence/01-local-red.txt`, `02-local-green.txt`); the four steps of the runbook in Azure, each read before the next (`evidence/04` to `07`). A reviewing agent approved the branch before anything ran in Azure and broke the migrator in three ways, each caught by the local test.

## Differences from the plan

- The research before the design changed it: the tables were owned by the old administrator, and the service refuses to remove an administrator whose role owns something. The issue had not foreseen the hand-over of the ownership.
- "A later change of identity is one grant" does not hold in PostgreSQL 16: a role that granted `migrations_owner` to its successor cannot be removed while that grant exists. The way, tested, is for the successor to create another owner role and reassign; it is in `plan.md`.

## Open points for the owner

- **What the change does not close.** As Contributor on the resource group the pipeline can still, through the Resource Manager, attach `id-moto-rental-migrate` to a job or add an administrator to the server. The job no longer hands the group to what runs inside it, which was the finding; closing the rest needs a narrower role for the pipeline (noted in RK-29).
- **The pipeline does not build or run the migrator outside a deploy**: a change of `migrator/run.sh` is proven by the local script and by the deploy only.
- **A window with no deploy.** Between the hand-over and the merge a deploy of the old `main` would have stopped at the migrations (the revision in service stays). Nothing was merged in that window.

## What was learned about the practice

The pyramid paid for itself at its second level: the local database with two plain administrators showed, before Azure, that the new identity could not write the history table of the old one and that the old role could not be dropped. In Azure every step then printed what the local run had printed. A question about a managed service ("what happens when an administrator is removed") was worth one research task before the design, because the documentation does not say and the answer shaped the order of the steps.
