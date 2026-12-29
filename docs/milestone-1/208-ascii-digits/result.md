# Issue #208: result

A company number or a licence number written in digits of another script is now refused on its field (400, "CNPJ must have 14 digits" or "CNH must have 11 digits"). Only the digits 0 to 9 count. A driver stored before with other digits is read as stored and goes on renting.

## What was done

- `DocumentDigits.Of` in the domain is the one cleaning; the validator, the two value objects and the four searches of the repository use it.
- `CNPJ` and `CNH` have a private constructor for EF Core, so a stored row is not judged again.
- The document of the API says "digits from 0 to 9" for both numbers.
- The risk RK-35, the decisions D118 to D120, the lines cited by the process model and the diagnosis, and the test counts of `CLAUDE.md`.
- Tests: 434 unit and 379 integration before, 457 and 392 after, 0 failures.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The defect seen failing before the change | `evidence/01-red.txt`: 201 and a second driver for each of the six rows; origin in `evidence/04-origin.txt` |
| A registered number in other digits is refused on its field | `A_registered_number_written_in_other_digits_is_refused_on_its_field` |
| Common punctuation still accepted, and the duplicate still found | `A_registered_number_is_refused_with_or_without_punctuation` |
| The validator and the value object give one verdict | `DriverDocumentTests` |
| A driver stored before goes on being read and renting | `A_driver_stored_with_other_digits_is_read_and_goes_on_renting`; `evidence/02-old-row-red.txt` |
| Each test goes red when its rule is broken | `evidence/03-deliberate-breaks.txt` |
| The cleaning is written once | `evidence/07-references-and-artifacts.txt` |
| Nothing else changed | `evidence/06-characterization.txt`: identical; no pending model change |
| The quality gate | `evidence/05-suite.txt` |
| The refusal verified at the public URL | `evidence/08-public-url.txt`: 400 on `cnpj` and on `cnhNumber`, and neither driver is found after |

## What changed from the plan

- The risk is RK-35, not RK-32, which #206 took; RK-33 and RK-34 are reserved for other issues. `docs/test-plan.md` is not changed: it lists the high risks only, and this one is medium.
- The properties of `CNPJ` and `CNH` did not need `private set`.
- With `DocumentDigits` back to `[^\d]`, the test of scenario 3 goes red too, by its rows with one digit more.
- The issue took two pull requests: #218 with the code, and a second one with the proof at the public URL, the roadmap and the hurdle about EF Core.

## What was learned

- EF Core does run the public constructor of an owned value object when it reads a row: without the private one, reading an old driver answered 409. A stricter rule in a constructor is a change to what can be read.
- A table of typed values gave the rows of the tests directly; the other digits as `\u` escapes stay legible and survive editors.
