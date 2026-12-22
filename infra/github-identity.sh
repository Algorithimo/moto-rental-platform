#!/usr/bin/env bash
# The identity the pipeline uses to sign in to Azure with no stored key (issue #14):
#   - a managed identity inside the resource group of the project (the teardown removes it with the group);
#   - a federated credential that trusts tokens of GitHub Actions for one repository and its main branch only;
#   - the role Contributor on the resource group of the project, and nothing outside it;
#   - three repository variables with identifiers, none of them a secret.
# Safe to run again. Run infra/bootstrap.sh first.
#
#   az login && gh auth login
#   GITHUB_REPOSITORY=owner/name bash infra/github-identity.sh
#
# With SET_GITHUB_VARIABLES=no the script prints nothing about the identifiers and leaves GitHub alone.
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

IDENTITY_NAME="${IDENTITY_NAME:-id-moto-rental-deploy}"
GITHUB_REPOSITORY="${GITHUB_REPOSITORY:?set GITHUB_REPOSITORY to owner/name}"
BRANCH="${BRANCH:-main}"

[ "$(az group exists --name "$RESOURCE_GROUP" | tr -d '\r')" = "true" ] || fail "run infra/bootstrap.sh first"

az identity create --resource-group "$RESOURCE_GROUP" --name "$IDENTITY_NAME" --location "$LOCATION" \
  --tags project=moto-rental-platform managed-by=infra-github-identity --output none
client_id=$(az identity show --resource-group "$RESOURCE_GROUP" --name "$IDENTITY_NAME" --query clientId --output tsv | tr -d '\r')
principal_id=$(az identity show --resource-group "$RESOURCE_GROUP" --name "$IDENTITY_NAME" --query principalId --output tsv | tr -d '\r')
tenant_id=$(az account show --query tenantId --output tsv | tr -d '\r')
echo "ok: managed identity $IDENTITY_NAME in $RESOURCE_GROUP"

# The subject GitHub puts in the token names the owner and the repository with their numeric identifiers
# ("repo:owner@1/name@2:ref:refs/heads/main"); a credential written with the names alone does not match.
# FEDERATED_SUBJECT overrides it, for a repository whose tokens still use the short form.
if [ -z "${FEDERATED_SUBJECT:-}" ]; then
  command -v gh > /dev/null || fail "the GitHub CLI (gh) is needed to read the identifiers of the repository; or set FEDERATED_SUBJECT"
  ids=$(gh api "repos/$GITHUB_REPOSITORY" --jq '"\(.owner.login)@\(.owner.id)/\(.name)@\(.id)"' | tr -d '\r')
  [ -n "$ids" ] || fail "could not read the repository $GITHUB_REPOSITORY"
  FEDERATED_SUBJECT="repo:$ids:ref:refs/heads/$BRANCH"
fi
az identity federated-credential create --resource-group "$RESOURCE_GROUP" --identity-name "$IDENTITY_NAME" \
  --name "github-$BRANCH" --issuer "https://token.actions.githubusercontent.com" \
  --subject "$FEDERATED_SUBJECT" --audiences "api://AzureADTokenExchange" --output none
echo "ok: federated credential for $GITHUB_REPOSITORY, branch $BRANCH"

# The scope starts with a slash; Git Bash on Windows must not rewrite it as a path.
scope="/subscriptions/$SUBSCRIPTION_ID/resourceGroups/$RESOURCE_GROUP"
assigned=0
for _ in $(seq 1 12); do   # a new identity takes some seconds to be known to the directory
  if MSYS_NO_PATHCONV=1 az role assignment create --assignee-object-id "$principal_id" \
       --assignee-principal-type ServicePrincipal --role Contributor --scope "$scope" --output none 2> /dev/null; then
    assigned=1; break
  fi
  sleep 5
done
[ "$assigned" = "1" ] || fail "could not assign the role to the identity"
echo "ok: Contributor on $RESOURCE_GROUP only"

if [ "${SET_GITHUB_VARIABLES:-yes}" = "yes" ]; then
  command -v gh > /dev/null || fail "the GitHub CLI (gh) is not on the PATH; or set SET_GITHUB_VARIABLES=no"
  gh variable set AZURE_CLIENT_ID --repo "$GITHUB_REPOSITORY" --body "$client_id"
  gh variable set AZURE_TENANT_ID --repo "$GITHUB_REPOSITORY" --body "$tenant_id"
  gh variable set AZURE_SUBSCRIPTION_ID --repo "$GITHUB_REPOSITORY" --body "$SUBSCRIPTION_ID"
  gh variable set AZURE_RESOURCE_GROUP --repo "$GITHUB_REPOSITORY" --body "$RESOURCE_GROUP"
  echo "ok: repository variables set (identifiers, no secret)"
fi
