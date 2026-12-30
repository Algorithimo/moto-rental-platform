# Result of #323: the missing tests of what the API already does

## What was done

The 34 cases of the list, and the sentences of 405 and 415, have their test. No line of `MotorcycleRental/src` changed, and no test showed a defect of the API.

- **Tests**: 16 new methods (18 rows) and 17 extended ones, all of integration. Their names, each with its case, are in section 8 of the [functional test cases](../../functional-test-cases.md).
- **Scripts**: [sign-in.mjs](evidence/sign-in.mjs) checks at the identity provider a wrong password (FT-006), a role taken away (FT-009) and the provider stopped (FT-010).
- **Page**: a new state, "automated, and checked by" a script (D242), kept by `check-test-cases.mjs`; the list of missing tests is empty.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| FT-070 and FT-104 with the process stopped after saving: told to wait until 59 s, refused at 60 s, stored once and in the list of the driver | Met | `IdempotencyTests.A_rental_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list` and the one of the return |
| What was missing in every case of "What to do" is proved, except what the issue leaves out | Met | The table of section 8 of the page; FT-072 stays partly automated for the model and the plate, which are of #36 |
| A test asks for the sentence of 405, and one for the one of 415 | Met | `EveryEndpointTests.A_method_that_no_endpoint_accepts_is_answered_405_in_the_shape`, `RequestMistakeTests.A_body_of_another_type_is_answered_415` |
| Each new or extended test was seen failing, and the evidence says which change made which fail | Met | [02-deliberate-breaks.txt](evidence/02-deliberate-breaks.txt): 62 breaks, each red at the new assertion |
| The scripts of FT-006, FT-009 and FT-010 end with an error on another result | Met | [04-sign-in.txt](evidence/04-sign-in.txt): three cases that end with 0, and the same three, each with its step left out, that end with 1 |
| The states, the list of missing tests, the note on 405 and 415, the table of the tests and the counts agree with the tests | Met | [03-checkers.txt](evidence/03-checkers.txt), and each test of the plan compared with its row; the review found two rows with a case missing, corrected |
| The checks of the functional test cases and of the artifacts end with no difference | Met | [03-checkers.txt](evidence/03-checkers.txt) |
| No behaviour of the API changed | Met | `git diff` of `MotorcycleRental/src` against `main` is empty; no test showed a defect |
| The whole suite is green | Met | [01-tests.txt](evidence/01-tests.txt): 754 unit and 764 integration before, 754 and 782 after |

No request can show a change on the local stack, because no behaviour changed.

## What changed from the plan

- FT-032 uses the licence number of the case, with a digit of another script, and not one of 10 digits.
- FT-102: with the mark `[Idempotent]` removed, the repetition is applied and answers 200. The plan expected it to wait: the first return is held before its statement, so it locks nothing.
- FT-043: the line that stores a photo goes in the action. In `ErrorAnswer.From(ActionContext)` it turned nothing red, because this refusal does not go through there.
- In FT-043, FT-044 and FT-060 the break is a line added and not a rule removed: no code that writes runs before those refusals.
- FT-073: the fields of the reading are broken in `RentalService.GetByIdAsync` and not in the mapping, where an older assertion about another answer fails first. FT-037 and FT-041 have a break for each field, and not only for the name; the one of the id of FT-041 is in the answer of the service, because in the mapping it breaks the sign-up that comes before.
- The scripts are one file and not two: `sign-in.mjs` also prepares and restores, so `sign-in.sh` had nothing left to do. The passwords come from the environment (`node --env-file`).
- FT-090 came to `main` as `automated` with #303, and FT-001, FT-003 and FT-004 with #32, so the counts are 97 automated, 4 partly automated, 14 planned and none partly checked by a script.
- Of what the plan did not confirm, the statements of the key and of the return go through the interceptor as it says.

## Also in this pull request: four corrections of the pages of #303

Asked by its reviewer; each was read against the code before.

1. RK-32 and D245 said that the days after the declared date are not charged. The ones left of the plan pay the penalty, in the plans of 7 and 15 days; only the ones after the expected end pay nothing.
2. The summary of the question to the owner marks the amount of R$ 66 as added later.
3. The result of #303 said that the prototype has the answer: it only lost its note of "not decided".
4. The [pages guide](../../guide/pages.md) says that the checkers read "decided in #n" in a note of version too.

## What was learned about the practice

- A break has to be as narrow as the assertion: one constant in a mapping used by several answers stops an older assertion first, and proves nothing about the new one.
- "Stores nothing" is asserted before the status. After it, the break of the status hides whether something was stored.
- `deliberate-breaks.mjs` of #86 had seven breaks that no longer named anything, because the cases they changed were built since. They now use cases that wait for #68, #320 and #69, and will need another when those are done. The one that used #32 went stale before this pull request entered, and was changed.
