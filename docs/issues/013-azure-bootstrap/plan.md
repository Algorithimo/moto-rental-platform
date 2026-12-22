# Issue #13: plan

Approach of the issue: **verification**, practice: infrastructure testing pyramid.

Shown to the owner before anything was created (2026-12-22): a resource group with tags in East US 2 (no cost), a budget of 10 dollars a month on it with alerts at 50%, 80% and 100% to the owner's address, and a teardown command. Approved; the owner installed the Azure CLI and signed in.

## Verification list, from the base of the pyramid

| Level | Check | Expected |
|---|---|---|
| Static | `bash -n` on the three scripts | No syntax error |
| Real deployment | `bash infra/bootstrap.sh`, twice | Exit 0 both times; one group and one budget |
| Against the resource | Read the group and the budget back from Azure | Region, tags, amount, three alerts, one address each |
| Teardown | `bash infra/teardown.sh` with no confirmation, then with `--yes`, then again | Refuses; removes and finds nothing left; says there is nothing to remove |
| Repository | Search the diff for the subscription identifier and for an e-mail address | No match |

## Options

| Option | Cost | Chosen |
|---|---|---|
| Bash with the Azure CLI | Runs where the owner already works; idempotent by "create or update" | Yes |
| Bicep or Terraform | Declarative, but the issue leaves infrastructure as code to Milestone 3 | No |
| `az consumption budget create` | One command, but it cannot set who is alerted (read from its help) | No: the budget is written through the REST interface |
