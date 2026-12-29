# Plan of #264: seven statements that Milestone 1 left false

Approach: verification

## Practice

Documentation by reader need: each sentence is checked against the code at `e214c73` before it is rewritten. A sentence that the code does not contradict is left as it is. The pages that describe the present are corrected; a dated record (decision record, diagnosis, progress record, result of an issue) is not rewritten.

## Alternatives considered

| Question | Chosen | Not chosen, and why |
|---|---|---|
| RK-31 | Add to the row what holds since #192, keeping what #188 did | Rewrite the row: the history of the risk would be lost |
| Drawing of the sign-up | Change the model and generate again | Edit the `.svg`: the next build would undo it |
| Traceability counts | Count the rows by script and write the result | Copy the count of the row above: the row of the levels was wrong too |

## Verification list

| # | Criterion of the issue | Check | Expected |
|---|---|---|---|
| 1 | The API is published; the worker and the broker are not | `README.md`, "Estado atual"; `infra/api.json` | `Messaging__Provider` is `None`; the sentence agrees with "Nuvem (Azure)" |
| 2 | No claim of a missing image; no authentication stays | `MotorcycleRental/Dockerfile`, `Program.cs` | The image exists; no authentication is registered |
| 3 | The document and its page carry `Server-Timing` | Order of the middleware in `Program.cs`; `ServerTimingTests` | The log middleware runs before Swagger, and a test reads the header there |
| 4 | Where the prices are | `Domain/Pricing/RentalPlanCatalog.cs` | The five prices of the README |
| 5 | Name of the photo made by the server; the rest of divergence 9 stays | `DriverService.cs`; `node docs/process/build.mjs` | Only the drawing of the sign-up changes |
| 6 | RK-31: who locks, what protects the creation | `MotorcycleRepository.cs`, `RentalRepository.cs`, ADR 0011 | Change of plate and removal lock; creation does not |
| 7 | One number of risks in every row | Count of the rows of the register; `node docs/tools/check-artifacts.mjs` | 38 in every row, levels adding to 38 |
| 8 | The same statements in other pages | Search in `README.md`, `docs/`, `perf/README.md` | No other page of the present says them |
| 9 | Checkers | `check-artifacts.mjs`, `check-plan.mjs`, `check-references.mjs` | 0 problems, 0 broken |
| 10 | Observations of the reviewer of #262 | `docs/roadmap-andamento.md` | Four lines added, the one solved here marked |
| 11 | Roadmap | `roadmap.html` over HTTP; sum of the sizes of Milestone 1 | #264 listed as the issue says; estimate equal to the sum |
