# Result of #264: seven statements that Milestone 1 left false

All seven were confirmed against the code at `e214c73` and corrected. No file of the product changed.

| # | Page | What it says now | Proof |
|---|---|---|---|
| 1 | README, "Estado atual" | The API is published on Azure; the worker and the broker are not | [06](evidence/06-code.txt) |
| 2 | README, "Estado atual" | No claim about the image; still no authentication | [06](evidence/06-code.txt) |
| 3 | README, "Tempo de resposta" | The document of the API and its page carry `Server-Timing` too | [06](evidence/06-code.txt) |
| 4 | README, "Locações" | The prices are in `Domain/Pricing/RentalPlanCatalog.cs` | [06](evidence/06-code.txt) |
| 5 | Process model, divergence 9, and drawing of the sign-up | The server makes the file name; extension only, local disk and placeholder URL stay open (#24) | [01](evidence/01-drawing.txt), [04](evidence/04-driver-signup.png) |
| 6 | Risk analysis, RK-31 | Change of plate and removal lock the row; the creation does not since #192, and its foreign key waits for that lock | [06](evidence/06-code.txt) |
| 7 | Risk analysis, traceability | 38 in the rows of the risks; 17 + 15 + 6 in the row of the levels | [02](evidence/02-risk-counts.txt) |

Checkers: [03](evidence/03-checkers.txt). Roadmap with #264: [05](evidence/05-roadmap.png); the estimate of Milestone 1 goes from 113h to 114h, the sum of the sizes.

## What differs from the plan

Nothing.

## Found beside the seven

- The row "Levels" of the traceability said "5 low", with 6 in the register. It is the same criterion as finding 7 and was corrected.
- Seen and not corrected, because they are other statements: in section 4 of the risk analysis, RK-02 and RK-04 still say "Today this is simply true of the code", after #5 and #6 wrote the tests of the pricing and #11, #15 and #56 changed the start of the API. The owner decides.

## What was not run

The .NET suite: no code changed, and the pipeline of the pull request runs it. The public URL is not asked: no request can show a change of pages.
