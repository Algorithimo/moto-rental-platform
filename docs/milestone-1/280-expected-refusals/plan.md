Approach: tdd

# Plan of #280: answer and log the expected refusals of a use case in one place

BDD is skipped: no answer changes, so there is no new scenario to describe. Another part of the same pull request, in a
commit of its own, corrects the records left by #278; it is not part of this plan.

## Practice

Characterization first, then TDD. The fourteen `catch` blocks of today are written as a table and each row becomes a test
that is green on the present code. The single place is then built test first, and the services move to it one at a time
with the table green. Each kind of refusal is broken on purpose at the end.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Only the tests of today as the net | None reads the level or the whole text of an entry, and none proves what an operation does **not** treat (see "What holds each row today") |
| One fixed mapping from exception to answer, for every operation | Changes behaviour: a delete keeps the exception of a rule and a rental does not; an exception that leaves an operation today would become a 409 |
| Let the refusals reach the error middleware | Forbidden by the issue: `IdempotencyMiddleware` releases the key when an exception passes, so the refusal would not be stored (ADR 0009) |
| A base class of the three services | Ties the services by inheritance for one method; a static method with the logger as a parameter does the same |
| An injected service with an interface | Nothing replaces it, and three constructors and every test that builds a service would change |
| A decorator of the services, or a pipeline of use cases | The list of what each operation expects would live away from the operation; far larger |
| An architecture test that refuses a `catch` in a service | The compiler writes a `catch` in every `async` method and hides the type of a filtered one, so the test would be fragile. The issue asks for a search (D169) |

## What each operation does today

Every entry is a **Warning**, in the category of its service (`ILogger<DriverService>` and so on). `m` is the message of
the exception. Lines are the ones of `main` 5d595ff.

| # | Operation | Exception | Kind (status) | Sentence | Entry (template) | Exception in the log |
|---|---|---|---|---|---|---|
| 1 | Sign-up, `DriverService.cs:85` | `BusinessRuleException` | Refusal (409) | `m` | `Business rule violation: {Reason}` | no |
| 2 | Photo, `:154` | `BusinessRuleException` | Refusal (409) | `m` | `Business rule violation: {Reason}` | no |
| 3 | Photo, `:159` | `ConcurrencyConflictException` | Refusal (409) | driver changed | `Conflict with another request` | yes |
| 4 | Registration, `MotorcycleService.cs:100` | `BusinessRuleException` | Refusal (409) | `m` | `Business rule violation: {Reason}` | no |
| 5a | Plate, `:215` | `InvalidDomainOperationException` | Refusal (409) | `m` | `Cannot update motorcycle plate: {Reason}` | no |
| 5b | Plate, `:215` | `BusinessRuleException` | Refusal (409) | `m` | `Cannot update motorcycle plate: {Reason}` | no |
| 6 | Plate, `:220` | `ConcurrencyConflictException` | Refusal (409) | motorcycle changed | `Conflict with another request` | yes |
| 7 | Delete, `:266` | `BusinessRuleException` | Refusal (409) | `m` | `Cannot delete motorcycle` | **yes** |
| 8 | Delete, `:272` | `ConcurrencyConflictException` | Refusal (409) | motorcycle changed | `Conflict with another request` | yes |
| 9 | Rental, `RentalService.cs:104` | `EntityNotFoundException` | **NotFound (404)** | `m` | `Rental of a record deleted at the same moment` | yes |
| 10 | Rental, `:110` | `ConcurrencyConflictException` | Refusal (409) | motorcycle changed | `Conflict with another request` | yes |
| 11 | Rental, `:116` | `BusinessRuleException` | Refusal (409) | `m` | `Business rule violation: {Reason}` | no |
| 12 | Simulation, `:191` | `InvalidDomainOperationException` | Refusal (409) | `m` | `Cannot simulate return: {Reason}` | no |
| 13 | Return, `:235` | `InvalidDomainOperationException` | Refusal (409) | `m` | `Cannot process return: {Reason}` | no |
| 14 | Return, `:240` | `ConcurrencyConflictException` | Refusal (409) | `Rental is not active` | `Rental returned by another request at the same moment` | yes |

- Driver changed: "The driver was changed or deleted by another request. Read it again and repeat the operation".
- Motorcycle changed: "The motorcycle was changed or deleted by another request. Read it again and repeat the operation".

Fourteen blocks, fifteen pairs of operation and exception, because the block of the plate takes two types.

**What each operation does not treat.** It leaves the service, writes nothing in the category of the service and is
answered by the error middleware according to its type (`ErrorAnswer.From`: 409, 404 or 500). Seventeen pairs:

| Operation | Leaves today |
|---|---|
| Sign-up | conflict, invalid operation, not found |
| Photo | invalid operation, not found |
| Registration | conflict, invalid operation, not found |
| Plate | not found |
| Delete | invalid operation, not found |
| Rental | invalid operation |
| Simulation | business rule, conflict, not found |
| Return | business rule, not found |

**What is not an exception.** A refusal the operation returns by itself ("CNPJ already exists", "Driver not found", the
rental records found by the check of the delete, a validation) writes no warning today, and must go on writing none. "Plate
already exists" at the registration is thrown, and is therefore logged: it stays thrown.

## What holds each row today

"Log" is whether the presence of the exception is asserted. **No row has its level or its whole entry asserted.**

| # | Answer | Log |
|---|---|---|
| 1 | `ExpectedRefusalLogTests` "sign-up"; `ConcurrencyTests` (repeated numbers and identifier) | same unit test |
| 2 | `ExpectedRefusalLogTests` "photo" | same |
| 3 | `ErrorKindTests.A_record_changed_by_another_request_...`; `RefusalSentenceTests` (photo) | `What_nobody_expected_keeps_its_exception` |
| 4 | `ExpectedRefusalLogTests` "registration"; `ConcurrencyTests` (plate) | same unit test |
| 5a | `ExpectedRefusalLogTests` "plate change"; `PlateChangeRaceTests` | same unit test |
| 5b | **none** | **none** |
| 6 | `ErrorKindTests`; `PlateChangeRaceTests` (does not wait for ever) | `What_nobody_expected_...` |
| 7 | `ForeignKeyConflictTests` (sentence and 409) | `What_nobody_expected_...` |
| 8 | `ErrorKindTests`; `PlateChangeRaceTests` | `What_nobody_expected_...` |
| 9 | `ForeignKeyConflictTests` (404, both records) | `What_nobody_expected_...` |
| 10 | `PlateChangeRaceTests` (two tests) | `What_nobody_expected_...` |
| 11 | `ExpectedRefusalLogTests` "rental"; `RentalFlowTests`; `ConcurrencyTests` | same unit test |
| 12 | `ExpectedRefusalLogTests` "simulation" | same |
| 13 | `ExpectedRefusalLogTests` "return"; `ReturnDateFloorTests` | same unit test |
| 14 | `ConcurrencyTests` (return many times), by luck of the order | `What_nobody_expected_...`, without the sentence |

With no test at all: row 5b; the seventeen pairs that leave the service; a **refused return** repeated with its key (the
rental has one); the stack in the log of a failure inside an operation of the three services (`An_error_500_writes_its_stack`
goes through a list, which has no `catch`). T1 to T4 below cover them before any production line changes.

## Design

One new file, `MotorcycleRental.Application/Services/ExpectedRefusal.cs`, with one public class. A value describes one
refusal an operation expects; a static method runs the use case. Shape (names may be adjusted, the four kinds may not):

```csharp
public sealed class ExpectedRefusal
{
    // the message of the rule, in the answer and in the log; no exception in the log
    public static ExpectedRefusal Rule<TException>(string entry = "Business rule violation: {Reason}") where TException : DomainException;
    // BusinessRuleException found only by the database: the message in the answer, the exception in the log
    public static ExpectedRefusal LastGuard(string entry);
    // ConcurrencyConflictException: the sentence of the operation in the answer, the exception in the log
    public static ExpectedRefusal Conflict(string sentence, string entry = "Conflict with another request");
    // EntityNotFoundException: NotFound with its message, the exception in the log
    public static ExpectedRefusal DeletedMeanwhile(string entry);

    public static Task<ApiResponse<T>> HandledAsync<T>(ILogger logger, ExpectedRefusal[] expected, Func<Task<ApiResponse<T>>> useCase);
}
```

| Operation | Expects |
|---|---|
| Sign-up, registration | `Rule<BusinessRuleException>()` |
| Photo | `Rule<BusinessRuleException>()`, `Conflict(driver changed)` |
| Plate | `Rule<InvalidDomainOperationException>("Cannot update motorcycle plate: {Reason}")`, the same for `BusinessRuleException`, `Conflict(motorcycle changed)` |
| Delete | `LastGuard("Cannot delete motorcycle")`, `Conflict(motorcycle changed)` |
| Rental | `DeletedMeanwhile("Rental of a record deleted at the same moment")`, `Conflict(motorcycle changed)`, `Rule<BusinessRuleException>()` |
| Simulation | `Rule<InvalidDomainOperationException>("Cannot simulate return: {Reason}")` |
| Return | `Rule<InvalidDomainOperationException>("Cannot process return: {Reason}")`, `Conflict("Rental is not active", "Rental returned by another request at the same moment")` |

Rules for the implementer:

- One `catch (DomainException ex) when (...)`, whose filter asks whether the operation expects it. What is not expected is
  never caught, so its stack is untouched. No `catch (Exception)`.
- The logger is the one of the service, so the category of an entry does not change.
- The retry stays inside the use case: a refusal passes through it as today.
- In a method, `try` and `{` become `return ExpectedRefusal.HandledAsync(_logger, [...], async () =>` and `{`. The body
  keeps its indentation, so the diff shows only the edges and few lines move. The comment of a removed `catch` that says
  why the case exists goes beside its entry in the list.
- Nothing in a body changes: no returned refusal becomes thrown, nor the opposite.
- `MotorcycleCreatedHandler` also catches a `BusinessRuleException`. It is not one of the three services and answers
  nobody: untouched.

## Test plan (TDD)

### Before the refactor: characterization, green on the present code

Support, tests only: `RecordingLogger` also keeps the level and the template (`{OriginalFormat}`) of an entry; the private
`UnreachableDatabase` of `ErrorKindTests` becomes `FailingUnitOfWork(Exception failure)` in `Support/Fakes.cs`, which throws
the given exception at the first repository asked. Both tests of `ErrorKindTests` and `ExpectedRefusalLogTests` keep their
assertions.

| # | Test | Level |
|---|---|---|
| T1 | `EachOperationRefusalTests.An_expected_refusal_keeps_its_kind_its_sentence_and_its_entry`: the fifteen pairs, one case each. Asserts one entry only, Warning, the template, the whole text, the same exception or none, the kind and the only sentence | unit |
| T2 | `EachOperationRefusalTests.An_exception_the_operation_does_not_expect_leaves_it_and_writes_nothing`: the seventeen pairs. Asserts the same instance thrown and no entry | unit |
| T3 | `IdempotencyTests.A_repeated_return_gets_the_first_refusal_even_after_the_rental_was_returned` | integration |
| T4 | `IdempotencyTests.A_rental_that_fails_for_a_cause_nobody_expected_is_500_with_its_stack_in_the_log_and_the_key_is_free` | integration |

T3: rental of 7 days created on 2030-06-10; a return dated 2030-06-20 with key A is refused 409 ("Return date cannot be after
the expected end of the rental..."). A return dated 2030-06-18 with key B is done. The first request again with key A: the
same bytes, `Content-Type` and `Idempotency-Replayed: true`. A request that ran again would say "Rental is not active", so
the test tells a replay from a second run. Stored: one settlement, the one of key B.

T4: the insert of the rental throws `IOException` (`whenARentalIsStored`), with `RecordedLog`. The client gets 500 with the
generic sentence; the log has one Error of `ErrorHandlingMiddleware` with a stack and no entry of `RentalService`; no key and
no rental is stored.

T1 and T2 are the whole net of the refactor. As they start green, each is seen failing by changing one row of the present
code (the level of row 1; an extra `catch` in the sign-up) before the refactor, and the code is restored.

### The single place: red, green, one at a time

`ExpectedRefusalTests`, unit, with a `RecordingLogger` and a use case that is a lambda:

| # | Test |
|---|---|
| U1 | `The_answer_of_a_use_case_is_returned_as_it_is_and_nothing_is_written`, for a success and for a refusal the use case returned |
| U2 | `A_rule_that_refuses_is_answered_with_its_message_and_logged_without_the_exception` |
| U3 | `The_last_guard_of_the_database_is_answered_with_its_message_and_logged_with_the_exception` |
| U4 | `A_conflict_is_answered_with_the_sentence_of_the_operation_and_logged_with_the_exception` |
| U5 | `A_record_deleted_meanwhile_is_answered_not_found_and_logged_with_the_exception` |
| U6 | `A_refusal_that_is_not_in_the_list_leaves_as_it_is_and_writes_nothing` |
| U7 | `An_exception_that_is_no_refusal_leaves_as_it_is_and_writes_nothing` |

U6 and U7 are green as soon as U2 filters by type; they are shown failing by breaks B5 and B6.

Then each service moves, with T1, T2, `ExpectedRefusalLogTests` and `ErrorKindTests` green after each: `DriverService`,
`MotorcycleService`, `RentalService`. No test is edited in these three commits: a test that needs an edit there means that
behaviour changed.

### What the use cases lean on, and what a failure answers

The plan adds no lock, retry, time limit or cache. The new place stands around the ones that exist, so these stay green:

| Failure | The client gets | Stored | Test that exists |
|---|---|---|---|
| Waits for a motorcycle another request keeps, over three seconds | 409, motorcycle changed | nothing | `PlateChangeRaceTests`, plate, rental and delete |
| Waits, and the other ends in time | what it would get arriving after it | by that answer | `RefusalSentenceTests`, `ForeignKeyConflictTests` |
| A save fails for a passing reason, then works | 201 | one motorcycle, one event | `MotorcycleRetryTests` |
| The answer of a commit is lost | plate: 200; delete: 404, already gone | the change, once | `PlateChangeRaceTests`, `RefusalSentenceTests` |
| Fails half way for a cause nobody expected | 500 | nothing, and the key is free | T4, `A_failure_is_not_stored_and_the_same_key_runs_again` |
| A refused request is repeated with its key | the first refusal, byte for byte | nothing more | T3, `A_repeated_request_gets_the_first_refusal_even_after_its_cause_is_gone` |
| A return meets another return | 409, "Rental is not active" | one settlement | `ConcurrencyTests`, T1 row 14 |

### Deliberate breaks, after the refactor

One at a time in `ExpectedRefusal.cs` (B8 in a service), the output saved, the code restored.

| # | Break | Must turn red |
|---|---|---|
| B1 | A rule is logged with its exception | U2; T1 rows 1, 2, 4, 5a, 5b, 11, 12, 13 |
| B2 | The last guard is logged without its exception | U3; T1 row 7 |
| B3 | A conflict answers the message of the exception | U4; T1 rows 3, 6, 8, 10, 14 |
| B4 | A record deleted meanwhile answers `Refusal` | U5; T1 row 9; `ForeignKeyConflictTests` |
| B5 | The filter accepts any `DomainException` | U6; T2 |
| B6 | It catches `Exception` and answers a refusal | U7; `ErrorKindTests.A_failure_of_the_database_...`; T4 |
| B7 | The entry is written as Information | U2 to U5; T1, every row |
| B8 | `DeletedMeanwhile` is taken out of the list of the rental | T1 row 9; `ForeignKeyConflictTests` |
| B9 | A refusal is logged and thrown again | U2 to U5; T1; T3 |

### Acceptance criteria and their proof

| Criterion | Proof |
|---|---|
| Same status, sentence and entry | T1; the integration tests of "What holds each row today", unchanged; the characterization |
| No service handles a refusal by itself | `rg -n "catch\|LogWarning" MotorcycleRental/src/MotorcycleRental.Application/Services` finds only `ExpectedRefusal.cs`; the output before (fourteen blocks) and after is saved |
| What an operation does not expect leaves it | T2, U6 |
| Unexpected: 500 with its stack | T4, U7 |
| Refused rental and refused return repeated; a 500 is not kept | T3, `A_repeated_request_gets_the_first_refusal_...`, T4 |
| Each kind broken on purpose | B1 to B9 |
| Architecture, suite and characterization | `dotnet test MotorcycleRental/MotorcycleRental.sln`: 0 failures, 538 + 2 integration, and 559 unit plus the new cases, counted in `result.md`. `run.sh net10.0` on `main` and on the branch, built before each: four files identical |
| Code references right | `check-references.mjs` with no page, the printed lines read against the text; `check-artifacts.mjs`; `check-roadmap.mjs` |

Also: `dotnet build --no-incremental` gives the 16 warnings of today.

## Files that may be touched

- **Production, four:** `Application/Services/ExpectedRefusal.cs` (new), `DriverService.cs`, `MotorcycleService.cs`,
  `RentalService.cs`. Not the domain, the infrastructure, the API, the worker, the registrations or the constructors.
- **Tests:** `UnitTests/Application/EachOperationRefusalTests.cs` and `ExpectedRefusalTests.cs` (new);
  `UnitTests/Support/RecordingLogger.cs` and `Fakes.cs`; `ErrorKindTests.cs` (only the double that moved);
  `ExpectedRefusalLogTests.cs` (only the type of `Entries`); `IntegrationTests/IdempotencyTests.cs` (T3, T4).
- **Pages:** `docs/diagnosis.md`, `docs/process.md`, `docs/requirements-specification.md` (line references; the ones after
  the first removed `catch` of each file move, and in `diagnosis.md` also the second numbers, "line 59" and "line 89");
  `CLAUDE.md` (one pattern, the counts of tests); `docs/milestones.md` (D167 to D169); `docs/roadmap.md`,
  `docs/roadmap.html`, `docs/roadmap-andamento.md`; the folder of this issue.
- **Not touched:** `.github/`, the ADRs (none of their decisions changes), the risk register (no defect found).

The pattern for `CLAUDE.md`: a use case that can be refused by an exception runs inside `ExpectedRefusal.HandledAsync` and
lists what it expects; what is not in the list is answered by the error middleware according to its type; a service has no `catch`.

## Order of the commits

Each one builds and passes.

1. This plan.
2. T1, T2 and their support; then T3 and T4. No production file.
3. `ExpectedRefusal`, by U1 to U7, one commit for each red and green (small ones may be joined).
4. `DriverService` uses it.
5. `MotorcycleService` uses it.
6. `RentalService` uses it.
7. Evidence of the breaks, the search, the suite and the characterization.
8. Pages, records and `result.md`.

The commit about the records of #278 is separate from all of these.

## Decisions taken (to confirm)

| # | Decision | Reason |
|---|---|---|
| D167 | Each operation lists the refusals it expects, of four named kinds; the place is a static method that receives the logger of the service | Keeps every difference of today visible where the operation is, and changes no constructor and no log category |
| D168 | A refusal returned without an exception stays outside the place and unlogged; the handler of the worker stays as it is | Logging it would be a new entry, and the issue changes none |
| D169 | No architecture test forbids a `catch` in a service; the rule is a pattern in `CLAUDE.md`, proved by a search | See "Alternatives considered". What a forgotten case costs: see `docs/milestones.md` |

No open point and no risk is needed: PA-80, PA-81 and RK-49 stay free.

## Not confirmed

- That passing a log template as a parameter adds no warning to the build (analyzer rule CA2254 is believed to be only a
  suggestion by default). The build of step 3 tells; if it warns, the entry becomes a delegate that logs with a literal.
- That `{OriginalFormat}` is the last value of the state of an entry for a template with no placeholder too. T1 tells.
- The number of new unit cases counted by the runner: two theories of 15 and 17 and U1 to U7 are expected.
