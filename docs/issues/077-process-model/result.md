# Issue #77: result

## What was done

[docs/process.md](../../process.md) is now the business process model, version 1.0: 4 actors (and 3 actors of the goal that no drawn process has yet), the 4 processes with an identifier and a paragraph each, 22 numbered business rules each pointing to code or to a divergence, the gaps found in the rules and a traceability table. The diagrams were not redrawn.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Every actor is in a process and every lane is a listed actor | `evidence/02-counts.txt`: the model of the diagrams has Administrator, Driver, API inside the platform pool and Notification consumer |
| Every rule points to code or to a divergence | `evidence/02-counts.txt`: 0 rules with neither; `evidence/01-references.txt`: 28 references, 0 broken |
| Traceability table with counts that match | `evidence/02-counts.txt`: 22 rules, 3 not applied, 10 divergences |
| No invented number | The document has no measurement |
| Approved by the owner | Accepted under the standing instruction; recorded in `docs/milestones.md` for the LCO gate |

## What changed from the plan

- Check 2 found one reference one line early (the index on the identifier of a motorcycle); corrected.
- The actor first written as "Rental platform" did not match the name in the diagrams ("Motorcycle rental platform", lane "API"); the table now says how it is drawn.
- Divergence 10 now includes the registration of the same plate twice at the same moment, found in #1.

## Decisions taken under the standing instruction

- Rules the code does not apply are still listed as rules (BR-16, BR-18, BR-22), marked "Not applied", because the goal needs them and an issue delivers each one.
- The three actors that exist only in the goal are named and kept out of the table of actors until a process is drawn with them.

## What was learned about the practice (derived artifact with traceability)

- Deriving from the previous artifact found things the previous one had not: listing the rules one by one showed that the identifier of a motorcycle is not unique while the identifier of a driver is. Neither the diagrams nor the diagnosis had it.
- The traceability table is only worth having if its counts are produced by a command. Two of the numbers written first by hand had to be confirmed that way.

## Left open

- Whether the identifier of a motorcycle must be unique: a question for #80.
