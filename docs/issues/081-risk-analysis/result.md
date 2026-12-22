# Issue #81: result

## What was done

[docs/risk-analysis.md](../../risk-analysis.md), version 1.0: 26 risks (16 high, 9 medium, 1 low) in 7 categories, each with probability, impact, exposure, the requirement at risk and the mitigation; the four highest explained; the ten divergences mapped; how the register is kept.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every risk points to a requirement and to a mitigation | `evidence/01-register-check.txt`: 0 problems; `evidence/02-artifact-check.txt`: RK 26, trace to FR, NFR or DR, 0 problems |
| Every divergence appears as a risk or is explained | `evidence/01-register-check.txt`: 9 of 10 with a risk; divergence 6 explained as not a risk |
| Traceability table with counts that match | Same file |
| No invented number | Probability and impact are declared judgements on a scale of 1 to 3 |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` |

## What changed from the plan

- No risk was written as "accepted": every one has an issue or a practice that names an issue.
- The first text about the four highest risks was confusing about what is dealt with before the first public URL. It was rewritten as two before, two after.

## For the owner at the LCO gate

Between the first public URL (#16) and the issues of authentication (#26 to #30) and file storage (#24), the public API is open to anyone and keeps files in a folder that disappears. The proposal is to accept it for that interval, with the README saying so. The alternative is to move #24 and a minimal protection before #16, which delays the walking skeleton.

## Decisions taken under the standing instruction

- D15: two factors (probability and impact, 1 to 3), without a detection factor.
- D16: sixteen risks are rated high. The scale was not stretched to make the picture look better: most are true of the code today.

## What was learned

- Deriving risks from requirements that are "Partial" or "Planned" gave most of the register directly; the rest came from constraints, which no requirement table would have surfaced as failure.
- The defect of the artifact checker found in #79 became the first "risk nobody foresaw" (RK-23). The register started with one entry on that side.
