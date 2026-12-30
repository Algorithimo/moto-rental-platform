# Issue #185: plan

Approach of the issue: **bdd+tdd** (specification by example). A defect: first the tests that reproduce it, then the fix.

## The defect

On the 18th birthday, `birthDate: "2008-12-25T10:00:00"` passed the request validator, which compares days, and was refused by the entity, which compared the hour too: 409, "Driver must be at least 18 years old". The same day sent as `2008-12-25` was accepted. Reproduced in the domain and through the API (`evidence/01-red.txt`).

**Where it came from** (`evidence/05-origin.txt`). `git log -S"birthDate > maxDate"` and `git blame` both give `db8dadf` ("Projeto Concluido"), the first commit of the code. The message says nothing about the rule. The code shows why it is that way: the entity received a `DateTime`, compared it as it came with `DateTime.Today.AddYears(-18)`, which is a midnight, and took `.Date` only when assigning the property. The validator of the same commit compared `birthDate.Date`. The two read as one rule and differ only for a date with an hour. #6 changed where "today" comes from and left the comparison.

`git bisect` was not used: the first commit already has the comparison, so there is no good commit to start from, and the signature of the entity changed in #6, so one unit test does not compile across the history. The Domain project of `db8dadf` was built apart and refused the 10:00 form.

## The fix

`Driver.SetBirthDate` makes the date a day of the calendar (no time of day, no time zone) before it compares and keeps it, as `RentalPeriod` does with the dates of a rental. The validator does not change.

## Behaviour

(U) unit, with the day given to the entity or a fixed clock; (I) the API with a real PostgreSQL, the clock of the fixture (10 June 2030). Forms: no hour, `T00:00:00`, `T10:00:00`, `T23:59:59`, `T10:00:00Z`. A date with an offset reaches the entity as a day with no hour (#180).

| # | Given | When | Then | Test |
|---|---|---|---|---|
| 1 | someone who turns 18 today | signs up with the birth date in each form | accepted, stored and answered as the day | (U) `On_the_18th_birthday_a_birth_date_is_accepted_in_each_form_and_kept_as_the_day`; (I) `On_the_18th_birthday_a_birth_date_sent_in_each_form_is_accepted_stored_and_answered_as_the_day` |
| 2 | someone who turns 18 tomorrow | the same | refused: 400 on `birthDate`, "Driver must be at least 18 years old", nothing stored | (I) `The_day_before_the_18th_birthday_a_birth_date_sent_in_each_form_is_refused_on_its_field`; (U) scenario 5 |
| 3 | someone who turned 18 yesterday | the same | accepted, stored and answered as the day | (I) `The_day_after_the_18th_birthday_a_birth_date_sent_in_each_form_is_accepted_and_stored_as_the_day`; (U) scenario 5 |
| 4 | someone born one day past 100 years ago, 100 years ago, one day inside | signs up in each form | refused ("Birth date cannot be more than 100 years ago"), accepted, accepted | (U) scenario 5 |
| 5 | the days of 2 to 4, the same limits when today is 29 February, and the 18th birthday of someone born on 29 February (refused on 28 February 2026, accepted on 1 March) | the request and the entity are both asked | the same verdict | (U) `The_request_and_the_entity_give_the_same_verdict_on_a_birth_date` |

**The limit of 100 years** had no such difference: both refuse a date before the midnight of the day of the limit, and an hour never moves a date across a midnight. No code changed for it; scenarios 4 and 5 hold it, and were seen failing with the limit moved on purpose (`evidence/02-deliberate-breaks.txt`).

## Answers

| Sent, on a date that is accepted | Before | After |
|---|---|---|
| No hour, an hour without offset, an offset | `...T00:00:00` | the same |
| Ending in `Z` | the answer of the sign-up had `...T00:00:00Z`, and reading the driver had `...T00:00:00` | `...T00:00:00` in both |
| An hour on the 18th birthday (no offset, or `Z` other than midnight) | 409 | 201 |

Refusals do not change: under 18 and over 100 are answered by the validator, as before.

## Other dates of the domain

Searched: every `DateTime` of `Domain`.

| Where | Compared with its hour? |
|---|---|
| `Driver.SetBirthDate` | Yes: this issue |
| `Motorcycle.SetYear` | No: compares years |
| `Rental` (start, return) | No: the start comes from `createdOn.Date`, and the return is compared by `returnDate.Date` |
| `RentalPeriod` constructor | Compares before removing the hour, but its only caller passes days |
| `BaseEntity`, events, outbox | Instants, not days; no rule compares them |

**Found and not changed.** `Rental.ProcessReturn` keeps `ReturnDate = returnDate` with the hour sent. No rule compares it and the column is a `date`, but the answer of the return differs from the next read: sent `2030-06-18T10:00:00`, the return answered `2030-06-18T10:00:00` and reading the rental answered `2030-06-18T00:00:00` (temporary integration test, removed). Left for the owner to decide.

## Stored data

The column is `date`, before and after (`evidence/after-schema.sql`): no stored row can hold an hour, so there is nothing to clean. No migration (`evidence/04-pending-model.txt`).

## Verification

| What | Command | Evidence |
|---|---|---|
| The defect | the tests, before each change | `01-red.txt` |
| Where it came from | `git log -S`, `git blame`, the first commit built apart | `05-origin.txt` |
| The suite | `dotnet test MotorcycleRental/MotorcycleRental.sln` | `06-suite.txt` |
| Deliberate breaks | the code changed on purpose, one place at a time | `02-deliberate-breaks.txt` |
| No answer of a date with no hour changed | `run.sh` before and after | `03-characterization.txt` |
| No pending change of the model | `dotnet ef migrations has-pending-model-changes` | `04-pending-model.txt` |

At the public URL: after the deploy, by the orchestrator.
