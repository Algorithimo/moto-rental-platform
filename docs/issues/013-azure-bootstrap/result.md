# Issue #13: result

## What was done

- `infra/bootstrap.sh`: creates or updates the resource group `rg-moto-rental` in East US 2 with tags, and a monthly budget of 10 dollars on it with e-mail alerts at 50%, 80% and 100%.
- `infra/teardown.sh`: lists what the group holds, asks for its name (or takes `--yes`), deletes the budget and the group, waits, and fails if anything with the tag of the project is left.
- `infra/common.sh`: names and defaults. The subscription is the one the CLI is signed in to; the address of the alerts is `BUDGET_EMAIL` or the signed-in account. Neither is written anywhere.

## Acceptance criteria

| Criterion | Proof (`evidence/01-run.txt`) |
|---|---|
| Running the bootstrap twice produces no error and no duplicate | Two runs, exit 0; one group and one budget read back |
| The budget and its alert are visible in the subscription | The budget read back from Azure: 10 a month, three alerts enabled, one address each |
| The teardown command leaves no resource of the project behind | After `--yes`: 0 groups and 0 resources with the tag |
| No subscription identifier or secret is committed | The scripts read both at run time; the evidence was scrubbed, and the staged diff was searched before the commit |

## What changed from the plan

Nothing. The command of the CLI for budgets has no argument for the alerts, so the script uses the REST interface through `az rest`.

## What was learned about the practice

The pyramid is short for two resources, but the top level paid: reading the budget back is what shows that the alerts exist, since the creation answers "ok" either way. The teardown was tested three ways (refused, done, nothing to do), which is where a destructive script usually goes wrong.

## State left on Azure

The resource group and the budget exist (created again after the teardown test), empty and with no cost, ready for #14 and #16.

## For the owner

- The budget warns by e-mail and stops nothing; costs take 8 to 24 hours to appear (ADR 0002). `bash infra/teardown.sh` is the brake.
- The budget covers the resource group. A resource created outside it would not be counted.
- Whether an alert e-mail arrives can only be seen when spending reaches 5 dollars; it was not tested.
