# Issue #58: plan

## Triage

Label `tdd`: rules about the code, with no business scenario. BDD is skipped; planning is the list of principles and the test of each.

## Test plan (TDD)

Unit level, in the unit test project, so one command runs rules and architecture together.

| # | Principle | Test | How it is seen failing |
|---|---|---|---|
| 1 | The domain depends on nothing but the base library | The assemblies the domain references all start with `System.` | The domain uses a third-party package |
| 2 | The application depends on the domain and on no technology of the outside | The application references the domain and none of: infrastructure, API, EF Core, Npgsql, RabbitMQ, ASP.NET Core, Serilog | The application uses EF Core |
| 3 | Controllers talk to the application, never to the infrastructure | No type under `Api.Controllers` depends on a type of the infrastructure assembly | A controller holds the database context |
| 4 | Inside a project, namespaces do not depend on each other in a cycle | Slices by first namespace segment, free of cycles, for each of the four projects | A value object uses an entity |
| 5 | Projects do not reference each other in a cycle (domain to infrastructure, infrastructure to API) | None: the build refuses it | The reference is added and the build fails |

Each test is written, run on the code as it is, and then run against its violation. A test that fails on the code as it is shows a real violation: it is fixed only if the fix is small; otherwise it becomes an issue.

## Learning note

- **Practice:** TDD, with architecture rules as tests (a fitness function).
- **Alternative: NetArchTest.** Not chosen: it has no cycle check, which the issue asks for, and its last version is from May 2021.
- **Alternative: reflection only.** Used for principles 1 and 2, where the question is "which assemblies does this one reference" and a library adds nothing. Not enough for 3 and 4, which need the dependencies between types.
- **Alternative: a separate project of architecture tests.** Not chosen: the issue wants them in the command of the unit tests.
