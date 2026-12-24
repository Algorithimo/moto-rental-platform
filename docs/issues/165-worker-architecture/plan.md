# Issue #165: plan

Approach of the issue: **tdd**. Code with logic and no business scenario: the test list first, then red, green, refactor.

Practice: the owner kept the practice named in the issue on 2026-12-24 (TDD).

## How it is today, and after

| | Today | After |
|---|---|---|
| Assemblies the architecture tests load | Domain, Application, Infrastructure, API | The same and the worker |
| A reference from the worker to the API | Nothing fails | A test fails |
| A rule written in the worker | Nothing fails | A test fails, within the limits below |
| Cycles between namespaces of the worker | Not checked | Checked by the existing rule |
| ADR 0005 | No principle about the worker | Principle 7, with its two tests |

## Test plan

All in `ArchitectureTests`, unit level. The behaviour already exists, so each test starts green and is then shown failing against a deliberate violation, removed afterwards.

| # | Test | Violation shown | Evidence |
|---|---|---|---|
| 1 | `The_worker_does_not_depend_on_the_API`: no assembly reference and no type dependency | The worker references the API project and `WorkerHost` uses one of its types | `evidence/01-violation-1.txt` |
| 2 | `The_namespaces_of_a_project_do_not_depend_on_each_other_in_a_cycle`, new case `MotorcycleRental.Worker` | Two namespaces of the worker depend on each other | `evidence/01-violation-2.txt` |
| 3 | `The_worker_holds_no_rule_and_only_hosts` | A new class with a rule; a type of the domain used in `WorkerHost` | `evidence/01-violation-3.txt`, `evidence/01-violation-4.txt` |

Then the whole unit suite, also with the coverage command of the pipeline (`evidence/02-suite.txt`).

The case of the cycle rule passes today with nothing to compare, because the worker has one namespace; it starts to matter with the second.

## What the "holds no rule" test proves, and what it does not

It asserts two things:

1. The worker assembly has no reference to the domain assembly: no code of the worker, inside a method or in a signature, uses an entity, a value object, a price or an interface of the domain. A use that the compiler erases (a constant, `nameof`) is not seen.
2. The only types the worker declares are `Program` and `WorkerHost`: a new class, whatever it holds, fails the test. What the compiler generates and the tracker of the coverage tool are left out.

It does **not** prove that the two existing types hold no rule: a condition written inside `WorkerHost` or `Program` with primitive types, configuration or services of the application passes. That is left to the review of the diff. A new hosting class (a health check, say) fails the test on purpose and is added to the list by whoever writes it.

## What the reference of the unit tests to the worker needed

| Problem | Solution |
|---|---|
| Package downgrade (NU1605): the worker brings `Microsoft.Extensions.Hosting` 11.0.1, the tests pinned `DependencyInjection` 10.0.16 | The tests use `DependencyInjection` 11.0.1, the version the worker already runs with |
| The `appsettings.json` of the worker overwrote the one of the API in the output of the tests, and `The_versioned_settings_state_the_limits` failed | Content of referenced projects is not copied (`MSBuildCopyContentTransitively`); the settings of the API are copied explicitly |
| With the worker referencing the API, `typeof(Program)` in the tests does not compile (two `Program`), so the violation would stop the build before any test | The API assembly is taken from `CorsSettings` |
