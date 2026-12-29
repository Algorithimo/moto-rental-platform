# Issue #14: result

## What was done

- `infra/github-identity.sh`: a managed identity inside the resource group, a federated credential that trusts tokens of GitHub Actions for this repository and its main branch, the role Contributor on the resource group only, and four repository variables with identifiers.
- `.github/workflows/azure-login.yml`: signs in with OIDC and fails unless the only resource group the identity can list is the one of the project. It runs on a change of `infra/` in `main` and on demand.

## Acceptance criteria

| Criterion | Proof (`evidence/01-run.txt`) |
|---|---|
| The workflow signs in to Azure with no client secret configured anywhere | The run on `main` succeeded; `gh secret list` is empty; the workflow passes only a client, a tenant and a subscription identifier |
| The identity has no access outside the project resource group | Its role assignments at any scope: one, Contributor on the resource group; in the run, the only group it lists is that one |

## What changed from the plan

The first run failed, and that was the pyramid working: the three lower levels were green and the credential was still wrong. GitHub now writes the subject of the token with the numeric identifiers of the owner and of the repository; the script wrote the names alone, as most examples show. The script now reads the identifiers with the GitHub CLI and builds the subject from them. The pull request came in two parts because the credential trusts `main` only.

## What was learned about the practice

A credential can only be tested by presenting a token to it. Reading it back proved it was stored, not that it matched. The check at the top of the pyramid is the one that counts here, and the workflow stays in the repository to repeat it whenever `infra/` changes.

## For the owner

- The variables of the repository hold the subscription, tenant and client identifiers. They are not secrets, and they are readable by whoever can see the settings of the repository and by the workflows.
- Contributor can create and delete anything inside the resource group, including by a workflow on `main`. It cannot grant roles. If #16 needs the identity to give a role to an app (to pull images, for example), that is a wider role and comes back to you.
- The teardown removes the identity with the group; the four variables stay in GitHub and point to nothing until the scripts run again.
- Branch protection is still off: anyone who can push to `main` can run a workflow with this identity. Today that is only you.
