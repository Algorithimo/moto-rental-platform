# Issue #185: result

## What was done

- `Driver.SetBirthDate` compares and stores the day of the calendar: the hour and the kind of the date are removed before the comparison with the limits of 18 and 100 years. It is the only change in the production code.
- The defect is there since the first commit of the code (db8dadf, `evidence/05-origin.txt`): the entity compared the instant sent with the midnight of the limit, so any hour after 00:00 on the 18th birthday was "too young", while the validator compared days and accepted.
- A test asks the validator and the entity about the same birth dates with the same "today" and requires one verdict: the day before, the day and the day after the 18th birthday, both sides of the limit of 100 years, 29 February as today and as the birthday, each in five written forms (`BirthDateAgreementTests`).

## Answers that changed

| Sent | Before | Now |
|---|---|---|
| A birth date on the 18th birthday with an hour and no offset, or ending in `Z` (`T10:00:00`, `T23:59:59`, `T10:00:00Z`) | 409, "Driver must be at least 18 years old" | 201, the date answered and stored as the day |
| An accepted birth date ending in `Z` | the 201 answered `...T00:00:00Z`, the later read `...T00:00:00` | both answer `...T00:00:00` |

No refusal changed its status, its place or its sentence; dates with no hour and dates with an offset answer as before (table of 50 inputs compared by the reviewer between `main` and the branch).

## Proof

| Criterion | Proof |
|---|---|
| A birth date sent with an hour on the 18th birthday is accepted | `DriverBirthDateTests`, `BirthDateTests` (through the API, reading the stored row); red in `evidence/01-red.txt` |
| The validator and the entity give the same answer around the 18th birthday, with and without an hour | `BirthDateAgreementTests`; the reviewer broke the validator alone in two ways and the entity alone in two ways, and it failed each time |
| The stored birth date has no hour | `BirthDateTests` reads the row; the column is `date` |
| Verified at the public URL | `evidence/08-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator: 404 unit and 262 integration pass (baseline 339 and 247). The orchestrator put the comparison with the hour back and 9 unit tests failed. Characterization identical to the one of `main`; no pending change of the model.

## Review

Rejected once, for two faults of the documents and none of the code: the pasted output of `evidence/01-red.txt` held the full path of the local folder, with the name of the user of the machine (the commits of the branch were rewritten before the first push, so no pushed commit holds it); and the traceability table of the risk analysis still counted 29 risks. Approved at the second reading, which also asked for and received the case of the 18th birthday of someone born on 29 February.

## Differences from the plan

- Ten cases were added after the review (born on 29 February: refused on 28 February 2026, accepted on 1 March 2026).

## Risk register

RK-30 is new, "not foreseen": one rule written in two places that answer differently. The reviewer notes that it could also be read as one more case of RK-22; the owner confirms at the review of the milestone (open point PA-33).

## Found and not changed

- The return of a rental answers `returnDate` with the hour that was sent (`2030-06-18T10:00:00`, also with `Z`) and the later read answers the day (`2030-06-18T00:00:00`); `Rental.ProcessReturn` stores what it receives. No rule compares that hour. It exists on `main` before this issue; reproduced by the reviewer. Proposed to the owner as an issue of its own (open point PA-34).
- `docs/test-plan.md` states "17 of 17" high risks and the register has 16 (open point PA-35).

## What was learned

- A pasted output of a test run carries the paths of the machine. Evidence is read for them before the commit (recorded under "Known hurdles").
- A checker of counts covers the lines it knows: the traceability table of the risks was outside it and was found by reading.
