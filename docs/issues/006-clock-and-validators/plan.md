# Issue #6: plan

## Triage

Label `tdd`: code with logic and no business scenario of its own (the rules were described in #5 and in the process model). BDD is skipped; planning is the test list.

## Design, in three lines

- "Today" is read in one place: `TimeProvider` (the clock of .NET), through one extension, `Today()`, which gives the day in the time zone of the clock.
- Validators and application services receive the clock in their constructor. Entities do not: the day is a parameter, as in the rental of #5.
- Audit timestamps (`CreatedAt`, `UpdatedAt`, the time of an event) are not rules and keep reading the system time.

## Test plan (TDD)

All unit tests. The clock is a fixed `TimeProvider` written in the test project; repositories are small fakes in memory; no database, no broker.

| # | Test (class: what it proves) | Starts |
|---|---|---|
| 1 | `PlateTests`: both formats accepted, case and spaces normalized, wrong formats and empty refused | green: existing code |
| 2 | `CnpjTests`: 14 digits with or without punctuation, wrong length, empty and repeated digit refused, formatting | green |
| 3 | `CnhTests`: 11 digits with or without punctuation, wrong length and empty refused | green |
| 4 | `ClockTests`: today is the day in the time zone of the clock, not the UTC day | **red** |
| 5 | `CreateDriverRequestValidatorTests`: exactly 18 today accepted, one day short refused, born on 29 February | **red** |
| 6 | `CreateMotorcycleRequestValidatorTests`: next year accepted, the year after refused with the limit in the message, 1900 and 1899 | **red** |
| 7 | `DriverTests` and the driver service: the same age boundary in the entity, with the day taken from the clock | **red** |
| 8 | `MotorcycleTests` and the motorcycle service: the same year boundary | **red** |
| 9 | The rental service takes the day of creation from the clock | **red** |
| 10 | `DependencyInjectionTests`: the application registers the system clock and the validators resolve | **red** |
| 11 | The other rules of the three validators (required fields, lengths, formats) | green |

Tests that start green are shown failing by changing the rule on purpose, as in #5. Each red test is one cycle and one commit.

## Learning note

- **Practice:** TDD, red, green, refactor.
- **Alternative: an interface of our own (`IClock`).** Not chosen: `TimeProvider` is in the base library since .NET 8, and the issue names it.
- **Alternative: the package with a ready fake clock** (`Microsoft.Extensions.TimeProvider.Testing`). Not chosen: a fixed clock is six lines, and one dependency less.
- **Alternative: a mocking library for the repositories.** Not chosen now: three small fakes are enough here, and the choice of a mocking library would be a decision of its own.
