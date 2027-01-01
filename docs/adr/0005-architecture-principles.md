# 0005. Four modules with dependencies pointing inward, enforced by tests

- Status: accepted (under the owner's standing instruction of 2026-12-22; confirmed by the owner on 2026-12-29)
- Date: 2026-12-22
- Decided by: the repository owner
- Issue: #58; principle 7 added by #165 and principle 8 by #164 (both 2026-12-24), principle 9 by #67 (2026-12-30)

## Context and problem

The solution has four projects arranged as layers. Nothing but habit kept them that way: a controller could use the database context, the application could start using EF Core, and two namespaces of one project could depend on each other, and the build would still pass. Principles that are only written down erode. Which principles does the project keep, and what makes a change that breaks one fail?

## Decision drivers

- A later issue must be cheap: a new broker, storage or identity provider is a new implementation, not a change in the rules of the business (the pattern "external services sit behind an interface" of the working rules).
- A rule that no test enforces is not a rule here.
- The check must run where the unit tests run, with no container.

## Options considered

1. Keep the principles as text only.
2. Tests written with ArchUnitNET, plus reflection where it is enough.
3. Tests written with NetArchTest.

## Decision

Chosen: **option 2**.

| # | Principle | Enforced by |
|---|---|---|
| 1 | **Domain** (entities, value objects, rules, interfaces of the persistence of its entities) depends on nothing but the base library: no other project, no package | `ArchitectureTests.The_domain_depends_on_nothing_but_the_base_library` |
| 2 | **Application** (use cases as services, validators, DTOs, interfaces of external services) depends on the domain and on abstractions; never on the infrastructure, the API, EF Core, Npgsql, RabbitMQ, ASP.NET Core, Serilog or OpenTelemetry | `ArchitectureTests.The_application_depends_on_the_domain_and_on_no_technology_of_the_outside` |
| 3 | **Infrastructure** (database, broker, storage) implements the interfaces and depends on the application and the domain; never on the API | The build: the API references the infrastructure, and a reference back is refused as circular |
| 4 | **API** (controllers, startup) depends on the others; its controllers talk to the application and never to the infrastructure. Only the startup wires the infrastructure in | `ArchitectureTests.Controllers_talk_to_the_application_and_never_to_the_infrastructure` |
| 5 | No dependency cycle between projects | The build |
| 6 | No dependency cycle between the namespaces of one project, which the build does not see | `ArchitectureTests.The_namespaces_of_a_project_do_not_depend_on_each_other_in_a_cycle`, once per project |
| 7 | **Worker** (the process that hosts the consumer of events and, since #56, the dispatcher of the outbox) depends on the application and the infrastructure, never on the API, and holds no rule: it only hosts | `ArchitectureTests.The_worker_does_not_depend_on_the_API` and `ArchitectureTests.The_worker_holds_no_rule_and_only_hosts` (no reference to the domain; no type besides `Program` and `WorkerHost`) |
| 8 | **An interface lives with what needs it.** Repositories and the unit of work, which read and store the entities, are interfaces of the domain (`Domain/Interfaces`); the outbox is one of them, because its row is stored by the same unit of work ([ADR 0008](0008-transactional-outbox.md)). A service that is not a concept of the business (storage, messaging, retry and, since #73, the store of the idempotency keys, called by the API: [ADR 0009](0009-idempotency-key.md)) is an interface of the application (`Application/ExternalServices`), because the use cases or the API call it and no rule does | `ArchitectureTests.The_interfaces_of_the_domain_are_the_persistence_of_its_entities` and `ArchitectureTests.What_the_infrastructure_implements_is_persistence_of_the_domain_or_an_external_service_of_the_application` |
| 9 | **The payment simulator is a program from outside.** It depends on no project of the platform and none depends on it: the two share only the contract of [ADR 0012](0012-payment-events-and-live-updates.md), so a real provider can take its place | `ArchitectureTests.The_payment_simulator_and_the_platform_do_not_know_each_other` |

The tests are in `MotorcycleRental/tests/MotorcycleRental.UnitTests/Architecture` and run with `dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests`.

### Consequences

- Good: a change that breaks a principle fails the unit tests, with the two types involved named in the message.
- Good: each principle was seen failing against a deliberate violation ([evidence](../issues/058-architecture-tests/evidence/02-deliberate-violations.txt); principle 7: [evidence](../milestone-1/165-worker-architecture/evidence/); principle 8: [evidence](../milestone-1/164-rules-in-domain/evidence/04-violation.txt); principle 9: [evidence](../milestone-2/067-payment-simulator/evidence/02-red.txt)).
- Good: the first run found a real cycle (`Infrastructure.Data` and `Infrastructure.Repositories`), fixed by moving one class.
- Bad: the unit test project now references the infrastructure, the API, the worker and the payment simulator, so that the tests can load them. A unit test of a rule could start using them by mistake; no test prevents that.
- Bad: principle 2 is a list of forbidden names. A technology that is not on the list passes until someone adds it.
- Bad: principle 7 does not see a rule written inside `Program` or `WorkerHost` without a type of the domain, and a new class of hosting has to be added to the list of the test.
- Bad: principle 8 has one exception written in the test, `IDomainEvent`, a fact of the business that nothing outside implements; another interface of that kind has to be added there.
- Bad: ArchUnitNET is at version 0.x; its interface may change between versions.
- What it costs: no money. About one second more in the unit tests.

## Pros and cons of the options

### 1. Text only

- Good: nothing to maintain.
- Bad: the first run of the tests already found a cycle nobody had noticed.

### 2. ArchUnitNET, plus reflection

- Good: has a check of cycles between slices of namespaces, which the issue asks for.
- Good: a package for xUnit v3, the runner the project uses; last version in October 2026.
- Bad: version 0.x.

### 3. NetArchTest

- Good: a small and readable interface for dependency rules.
- Bad: no check of cycles; it would have to be written by hand.
- Bad: its last version is from May 2021.

## Sources

- NuGet registration of `TngTech.ArchUnitNET`: version 0.13.5 published on 2026-10-26. Read on 2026-12-22.
- NuGet registration of `NetArchTest.Rules`: version 1.3.2 published on 2021-05-23. Read on 2026-12-22.
- The cycle check of ArchUnitNET (`SliceRuleDefinition.Slices().Matching(...).Should().BeFreeOfCycles()`) was used, not read: it is the test of principle 6.
