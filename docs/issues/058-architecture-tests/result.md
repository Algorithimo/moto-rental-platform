# Issue #58: result

## What was done

- [ADR 0005](../../adr/0005-architecture-principles.md): six principles, each with what enforces it.
- Four architecture tests (seven cases) in the unit test project, with ArchUnitNET and reflection: the domain depends on nothing; the application on no outside technology; controllers never on the infrastructure; no namespace cycle in any of the four projects.
- One class moved: `UnitOfWork`, from `Infrastructure.Data` to `Infrastructure.Repositories`.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The ADR lists each principle with the test that enforces it | The table of the decision in ADR 0005; two principles are enforced by the build, and the ADR says so |
| A deliberate violation makes the test run fail | `evidence/02-deliberate-violations.txt`: six violations, four caught by a test and two by the build (the example of the issue, the domain referencing the infrastructure, is one the build refuses) |
| The architecture tests pass on main and run in the same command as the unit tests | `evidence/03-test-run.txt`: 99 pass with `dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests` |

## A violation found, and how

The first run was red: `Infrastructure.Data` and `Infrastructure.Repositories` depended on each other, because the unit of work lived beside the database context and created the repositories, which use the context (`evidence/01-first-red-namespace-cycle.txt`). Moving the class removed the cycle. It is a matter of structure, not a defect of behaviour: the integration suite passes as before. Not compared with the risk register for that reason.

## How the TDD went

- The tests were written, run on the code as it was (one real red, above), and each was then run against a deliberate violation and seen failing.
- A fifth test, "the infrastructure does not depend on the API", was removed: no violation can reach it, because the build refuses the circular reference first. A test that cannot fail proves nothing; the ADR names the build as the guard.

## What changed from the plan

- The plan was written with the tests, not before them; its content is what was done.

## For the owner (nothing changed)

1. The unit test project now references the infrastructure and the API. Splitting the architecture tests into a project of their own would undo that, at the cost of a second command.
2. The list of forbidden technologies of principle 2 is written by hand.

## Decisions taken under the standing instruction

D34 to D36 in `docs/milestones.md`.

## What was learned about the practice

- An architecture test pays on its first run when the code is older than the rule: it found a cycle that reading had not.
- The example of the issue could not fail a test, because the compiler is already the test. Trying the violation is how that was found.
- Reflection is enough for "who references whom" between assemblies, and the compiler helps: a reference that no code uses is dropped, so the test sees real use.
