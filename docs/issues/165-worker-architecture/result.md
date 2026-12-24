# Issue #165: result

## What was done

- The architecture tests load the worker: it is in the rule of cycles, and two tests state its principle. `The_worker_does_not_depend_on_the_API` checks the assembly reference and the types; `The_worker_holds_no_rule_and_only_hosts` checks that the worker does not reference the domain and declares only `Program` and `WorkerHost`.
- ADR 0005 names the principle (the seventh) and its tests. The first diagram of `docs/architecture-review.md` draws the unit tests reaching the worker.
- The project of the unit tests references the worker. Three changes in its `.csproj` came with that: `Microsoft.Extensions.DependencyInjection` follows the 11.0.1 the worker already runs with (the fixed 10.0.16 was a downgrade error); the content of referenced projects is no longer copied transitively and the settings of the API are copied by name, because the `appsettings.json` of the worker overwrote the one of the API in the output; and the assembly of the API is found by `CorsSettings`, since `Program` is ambiguous once two hosts are referenced.

## Proof

| Criterion | Proof |
|---|---|
| The worker is loaded and covered by the rule of cycles | `ArchitectureTests.cs` (`LoadAssemblies`, the case `MotorcycleRental.Worker` of the rule of cycles); `evidence/01-violation-2.txt` |
| A test fails when the worker references the API | `evidence/01-violation-1.txt`; repeated by the reviewing agent, each half of the test failing alone |
| ADR 0005 names the principle and its test | `docs/adr/0005-architecture-principles.md`, principle 7 |

Suite: 235 unit (baseline 232) and 89 integration pass; 235 unit also with the coverage command of the pipeline. Reviewed by an agent: approved, the violations made again by the reviewer.

## Differences from the plan

The three changes of the `.csproj` above were not foreseen; each was examined by the reviewer and found needed.

## Open points for the owner

- **The test "holds no rule" is strict on purpose.** A legitimate hosting class added to the worker, or an interface of the domain registered in `WorkerHost`, fails it and must be added to its list. It does not prove that `WorkerHost` holds no condition written with primitives. #164 moves the interfaces of external services out of the domain, which removes one of the false positives.
- **The `appsettings.json` of the worker is not guarded** by `VersionedSettingsTests`. Today it holds only logging.
- **Packages 10.x and 11.x of `Microsoft.Extensions` are mixed** in a solution that states .NET 10 LTS. It predates this issue.

## What was learned about the practice

A deliberate violation must survive the compiler: `_ = typeof(X)` is erased and the test passes proving nothing; pass the type to a method. And a test project that references two hosts must say whose settings file it reads.
