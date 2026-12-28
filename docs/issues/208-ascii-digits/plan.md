# Issue #208: plan

Approach: bdd+tdd

A defect: the first test reproduces it. #206, #209 and #207 enter before; nothing of theirs is done here.

## Practice

Specification by example (a table of what is typed and what happens), then TDD. The rule is about values, so a table says it better than prose, and its rows become the data of the tests.

## The defect

`Regex.Replace(value, @"[^\d]", "")` keeps the decimal digits of every script. It is written seven times: `CNPJ.cs:16`, `CNH.cs:16`, `CreateDriverRequestValidator.cs:66`, `DriverRepository.cs:17`, `:26`, `:34` and `:42`. All agree, so nothing refuses the number, and the unique indexes compare text (`DriverConfiguration.cs:35` and `:52`), so the same number in other digits is another value.

The sign-up is told of the mistake by the validator, which runs while the body is read: 400, `errors` by field. The search and the value objects run after it.

## The change

1. **One cleaning.** `Domain/ValueObjects/DocumentDigits.cs`, a public static class with one method, `Of(string value)`, that removes what is not `[0-9]`. The seven places call it. It is in the domain because the application and the infrastructure both reference the domain, and the domain neither of them.
2. **A stored row is read as it is.** `CNPJ` and `CNH` get a private constructor with no parameters, for EF Core, as `Driver` has (`Driver.cs:22`), and their property becomes `{ get; private set; }`. The public constructor stays the only way for the code to make one, with every check.
3. **The document of the API.** In `CreateDriverRequest.cs`, "14 digits" becomes "14 digits from 0 to 9" and "11 digits" becomes "11 digits from 0 to 9": that text is changed together with its validator (`CLAUDE.md`, #133).

No migration, no new sentence, no new status. `GetByCNPJAsync` and `GetByCNHAsync` have no caller; they use the cleaning and are not removed here.

### Decisions

| Question | Decision | Why |
|---|---|---|
| How is a driver stored before with other digits treated? | Kept and answered as stored; reads and rents as any driver | The row cannot be written in 0 to 9 without the risk of meeting the driver who has that number, and converting and joining are out of scope. Refusing to read it would stop a rental in progress from being returned |
| Such a number is signed up again in 0 to 9 | Accepted, as today | Finding it needs the conversion that is out of scope. It is written in the risk register as what is left |
| A complete number in 0 to 9 with one more digit of another script | The extra character is removed, as a letter is today, and the number is accepted | "Count only 0 to 9 as digits". The criterion refuses other digits **in place of** 0 to 9. What is stored is the number in 0 to 9, so the duplicate is still found. Today it is refused for having 15 digits |

## Alternatives considered

| Alternative | Why not |
|---|---|
| Convert other digits to 0 to 9 | Out of scope; refusing is simpler |
| Refuse any character that is not a digit or common punctuation | Changes what is accepted today (spaces, letters) and needs a new sentence |
| A `CHECK` constraint in the database | It needs a migration, which fails if one old row has other digits |
| Leave the constructors as they are | An old driver would no longer be read: see scenario 5 |
| Map the two numbers with a value conversion instead of a private constructor | Changes the mapping, the indexes in the model and the queries; kept as the way out if the private constructor is not used by EF Core |
| Only unit tests | The defect is what two sign-ups leave in the database, and the read of an old row is done by EF Core |

## Behaviour (BDD)

Examples. The other digits are written in the tests as `\u` escapes, so that no editor changes them.

| Typed as company number | Today | After |
|---|---|---|
| `12345678000195` | stored | the same |
| `12.345.678/0001-95`, or with spaces around | stored as `12345678000195` | the same |
| `1234567800019`, `123456780001955` | 400, "CNPJ must have 14 digits" | the same |
| `11.111.111/1111-11` | 400, "CNPJ is not valid" | the same |
| the 14 digits in Arabic-Indic (`\u0661\u0662...`) or full width (`\uFF11\uFF12...`) | **stored as another number** | 400, "CNPJ must have 14 digits" |
| `1234567800019\u0665` (only the last digit is another) | **stored as another number** | 400, "CNPJ must have 14 digits" |
| `12345678000195\u0665` (complete, and one more) | 400, "CNPJ must have 14 digits" | stored as `12345678000195` |
| empty, spaces only | 400, "CNPJ is required" | the same |

The licence number has the same rows with 11 digits (`12345678901`, `123.456.789-01`) and the sentences "CNH must have 11 digits" and "CNH number is required"; it has no row for one repeated digit, because the code has no such rule for it.

**Scenario 1: a registered number, in other digits.**
Given the driver DRV-001 with company number 12345678000195 and licence 12345678901,
when DRV-002 signs up with one of the two numbers in other digits (all of them, or only the last) and the other number of its own,
then the answer is 400 with that field alone (`cnpj` or `cnhNumber`) and the sentence of its length, and the database still has one driver.

**Scenario 2: common punctuation.**
Given no driver,
when someone signs up with `12.345.678/0001-95` and `123.456.789-01`,
then the answer is 201 and `12345678000195` and `12345678901` are stored.

**Scenario 3: a registered number, with or without punctuation.**
Given the driver of scenario 2,
when another one signs up with one of the two numbers, without punctuation, with it, or complete and followed by a digit of another script,
then the answer is 409, "CNPJ already exists" or "CNH already exists", and one driver is stored.

**Scenario 4: one verdict.**
Given each value of the table,
when the request and the value object are both asked,
then both accept or both refuse, as the column "After" says.

**Scenario 5: a driver stored before the change.**
Given a driver with an active rental whose two numbers are stored in Arabic-Indic digits,
when the driver is read by id and by identifier, the rental is read, simulated and returned, and the driver rents again,
then each answer is the one of any driver (200, and 201 for the new rental), and the numbers are answered as they are stored.

**Failure of what the change leans on.** No lock, wait, retry or cache is added. The unique index is the guard when two sign-ups arrive together: the second is answered 409 with the sentence of scenario 3 and one driver is stored. `One_company_or_licence_number_signed_up_many_times_at_the_same_moment_is_stored_once` (`ConcurrencyTests`) holds it already; with this change every new value that reaches the index is in 0 to 9.

## Test plan (TDD)

(I) the API with PostgreSQL in a container and the clock of the fixture; (U) no container.

| # | Test | Level and file | At first |
|---|---|---|---|
| 1 | `A_registered_number_written_in_other_digits_is_refused_on_its_field` (scenario 1; rows: each document, in Arabic-Indic, in full width, only the last digit) | I, `DriverSignUpTests` | **Red**: 201 and two drivers. Its output goes to `evidence/01-red.txt` before any change |
| 2 | `A_driver_stored_with_other_digits_is_read_and_goes_on_renting` (scenario 5) | I, `DriverSignUpTests` | Green today; red once the cleaning changes, green with the private constructors |
| 3 | `The_request_and_the_company_number_give_the_same_verdict`, `The_request_and_the_licence_number_give_the_same_verdict` (scenario 4; each row has the value and the verdict expected) | U, new `Domain/DriverDocumentTests.cs` | Rows with other digits red on the code of today |
| 4 | `A_registered_number_is_refused_with_or_without_punctuation` (scenarios 2 and 3: the first sign-up has punctuation, and what was stored is asserted) | I, `DriverSignUpTests` | Green, except the rows with one digit more |
| 5 | `Each_rule_is_stated_where_the_client_meets_it`: "from 0 to 9" is asked of `cnpj`, and a line for `cnhNumber` is added (BR-09: "11 digits from 0 to 9", "one driver only") | I, `ApiDocumentTests` | Red |

**Order.**

1. Write test 1, run it, save the output. If it is not red, stop: the issue is closed with that evidence.
2. Write test 2 and see it green on the code of today. The constructor refuses such a number after the change, so the test signs up and rents with normal numbers and then writes the row with an `UPDATE` through `ExecuteSqlAsync`, as `IdempotencyTests` does. For the return, use a date that #206 accepts.
3. Add `DocumentDigits` and use it in the seven places: test 1 turns green and test 2 must turn red. Save that output (`evidence/02-old-row-red.txt`): it answers the first item of "Not confirmed". Then the private constructors: test 2 green. Steps 1 to 3 are one commit, so that no commit has a red test.
4. Test 3, test 4, then test 5 with the comments.

**If test 2 stays green in step 3**, EF Core does not run the constructor: the private constructors are not written, the test stays, and `result.md` says so. **If it stays red with the private constructors**, use the value conversion of the alternatives.

**Broken on purpose, one at a time** (`evidence/03-deliberate-breaks.txt`):

| Break | Must turn red |
|---|---|
| `DocumentDigits` back to `[^\d]` | 1, 3 |
| Only the validator, or only one value object, with its own `[^\d]` | 3 |
| Without the private constructor of `CNPJ`, then of `CNH` | 2 |
| The value object keeps the punctuation | 4 |

The search for a duplicate has no break that a test sees: when it misses, the unique index refuses with the same sentence. That it uses the one cleaning is checked by search (below).

### Verification

| Criterion | Proof |
|---|---|
| The defect was seen | `evidence/01-red.txt`; where it came from: `git log -S'[^\d]'` and `git blame` on the four files, and `git bisect` with test 1 if there is a good commit to start from |
| The cleaning is written once | a search for `[^\d]` in `MotorcycleRental/src` finds nothing, and `[^0-9]` only `DocumentDigits.cs` |
| Nothing else changed | the characterization (`run.sh`) before and after, identical; `dotnet ef migrations has-pending-model-changes` finds none |
| The quality gate | `dotnet test MotorcycleRental/MotorcycleRental.sln`, whole suite |
| Public URL, after the deploy | two sign-ups, one for each document in other digits: 400 with the field; then `GET /api/drivers/by-identifier/{identifier}` of each: 404. Send the digits as JSON escapes (`\u0661`), so that the encoding of the terminal does not change them |

**Pages in the same pull request.**

- `docs/risk-analysis.md`: a new row with the next free number (RK-32, if the issues before this one took none). Not foreseen; found by the security audit of Milestone 1: one document belongs to more than one driver, because a number in other digits is another value. Product, FR-11, probability 1 (the cleaning is one and a test keeps it), impact 3 (the same as RK-06: one person with two active rentals), 3 Medium. What is left: a driver stored before with other digits. The levels, the categories, the counts, the traceability, the version and the entry of section 6 change with it, and "RK 31" in `CLAUDE.md`.
- `docs/process.md` and `docs/diagnosis.md` cite lines of the files changed: run `check-references.mjs` for each and read the printed lines. `node docs/tools/check-artifacts.mjs` after.
- `docs/roadmap.html` and `docs/roadmap.md` do not have #208 at the commit this plan was written from: add it if the issues before did not, and add it to `SNAPSHOT.closed`.

## Not confirmed

Items 1 to 3 were answered after the plan by reading the source of EF Core 10.0.16, the version in use (nothing was run; test 2 still proves them here):

1. **EF Core runs the public constructor of `CNPJ` and `CNH` when it reads a row.** Yes: a parameter with the name and the type of a mapped property binds to it (`PropertyParameterBindingFactory`), and that property is not filled again.
2. **With a private constructor with no parameters present, EF Core chooses it.** Yes: with no service parameters, the constructor with fewer property parameters wins (`ConstructorBindingFactory`; its own test is `Binds_to_parameterless_constructor_if_no_services`). A property with no setter is written through its field, so try without `private set` first.
3. **What the client would receive without the private constructors.** 409: the exception leaves the reading as it was thrown, and `ErrorAnswer` turns it into a refusal. What the private constructor costs: an invalid stored value is read in silence.
4. Whether the published database has a driver stored with other digits. The plan does not depend on it.
5. The commit that introduced the expression: no shell here to read the history.
