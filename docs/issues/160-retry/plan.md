# Issue #160: plan

Approach of the issue: **bdd+tdd**. Practice chosen by the owner on 2026-12-24: **TDD with fault injection**, not BDD. What changes is how the infrastructure answers a failure, with no business scenario of its own: the cases are failures injected into a test (a clock that does not wait, a publisher and a unit of work that fail once, a database command that fails once), each test seen failing on the code of `main` first.

## How it is today, and after

| | Today (`main` at `0eb09fc`) | After |
|---|---|---|
| What is retried | Any exception, three attempts one second apart | Only a failure that can pass: an answer that did not arrive in time, a dropped connection to the database or to the broker. Anything else is thrown on the attempt that met it |
| Who decides | Nobody: `catch (Exception)` | `TransientFailures.IsTransient`, in `Infrastructure/Services`, which knows the errors of Npgsql and of the RabbitMQ client and looks inside the wrappers of the object mapper |
| The wait between attempts | `Task.Delay(1000)`, real in every test | `Task.Delay(delay, TimeProvider)`, the clock of the application; unit tests use a clock whose timers fire at once and record the wait asked |
| A repeated plate | The check is inside the retried block: the refusal is retried, about 2 s | Checked once, before the save; the refusal is answered at once. The unique index stays the guard for two requests at the same moment (ADR 0006) |
| An invalid new plate | Changed inside the retried block; the refusal of the domain (`BusinessRuleException` of `Plate`) was not caught by `UpdatePlateAsync`, which caught only `InvalidDomainOperationException`: about 2 s and "An error occurred while updating the plate" | The plate is changed before the retry; the refusal is answered at once with the reason of the domain |
| A save that fails once for a passing reason | The second attempt adds a second motorcycle to the same unit of work; the unique index refuses both; "Plate already exists", no row | Each attempt starts by discarding what the failed attempt tracked (`IUnitOfWork.DiscardChanges`); one row, success |
| The event | Built inside the retried publish: three attempts, three ids | Built once before the first attempt; every attempt publishes the same instance |

## Test plan

Unit tests (`tests/MotorcycleRental.UnitTests`):

| # | Test | Starts |
|---|---|---|
| 1 | `RetryServiceTests.A_passing_failure_and_then_a_success_is_tried_twice_and_succeeds` (two calls, one wait of one second asked of the clock) | Green on the loop of today, once the clock is passed in |
| 2 | `RetryServiceTests.A_refusal_of_a_business_rule_is_tried_once_and_thrown_at_once` | Red: 3 calls |
| 3 | `RetryServiceTests.A_failure_that_keeps_passing_by_is_tried_three_times_and_then_thrown` | Green (behaviour kept) |
| 4 | `RetryServiceTests.An_error_of_the_program_is_tried_once_with_a_value` | Red: 3 calls |
| 5 | `TransientFailuresTests`: nine failures that can pass, seven that cannot (a table) | Red against a stub that answers no |
| 6 | `MotorcycleServiceRetryTests.A_repeated_plate_is_refused_after_one_check` | Red: 3 checks |
| 7 | `MotorcycleServiceRetryTests.An_invalid_new_plate_is_refused_at_once_with_the_reason_of_the_domain` | Red: the generic message |
| 8 | `MotorcycleServiceRetryTests.A_publish_that_fails_once_for_a_passing_reason_is_tried_again_with_the_same_event` | Red: two ids |
| 9 | `MotorcycleServiceRetryTests.A_save_that_fails_once_for_a_passing_reason_starts_clean_and_stores_one_motorcycle` | Red: "Plate already exists" |

Integration tests (`tests/MotorcycleRental.IntegrationTests/MotorcycleRetryTests.cs`, `ApiFixture`, real PostgreSQL):

| # | Test | Starts |
|---|---|---|
| 10 | `A_repeated_plate_is_refused_without_waiting_for_a_retry`: only the second registration is timed, bound 800 ms | Red: 2055 ms |
| 11 | `An_invalid_new_plate_is_refused_at_once_with_the_reason`: answer, time and the stored plate | Red: the generic message |
| 12 | `A_save_that_fails_once_for_a_passing_reason_stores_one_motorcycle`: a host of its own (`ApiFixture.NewHost`) with an EF command interceptor that fails the first `INSERT INTO "Motorcycles"` with an `NpgsqlException` that says it is transient | Red: 400 "Plate already exists", as the review measured |

The id of the event is covered by the unit test (8), not by the broker fixture: making the real RabbitMQ publisher fail once would need a fault of the broker between two attempts of one request, and what is proven is that the service hands the same instance to each attempt, which the unit test sees directly.

Each fix is then seen undone once: the call to `DiscardChanges` removed makes tests 9 and 12 fail (`evidence/03-deliberate-break.txt`).

## Decisions

### 1. Where the retry policy belongs, and whether the hand-written loop stays

`IRetryService` stays in the domain for now; moving it to the application layer is #164, which depends on this issue. The loop stays, in one method instead of two copies.

| Option | Cost | Chosen |
|---|---|---|
| Keep the small loop, with a classifier of failures | About forty lines, all of them tested here | Yes |
| Polly or `Microsoft.Extensions.Resilience` | A new dependency, with its own configuration and updates, for three call sites | No |
| The execution strategy of Npgsql (`EnableRetryOnFailure`) | Retries each `SaveChanges` by itself, so a transaction opened by the code later (none today) must be wrapped in the strategy or it throws; it does not cover the broker, and it would retry inside the loop of the service | No |

### 2. What is transient

A separate class, `TransientFailures`, in `Infrastructure` because it names types of Npgsql and RabbitMQ. It walks the chain of inner exceptions (the object mapper wraps the failure of the driver in `DbUpdateException` or `InvalidOperationException`). A `DomainException` stops the walk as not transient; an `NpgsqlException` answers with its own `IsTransient`; `TimeoutException`, `BrokerUnreachableException`, `OperationInterruptedException` (which `AlreadyClosedException` derives from), `IOException` and `SocketException` are transient; everything else is not.

### 3. The wait comes from the clock

| Option | Cost | Chosen |
|---|---|---|
| `Task.Delay(delay, TimeProvider)` with the `TimeProvider` the application already registers; in unit tests a small hand-written clock (`Support/InstantDelays.cs`) whose timers fire at once and that records each wait asked | Twenty lines of test support, no new package; the tests also say how long the code meant to wait | Yes |
| `FakeTimeProvider` of `Microsoft.Extensions.TimeProvider.Testing` | A new package (not referenced today), and the test has to advance the clock while the retry is waiting | No |
| A delay given to the constructor, zero in tests | The production wait would then not be tested at all | No |

### 4. A retried save starts clean

`IUnitOfWork.DiscardChanges()` forgets every change not yet committed (`ChangeTracker.Clear()` in `UnitOfWork`).

| Option | Cost | Chosen |
|---|---|---|
| The service calls it at the start of each attempt of the save of `CreateAsync`, and builds the motorcycle inside the attempt | Explicit at the one place where a retried attempt adds an entity; the attempt holds only what it adds | Yes |
| The unit of work clears itself after any failed commit | Every caller would lose its tracked entities after a refusal of the database, also where nothing is retried (rentals, drivers) | No |
| Build the motorcycle once outside the retry and add the same instance again | Works with the object mapper of today, which keeps a failed `Added` entity and ignores a second add of it, but leaves the attempt depending on what a failed save left behind | No |

`UpdatePlateAsync` and `DeleteAsync` do not call it: their entity is loaded before the retry, a failed attempt leaves that one entity in the same state, and the next attempt issues the same statement. Clearing there would detach the motorcycle and its rentals, and `Update` would attach the whole graph again as modified.

## Out of scope

The transactional outbox (#56): the event is still published after the commit. The shape and the status code of error answers (#132). The check at the public URL is made after the merge, by the deploy of `main`.
