# Issue #164: result

## What was done

- The accepted formats of the licence photo are stated once, in the domain (`ValueObjects/LicencePhotoFormats`); the storage only stores, and its interface no longer has a question about formats.
- The contracts of storage, messaging and retry moved from the domain to the application (`Application/ExternalServices`); repositories and the unit of work stay in the domain. ADR 0005 gained principle 8, with two architecture tests.
- A `Rental` is built only by `Rental.Create(driver, motorcycle, plan, createdOn)`: the entity refuses a driver without category A, a driver with an active rental and a motorcycle that is rented. Its constructors are private. The service still asks the driver before it looks for the motorcycle, so the order of the refusals a client sees is what it was.

## Proof

| Criterion | Proof |
|---|---|
| Formats stated once, in the domain, proven with no storage | `LicencePhotoFormatsTests` (14 cases); red in `evidence/01-red-photo.txt`; with BMP changed to JPG on purpose by the orchestrator, 10 unit tests fail |
| A rental cannot be built for a driver without category A or an unavailable motorcycle | `RentalCreationTests` (7 cases, one that the entity has no public constructor); red in `evidence/03-red-rental.txt` |
| The architecture tests state where the interfaces live, seen failing | `ArchitectureTests` (two tests); the violation in `evidence/04-violation.txt`, and two more made by the reviewer, each caught |
| No difference in the answers of the API | The characterization, run by the coding agent and again by the orchestrator against `main`: answers, rows, schema and the start with no broker identical. What the scenario does not walk, the order of the refusals, is held by `RentalFlowTests.With_several_rules_broken_the_client_is_told_about_the_driver_before_the_motorcycle` |

Whole suite, run by the orchestrator: 274 unit and 179 integration pass (baseline 255 and 178). No migration is pending (`evidence/`).

## Review

Approved at the first reading; five deliberate breaks of the reviewer, each caught.

## Differences from the plan

- The tests of each move were written together, with one red per move, not one test at a time.
- Four cases left the tests of the storage adapter; the same inputs are in the test of the domain.
- No answer changed, so nothing was checked at the public URL beyond the deploy and its smoke test.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-17 (the factory of the domain), PA-18 (a refused rental is now logged as a warning), PA-19 (a driver or motorcycle read without its rentals looks free).
