# Issue #14: plan

Approach of the issue: **verification**, practice: infrastructure testing pyramid.

Shown to the owner before anything was created (2026-12-22) and approved: a managed identity inside the resource group, a federated credential for this repository and the main branch, the role Contributor on the resource group only, the identifiers as repository variables, and a workflow that signs in.

## Verification list

| Level | Check | Expected |
|---|---|---|
| Static | `bash -n infra/github-identity.sh`; the action of the workflow pinned to a commit | No error |
| Real deployment | The script, twice | Exit 0 both times; one identity, one credential, one role assignment |
| Against the resource | Read back the credential and every role assignment of the identity, at any scope | Subject is this repository and `refs/heads/main`; one assignment, on the resource group |
| Repository | `gh secret list`; `gh variable list` | No secret; four variables with identifiers |
| The pipeline | The workflow run on `main` | Signs in; the only resource group it can list is the one of the project |

The credential trusts the main branch only, so the last check runs after the workflow is merged. The pull request is therefore in two parts: the scripts and the workflow first, then the result with the run.

## Options

| Option | Cost | Chosen |
|---|---|---|
| A user-assigned managed identity in the resource group | Removed by the teardown with everything else | Yes |
| An app registration with a service principal | Lives in the directory, outside the group; the teardown would leave it | No |
| Trust pull requests too | A pull request could then act on the cloud before review | No: main only |
| Role Contributor on the group | The least built-in role that can create the resources of #16; it cannot grant roles | Yes |
