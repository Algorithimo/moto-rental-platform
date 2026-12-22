# Issue #12: plan

Approach of the issue: **verification**, practice: architecture decision record.

## Verification list

| Acceptance criterion | Check |
|---|---|
| One service per need, with a link to the official page consulted and the date | Read the table "Decision" of `docs/adr/0002-azure-services-and-cost.md`: each row has a link, and the date of reading is stated at the top |
| A monthly estimate with its source, and what happens when the free period ends | The section "Monthly estimate"; each figure is a price of `evidence/01-retail-prices.txt` times 730 hours or 30 days |
| No figure without a source | Every number of the ADR is found in the evidence file or in a quoted page; what was not found is listed under "What was not confirmed" |

## How the research was done

- Prices: the Azure Retail Prices API, for East US 2 and Brazil South, on 2026-12-22.
- Pages: nineteen official pages read on 2026-12-22 by two reading agents; the pricing pages did not show their figures to the tool, so prices come only from the API.
- The choice is the owner's: the ADR stays "proposed" until the answer.
