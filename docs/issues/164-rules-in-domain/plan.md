# Issue #164: plan

Approach of the issue: **tdd**. Code with logic and no new business scenario: the test list first, then red, green, refactor. It is a refactoring for the client: no answer of the API changes, and the characterization of #4 is the proof.

Practice: TDD, the one named in the issue, kept under the owner's "recommended" mode.

## How it is today, and after

| | Today | After |
|---|---|---|
| Accepted formats of the licence photo | Decided by the storage adapter (`TempStorageService.IsValidImageFormat`); the sentence of the refusal repeats the list in the service | One list in the domain (`LicencePhotoFormats`); the check and the sentence read it; the storage only stores |
| Contracts of storage, messaging and retry | Interfaces of the domain | Interfaces of the application (`Application/ExternalServices`); repositories and the unit of work stay in the domain |
| Building a `Rental` | From two ids: the entity accepts a driver of category B or a rented motorcycle | Only through `Rental.Create(driver, motorcycle, plan, createdOn)`, which refuses both |

## Decision: how a rental is built

Taken by the orchestrator under the owner's "recommended" mode.

| Option | For | Cost |
|---|---|---|
| **A factory of the domain that receives the driver and the motorcycle (chosen)** | The entity refuses by itself; a new caller cannot forget a check or state it wrongly | Every test that built a rental from two ids needs a driver and a motorcycle; one shape of `Rental` for all callers |
| The checks stay in `RentalService` | No change | The rule is held by the order of the lines of one service; another caller of the constructor breaks it and nothing fails |

### How "already has an active rental" and "is rented" reach the domain

`Driver` and `Motorcycle` already hold their rentals and answer `HasActiveRental()` and `IsAvailable()`, and `GetByIdAsync` of both repositories loads them. So the two objects carry the facts, and the factory asks them.

| Option | Why (not) |
|---|---|
| **The factory asks the two objects (chosen)** | The caller states nothing it could state wrongly, and no new type is needed |
| The factory receives two booleans | A caller can pass `false` without having looked |
| A policy object of the domain | One more type for two questions the entities already answer |

Two consequences:

- The rental created is added to the rentals of its driver and of its motorcycle, so a second one is refused at once, before anything is saved.
- **Limit:** a driver or a motorcycle read by a query that does not load its rentals looks free. Only `GetByIdAsync` is used to rent today. The guard for this case, as for two requests at the same moment, is the unique index of [ADR 0006](../../adr/0006-concurrency.md), which does not change.

### Order of precedence

Today: driver not found, category, active rental of the driver, motorcycle not found, motorcycle not available. The refusals about the driver come before the motorcycle is read, so the service asks `driver.EnsureCanRent()` right after reading the driver, and the factory asks again. The rule and its sentence are written once, in the entity.

The refusals become `BusinessRuleException`, which the service already turns into the same answer. The codes are the ones the unique indexes already use for the same two sentences.

## Test list, in order

| # | Test | Level |
|---|---|---|
| 1 | `LicencePhotoFormatsTests`: PNG and BMP accepted in any letter case; another extension, none, and a path are read as today; the sentence of the refusal | Unit, domain, no storage |
| 2 | `ArchitectureTests.The_interfaces_of_the_domain_are_the_persistence_of_its_entities`: fails today naming the three interfaces | Unit, architecture |
| 3 | `ArchitectureTests.What_the_infrastructure_implements_is_persistence_of_the_domain_or_an_external_service_of_the_application` | Unit, architecture |
| 4 | `RentalCreationTests`: a driver of category B is refused; category A and AB rent | Unit, domain |
| 5 | A driver with an active rental is refused; after the return, accepted | Unit, domain |
| 6 | A rented motorcycle is refused; after the return, accepted | Unit, domain |
| 7 | With several rules broken, the driver is told first | Unit, domain |
| 8 | A rental has no public constructor | Unit, domain |
| 9 | `RentalFlowTests.With_several_rules_broken_the_client_is_told_about_the_driver_before_the_motorcycle`: the precedence of the answers over the real database, which the scenario of the characterization does not walk through. Starts green, written before the change | Integration |

Deliberate violation: a contract of an external service declared in the domain and implemented by the infrastructure must fail tests 2 and 3. A type declaration survives compilation.

## Verification

| What | Evidence |
|---|---|
| A red for each move | `evidence/01-red-photo.txt`, `evidence/02-red-interfaces.txt`, `evidence/03-red-rental.txt` |
| The violation | `evidence/04-violation.txt` |
| The test of the order of the refusals, seen failing when the service stops asking the driver first | `evidence/08-order-broken.txt` |
| The whole suite | `evidence/05-suite.txt` |
| No pending change of the model | `evidence/06-model.txt` |
| The characterization, before and after | `evidence/before-*`, `evidence/after-*`, `evidence/07-characterization-diff.txt` |
