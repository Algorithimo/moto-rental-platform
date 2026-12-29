# Result of #280: the expected refusals of a use case are answered and logged in one place

## What was done

`Application/Services/ExpectedRefusal.cs` runs a use case and answers the refusals the operation lists, of four kinds:
a rule, the last guard of the database, a conflict and a record deleted meanwhile. The fourteen `catch` blocks of
`DriverService`, `MotorcycleService` and `RentalService` are gone. What is not in a list is not caught. No sentence,
status, log level, template or category changed.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| Same status, sentence and entry | `EachOperationRefusalTests` (15 pairs: kind, sentence, one Warning, template, text, exception or none), green before the refactor and after; `ExpectedRefusalLogTests` and `ErrorKindTests` with their assertions unchanged; `evidence/03-characterization.txt` |
| No service handles a refusal by itself | `evidence/02-search-and-red.txt`: 14 blocks before, one `catch` after, in `ExpectedRefusal.cs` |
| What an operation does not expect leaves it | `EachOperationRefusalTests`, the 17 pairs; `ExpectedRefusalTests` |
| Unexpected: 500 with its stack | `IdempotencyTests.A_rental_that_fails_for_a_cause_nobody_expected_...`; `ExpectedRefusalTests.An_exception_that_is_no_refusal_...` |
| Refused rental and refused return repeated; a 500 is not kept | `A_repeated_request_gets_the_first_refusal_...`, `A_repeated_return_gets_the_first_refusal_...`, `A_failure_is_not_stored_...` |
| Each kind broken on purpose | `evidence/01-breaks.txt`, B1 to B9, each turned a test red |
| Architecture, suite and characterization | 598 unit and 540 integration, 0 failures (before: 559 and 538); 16 build warnings, as before; four files of the characterization identical |
| Code references right | `check-references.mjs`: 159 references, 0 broken; the moved lines of `diagnosis.md`, `process.md` and `requirements-specification.md` read against the text |

## What differs from the plan

- B8 (`DeletedMeanwhile` taken out of the list of the rental): `EachOperationRefusalTests` and `ExpectedRefusalLogTests`
  turned red, and `ForeignKeyConflictTests` did not, against what the plan said. `ErrorAnswer` translates an
  `EntityNotFoundException` that reaches the middleware into the same 404 with the same message. The entry of the log
  changes, and the answer would no longer be stored under the `Idempotency-Key`, which no integration test shows.
- T4 asks for the one entry of `ErrorHandlingMiddleware`, not for the one Error of the log: the object mapper writes an
  Error of its own for the command that failed.
- The methods that moved are no longer `async`: each returns the task of `HandledAsync`, and had nothing outside its
  `try`.

- The plan said that an exception not in the list is answered 500, and that a forgotten case costs a visible 500. False:
  `ErrorAnswer.From` answers 409 for `BusinessRuleException` and `InvalidDomainOperationException`, 404 for
  `EntityNotFoundException` and 500 for the rest. A forgotten case may keep the right status and still write an Error
  with its stack and keep nothing under the `Idempotency-Key`. Found by the review; the plan, the comment of
  `ExpectedRefusal`, `CLAUDE.md` and D169 are corrected.
- The summary of the suite that step 7 of the plan asked for was added after the review (`evidence/04-suite.txt`).

## Public URL

No request can show the change: every answer is the same, byte for byte. The tests and the characterization are the
proof; the deploy after the merge still has to pass.

## Also in this pull request

A commit of its own corrects the records left by #278 (section T54 of `docs/roadmap-andamento.md`, an unused `using`
in `Support/Fakes.cs`, the count of references in `CLAUDE.md`).

## What was learned about the practice

The table of the fifteen pairs, written and seen red before any production line, was enough for the three services to
move with no test edited. No defect found, so the risk register is unchanged.
