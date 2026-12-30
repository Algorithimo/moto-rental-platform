# Result of #57: the licence photo is required to rent

2026-12-30. The plan is in [plan.md](plan.md); the decisions D239 to D241 are in [milestones](../../milestones.md).

## What was done

- `Driver.EnsureCanRent()` refuses a driver with no photo, after the category and the active rental: 409, "The photo of your driving licence was not received. Send it before renting". `RentalService` and `Rental.Create` already called it, so nothing else changed in the flow: no trip to the database, column or migration.
- Every answer that carries a driver has `cnhImageReceived`.
- Tests that rent send a photo first (`SignUpWithPhotoAsync`), as do `perf/response-time.js`, the `measure.mjs` of #192, the scenario of the characterization and the guide of the API.
- The pages that called the rule planned were brought up to date, the drawing of the rental included.
- The count of requirements by state was already wrong on `main` (27 met and 7 planned in the rows, 26 and 8 in the text); it now says what the rows say.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| A driver with no photo cannot start a rental and receives a clear message | `RentalFlowTests.A_driver_with_no_photo_is_refused_and_rents_after_sending_it`, `ConcurrencyTests.Requests_together_with_no_photo_are_all_refused`; [local stack](evidence/03-local-stack.txt), step 2 |
| A driver with a photo can rent as before | The same first test, second half, and `RentalFlowTests.A_rental_of_7_days_starts_tomorrow_costs_210_and_is_stored_as_active`; [local stack](evidence/03-local-stack.txt), steps 3 and 4 |
| Verified on the local Compose stack | [evidence/03-local-stack.txt](evidence/03-local-stack.txt), made by [stack-check.sh](evidence/stack-check.sh) |
| FT-039 | `LicencePhotoUploadTests.The_registration_says_whether_the_photo_was_received` |
| FT-067 | `RentalFlowTests.A_driver_with_no_photo_is_refused_and_rents_after_sending_it` and the rows of section 8 of the [functional test cases](../../functional-test-cases.md) |

Tests: 752 unit and 755 integration before, 754 and 764 after ([01-tests.txt](evidence/01-tests.txt)). The deliberate breaks are in [02-deliberate-breaks.txt](evidence/02-deliberate-breaks.txt), the run of the guide in [04-guide-run.txt](evidence/04-guide-run.txt), the scripts of time in [05-scripts.txt](evidence/05-scripts.txt).

The rule was confirmed by the owner on 2026-12-29 and is recorded in a comment on the issue.

## What differs from the plan

- **The characterization (`docs/issues/004-dotnet10/run.sh`) was not run**: it erases the development database and uses fixed ports. The scenario was changed and not run either: it asks tokens of the test issuer, and the local copy trusts only Keycloak. Expected differences: `cnhImageReceived` in the answers with a driver, and the new step "rental: driver with no photo" with 409.
- **The local check ran in a copy `i57`**, not `i27`: ports of the `i27` copy were held by another stack of this machine, which was left as it was. The script of #27 also leaves `Authentication__Issuer` at port 8180, so the copy made for this check rewrites it. The script of #27 was not changed.
- Scenarios 16 and 17 lose the answer of the save of the photo with `SaveOfAPhotoDrops(afterTheSave: true)`, not with `FirstCommitAnswerIsLost`: the save of a photo has no transaction to commit.
- The k6 script ran with 3 iterations, to show that it still works with the photo; it is not a new measurement. The p95 of `measure.mjs` holds one first request of more than a second (10 requests).
- One break of `deliberate-breaks.mjs` of #89 looked for "planned (#57)"; it now uses #68. The breaks of #86 to #89 that miss their name miss it the same way on `main` at 9ad4527; they were not treated here.

## What was learned about the practice

The scenarios about order (category, active rental, photo, motorcycle) asked for a test with several rules broken at once; without it the check could be put anywhere and the suite would stay green. A break that fails for another reason proves nothing: the first `FOR UPDATE` break failed because of a missing column, and only the second one showed the wait.
