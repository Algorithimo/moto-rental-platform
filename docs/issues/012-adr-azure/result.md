# Issue #12: result

## What was done

[ADR 0002](../../adr/0002-azure-services-and-cost.md): one Azure service for each need, the region, the monthly estimate during and after the free months, and what was not confirmed. The owner chose the recommended combination on 2026-12-22.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| One service per need, with a link to the official page and the date | The table "Decision" of the ADR; the date of reading is at its top |
| A monthly estimate with its source, and what happens when the free period ends | The section "Monthly estimate"; the prices are in `evidence/01-retail-prices.txt` |
| No figure without a source | Each price of the ADR is a row of the evidence file times 730 hours or 30 days; the products were recomputed by script before the commit, which corrected the two totals |

## What was learned about the practice

- The pricing pages did not show their figures to the tool that read them; the price list by API did. The two sources also disagree in what they know: the list has two meters of Container Apps that no page read explains. An ADR about cost needs both, and a section for what neither answered.
- Five points stayed open and each has the issue where it is confirmed (#13, #16, #23, #40).

## For the owner

- The budget only notifies. The brake is the teardown command of #13.
- After the 30 days of the free account, the account must be moved to pay-as-you-go for the free months to go on; from then on there is no ceiling of spending.
