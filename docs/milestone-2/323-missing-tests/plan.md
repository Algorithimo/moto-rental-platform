# Plan of #323: write the missing tests of what the API already does

Approach: tdd

The scenarios are not written here: they are the cases of the [functional test cases](../../functional-test-cases.md), and each test below names its case. The list was read again on 2026-12-30, after #29, #24 and #57: section 9 of that page, 34 cases, and the sentences of 405 and 415.

No production code, `web/`, `.github/`, `infra/` or `.claude/` changes. A test that shows a defect is not corrected here: the work on it stops and the defect is shown to the owner.

## Practice

**Tests of behaviour that exists, each proved by a deliberate break.** The usual cycle starts red because the code is missing. Here the code exists, so each test:

1. is written and starts green (a test that starts red has found a defect or is wrong: find out which before going on);
2. is run again with the rule changed on purpose, as the column "Break" says, and must fail **at the assertion this plan adds**, not at another one;
3. is run green again with the rule put back.

`evidence/02-deliberate-breaks.txt` has one entry for each: the change (file and lines), the test that failed, and the message. After the last one, `git diff` of `MotorcycleRental/src` must be empty, and that output is in the evidence too.

A break that turns no test red means the test proves nothing: the test is corrected, not the break. A test that asserts something already read by an older assertion of the same method fails there first; the new assertion then goes before it or the break is chosen narrower.

## Decisions of this plan

| # | Question | Chosen | Why, and what was left |
|---|---|---|---|
| D242 | How the page says that a .NET test and a script prove a case together (FT-009, FT-010) | A new state: ``automated, and checked by `<script>`, by hand`` | The existing "checked by" would hide the test, and "automated" would say that the pipeline proves all of it. Left: splitting each case in two, which moves the identifiers |
| D243 | Where the scripts live, and on which stack they run | In `evidence/` of this folder, run by hand on the disposable copy that `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh` makes | The copy already has its own project (`i27`), ports (plus 20000) and `.env`, refuses a port that is taken and compares what belongs to others at the end. It lacks one replacement, below. Left: a second copy script (a duplicate); a step of the pipeline (starts and stops a provider at each pull request, for a rule that does not change; and `.github/` is out of this issue) |
| | The order | The one of the issue | FT-070 and FT-104 share one helper and are the most serious |
| | Extend or write | Extended where a test already sends the request of the case | A rule of the issue |

D244, PA-122, PA-123 and RK-70 are not used unless a test shows a defect.

## Alternatives considered

- **Leave each case to the issue that next changes its flow.** Costs less now, and the flows nobody changes stay with no proof. The owner chose one issue for all on 2026-12-30 (PA-95).
- **Characterization (golden master).** Records whole answers and proves that nothing changed. It does not say which rule holds, and it would record a defect as right. Here the expected result is written in the cases.
- **A tool of mutation testing.** Makes the breaks by itself, over all the code. It is a new dependency and a long run against containers, for about 40 known breaks that are chosen by the case.
- **Unit tests in place of integration tests.** Faster, and what is missing is precisely what a unit test does not show: the status, the field, what is stored, what the list answers.

## Test plan (TDD)

All the tests are of integration (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests`): the API in memory, with PostgreSQL and the photo storage in containers. In the tables, "the refusal" is always read whole: status, sentence and shape. "Stores nothing" is asserted **before** the status, so that the break shows it.

### 1. The process that stops after saving (`IdempotencyTests`)

Support, in the same class: `WhenKeysAreRemoved` gains the text of the statement as a parameter, as `WhenARentalIsStored` has, so that a `Held` can stop the first host at `UPDATE "IdempotencyKeys"`. At that point the rental is committed and the answer is not kept. "The process that dies" is a host held there; the repetition goes to a second host; both share one `MovableClock`. The test `A_claim_whose_process_died_is_given_to_the_next_request_after_its_time`, which stops before saving, stays.

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-070 | New: `A_rental_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list` | While held: one rental stored. At 59 s: "still running", with `Retry-After`. At 60 s: 409 "Driver already has an active rental", not a replay. One rental; `/api/rentals/driver/{id}` has it alone, active. Then the held one is released: the same request replays the refusal of 60 s, because a late answer does not take its place | a) `IdempotencyStore.ClaimAsync`: `<=` becomes `<` (red at 60 s). b) `CompleteAsync`: without the condition on the id of the claim (red at the last replay). c) `RentalRepository.GetPageByDriverAsync`: only completed rentals (red at the list) |
| FT-104 | New: `A_return_saved_by_a_process_that_died_is_refused_after_its_time_and_is_in_the_list` | The same with a return of 18 June: at 60 s, 409 "Rental is not active"; one rental, completed, returned on 18 June, 210.00; the list shows it completed with 210.00 | a) as above. b) `Rental.ProcessReturn`: without the check of the status (at 60 s the return is applied again and answers 200). c) the list shows only active rentals |

### 2. The key in a return, and the end of the 24 hours of a refusal (`IdempotencyTests`)

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-092 | Extend `A_repeated_return_gets_the_first_refusal_even_after_the_rental_was_returned`, on a host with `MovableClock` | After the replay of today: 24 hours after the first request the same request runs again: 409 "Rental is not active", not a replay; the stored return is unchanged | `IdempotencyMiddleware.KeepAsync`: an answer of 400 or more is kept for 48 hours. `A_key_is_forgotten_24_hours_after_the_first_request` stays green, which shows what was missing |
| FT-093 | New: `A_return_that_failed_with_500_runs_again_with_the_same_key` | The save fails at `UPDATE "Rentals"` until the answer comes: 500, no key kept, rental active. Then the same request: 200, not a replay, completed once, 210.00 | `IdempotencyMiddleware.RunAsync`: without the release of the key when the operation throws |
| FT-095 | New theory (empty, tab inside, 256 characters), on the real web server: `A_return_with_a_malformed_key_is_refused_and_nothing_runs` | 400 with the sentence; rental active, no amount; no key | `[Idempotent]` removed from `RentalsController.ProcessReturn` |
| FT-102 | New: `While_the_first_return_runs_a_repeated_one_is_told_to_wait` | First return held at `UPDATE "Rentals"` in one host, repetition sent to another: 409 "still running", with `Retry-After`. After the release: 200, one return stored, and the repetition is a replay | The same mark removed: the repetition is applied and answers 200 (the first is held before its statement, so it locks nothing) |
| FT-103 | New: `A_key_of_a_return_used_with_another_date_is_refused_and_the_first_answer_is_kept` | 422 with the sentence, not a replay; the date and the amount stored are the first ones; the first request is still replayed | `IdempotencyMiddleware`: without the case that compares the hash of the body |
| FT-056 | New: `A_refusal_is_forgotten_24_hours_after_and_the_request_runs_again` | Driver of category B refused with a key; the category becomes A. One second before 24 hours: a replay, no rental. At 24 hours: 201, not a replay, one rental | As FT-092 |

### 3. Refusals asked only of the domain or of a validator, or not together

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-023 | New in `RequestMistakeTests`: `A_motorcycle_with_a_plate_and_a_year_not_accepted_is_told_both_and_not_stored`. Extend `A_motorcycle_and_a_rental_with_nothing_are_told_every_required_field_at_once` | Plate `ABC-1234` and year 2032: 400 with exactly the two fields, "Plate must be in format ABC1234 or ABC1D23" and "Year must be between 1900 and 2031". In both tests, no motorcycle and no event | The rule of the year removed from `CreateMotorcycleRequestValidator` (the domain then refuses it alone, with 409) |
| FT-032 | New in `RequestMistakeTests`: `A_sign_up_with_three_values_not_accepted_is_told_all_and_not_stored`. Extend `A_sign_up_with_nothing_…` | Birth on 2012-06-11, `11.111.111/1111-11`, licence number with a digit of another script: the three sentences of the case together, each in its field. In both, no driver | The rule of the company number removed from `CreateDriverRequestValidator` |
| FT-086 | New in `RentalFlowTests`: `The_simulation_of_a_returned_rental_is_refused` | 409 "Rental is not active"; the stored return is unchanged | The check of the status removed from `RentalService.SimulateReturnAsync` **and** from `Rental.SimulateReturn` (either alone still refuses) |
| FT-094 | New in `RentalFlowTests`: `A_return_repeated_with_no_key_is_refused_and_the_list_shows_the_rental_completed` | The same body twice: 200, then 409 "Rental is not active"; the list has the rental alone, completed, 210.00 | The check removed from `Rental.ProcessReturn`; for the list, only active rentals |
| FT-098 | New in `RentalFlowTests`: `A_second_return_on_another_day_is_refused_and_the_first_amount_stays` | Returned on 18 June; then, on a host of 20 June, returned with 20 June: 409; stored: 18 June and 210.00, not 310.00 | The check removed from `Rental.ProcessReturn` |

FT-047 left the list: #24 proved it.

### 4. A refusal stores nothing

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-043, FT-044 | Extend `RequestMistakeTests.A_photo_that_was_not_sent_is_told_by_its_field` and `A_form_that_cannot_be_read_is_told_what_to_send`: sent for a driver who is registered | The driver has no photo, and the storage has no file of that driver | A temporary line that stores a photo of the driver before the refusal is written: in the action of the photo, or, where the refusal comes before the action, in `ErrorAnswer.From(ActionContext)` |
| FT-046 | Extend `ErrorStatusTests.A_photo_of_an_unknown_driver_still_answers_404` | The names in the whole storage are the same as before the request | `DriverService.UpdateCNHImageAsync`: the upload before the check of the driver |
| FT-060 | Extend `RequestMistakeTests.A_motorcycle_and_a_rental_with_nothing_…`, with a driver who has a photo and a free motorcycle stored (without them nothing could be stored in any case) | No rental | A temporary line that stores a rental before the refusal is written |

Honest limit: in FT-043, FT-044 and FT-060 the request is refused before any code that writes, so the break is a line added and not a rule removed. The evidence says so.

### 5. Cases that no test sends

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-014 | Extend the test of `ListPagesTests` that begins `The_filter_by_plate_works_` | With two stored, a plate that none has: empty list, total 0 | `GetPageByPlateAsync`: a filter that finds nothing is ignored |
| FT-021 | New in `MotorcycleRegistrationTests`: `Two_motorcycles_may_have_the_same_identifier` | 201 twice, two ids, two stored, two events waiting | `MotorcycleService.CreateAsync`: refuses an identifier that exists |

### 6. Fields and rows that no test reads

The break of a field is, in the mapping (`Application/Mappings`), a constant in the place of the field that the row names. One run for each field, not one for all.

| Case | Test | Asserts | Break |
|---|---|---|---|
| FT-012 | New in `ListPagesTests`: `The_motorcycles_come_by_plate_and_a_rented_one_is_among_them` | Five stored out of order, one rented: the five, by plate, total 5 | `GetPageByPlateAsync`: leaves out the rented ones; and, apart, without the order |
| FT-016 | Extend `MotorcyclePlateTests.A_plate_is_changed_in_any_case_and_with_spaces` | Read by id after the change: identifier, year, model, new plate | Model, in the mapping |
| FT-019 | Extend the test of `MotorcycleRegistrationTests` that begins `A_registered_motorcycle_is_stored_` | The model in the answer, in the reading and in the row | Model, in the mapping; and in the constructor of `Motorcycle`, for the row |
| FT-029 | Extend `DriverSignUpTests.A_driver_who_signs_up_is_stored_and_can_be_read_back` | The name in the answer, in the reading and in the row | Name, in the mapping; and in `Driver.SetName`, for the row |
| FT-037 | Extend `DriverIdentityTests.A_driver_finds_their_registration_with_the_sign_in_alone`, with a photo sent | The name, and the address of the photo, by the sign-in and by the id | Name. The address by id is already read by `LicencePhotoUploadTests.The_registration_says_whether_the_photo_was_received`: only its row on the page changes |
| FT-038 | Extend the same test | The answer by the identifier equals the one by the id, whole | `DriverService.GetByIdentifierAsync` answers another name |
| FT-041 | Extend the test of `LicencePhotoUploadTests` that begins `A_photo_of_each_format_` | In the answer: id, name, both numbers, category (not `updatedAt`, which changes) | Name, in the mapping |
| FT-049 | New in `ListPagesTests`: `The_available_motorcycles_come_by_model_and_then_by_plate` | Models A and B stored out of order, two rented: only the free ones, by model and then plate, with the total. `NewMotorcycle` gains a model | `GetPageAvailableAsync`: without the order by model |
| FT-054 | Extend `RentalFlowTests.A_rental_of_7_days_starts_tomorrow_costs_210_and_is_stored_as_active` | The motorcycle, the plan `Days7` and 30.00 a day, in the answer and in the row | Each of the three, in the mapping |
| FT-073, active | Extend the same test | Read by id: active, 11 to 18 June, no return date and no final amount | The expected end, in the mapping |
| FT-073, returned | Extend `RentalFlowTests.A_return_2_days_late_charges_310_and_completes_the_rental` | Read by id: completed, returned on 20 June, 100.00 for the extra days, 310.00 | The additional amount, in the mapping |
| FT-058 | Extend `IdempotencyTests.Without_a_key_nothing_is_stored_and_a_repeated_rental_is_refused_as_today` | The list of the driver has that rental, alone | The list shows only completed rentals |
| FT-072 | New in `ListPagesTests`: `The_rentals_of_a_driver_come_newest_first_with_the_status_of_each` | Two returned and one active: three, newest first, total 3, each with its status | The status, in the mapping; and the list shows only completed rentals |

FT-072 stays "partly automated": the model and the plate in each rental are planned (#36).

### 7. The sentences of 405 and 415

| Test | Asserts | Break |
|---|---|---|
| Extend the test of `EveryEndpointTests` that begins `A_method_that_no_endpoint_accepts_` | 405, "This address does not accept this method", in the shape of a refusal | The sentence changed in `ErrorAnswer.From(int)` |
| Extend `RequestMistakeTests.A_body_of_another_type_is_answered_415` | 415, "This type of content is not accepted: send application/json, or multipart/form-data for a file" | The same, for 415 |

### Failures of what the plan leans on

The claim of the key, with the answer to the client and what is stored. No status is new.

| Failure | The client gets | Stored | Test |
|---|---|---|---|
| The first request waits and does not end, not saved yet | 409 "still running" until 59 s; at 60 s the operation runs: 201 | One rental | Exists: `A_claim_whose_process_died_…` |
| It saved, and its answer was never kept | 409 "still running" until 59 s; at 60 s 409 with the rule: "Driver already has an active rental" or "Rental is not active" | One rental, or one return; the list shows it | FT-070, FT-104 |
| It ends after another took its key | Its own answer; the repetition replays the one kept at 60 s | The same as above | The last step of FT-070 and FT-104 |
| It fails half way | 500; the same key then runs: 200 | Nothing by the first, one return by the second; no key is left by the first | FT-093 (the rental exists: `A_failure_is_not_stored_…`) |
| It is repeated after it ended | The first answer, with `Idempotency-Replayed: true` | One effect | Exist: `A_repeated_rental_…`, `A_repeated_return_…` |
| Another request needs the key while it is held | 409 "still running", with `Retry-After: 1` | One return | FT-102 |
| Two returns with no key need the same rental | 409 "Rental is not active" for the second | The first return | FT-094, FT-098; together, `ConcurrencyTests` exists |
| The answer cannot be kept | The answer of the operation, as if it had been kept; a repetition is then the second row of this table | The operation | Exists: `IdempotencyMiddlewareTests.An_answer_that_cannot_be_stored_is_still_given` (unit), and FT-070 for what comes after |

In the tests, a hold that is never released ends by itself: `Held` waits 30 seconds to be reached and 60 to be released, and then throws, so a mistake is a red test and not a suite that stops. Each hold is released in a `finally`, so that a failed assertion does not wait for it.

### 8. The sign-in, asked in part: scripts

`evidence/sign-in.sh <folder of the copy> <case>` prepares each case and calls `evidence/sign-in.mjs`, which sends the requests and judges. Cost: none, all local.

Preparation: `local-copy.sh make <commit>` and `docker compose up -d --build --wait` in the copy. `local-copy.sh` gains **one replacement**, `Authentication__Issuer` from port 8180 to 28180: it rewrites `KC_HOSTNAME` and not the issuer the API believes, so the API of the copy refuses every token of its provider. It is seen first: a good token answered 401 before the line, 201 after.

| Case | Steps | Passes only when |
|---|---|---|
| `wrong-password` (FT-006) | Opens the login page of the provider as the front end does (PKCE, as `sign-up.mjs` of #27), types a wrong password; then the right one | Wrong: the page is still the one of the sign-in, with its message, no code comes back and so there is no token. Right: a code and a token |
| `role-taken` (FT-009) | The administrator signs in; the role is taken away by the administration API of the provider; M1 is registered with the token in hand; the token is renewed; M2 is registered with the new one | M1: 201 and in the list. New token without `admin`; M2: 403, and not in the list (read with M1, by a token taken after the role was given back) |
| `provider-stopped` (FT-010) | A person signs in; the provider is stopped; a sign-in and a renewal are tried; the API is restarted, so it has no key, and receives the token of before to register a motorcycle; the provider starts again | Sign-in and renewal: no token. The API: 500 within 15 seconds. After the provider is back: sign-in, renewal and API work, and the motorcycle is not in the list |

Rules of the scripts:

- Exit code 1, with a line that says what was expected and what came, on any other result; also when a step of the preparation fails.
- Every request has a limit of 20 seconds. A provider that accepts the connection and never answers ends the case with an error, except where the case expects no answer (`provider-stopped`), and there the provider must first be seen stopped by `docker compose ps`.
- A trap leaves the state as found on success, failure or interruption: the role is given back and the provider started. If that fails too, the script says so and exits with 1; `local-copy.sh remove` erases the copy in any case. A second run starts by checking that the test administrator has the role.
- The passwords come from the `.env` of the copy by the environment of the process, never in the arguments of a command. No password, token, code or cookie is printed.
- The folder of the copy is printed as `<copy>`: the evidence has no path of the machine.
- At the end `local-copy.sh remove` shows that nothing of `i27` is left and that what belongs to others is the same. If the ports or the project are taken, it stops with an error and removes nothing.

Each script is seen ending with an error, with its exit code in the evidence: the right password given as the wrong one; the role not taken away; the provider not stopped.

FT-009 and FT-010 keep their .NET tests, `TokenTests.A_role_taken_away_is_worth_until_the_next_token` and `ProviderFailureTests.With_no_key_the_answer_is_500_until_the_provider_is_back_with_no_restart`.

## The page and its check

1. `docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs`: the state of D242 enters `STATES`; such a case needs a row in the table of the tests, its script has to exist, it cannot be used while its flow is open in an issue, and it has its own count. Seen refusing, on broken copies of the page: a script that does not exist; the row of the test removed; a wrong count. Beside it, `deliberate-breaks.mjs` still expects states that #29 changed, so it probably no longer runs clean: run it, correct what it expects, and add these three breaks.
2. `docs/functional-test-cases.md`: the state of each case; section 9 with an empty list of missing tests, said as such, and FT-072 in the line of what waits for a planned part, naming #36; the note on 405 and 415; the table of the tests; the counts; the version.
3. Counts expected:

| State | Today | After |
|---|---|---|
| automated | 63 | 93 |
| automated, and checked by a script | 0 | 2 (FT-009, FT-010) |
| checked by a script | 1 | 2 (FT-002, FT-006) |
| partly automated | 37 | 6 (FT-004, FT-028, FT-052, FT-072, FT-089, FT-090) |
| partly checked by a script | 2 | 1 (FT-001) |
| no test | 1 | 0 |
| planned | 15 | 15 |

The sum is 119 in both. FT-090 is of the pull request of #303, not of this one. If that one reaches `main` first, its row and the counts are taken from there and this table is counted again.

4. Records: `docs/roadmap.html`, `docs/roadmap.md`, the [progress page](../roadmap-andamento.md), the counts of tests in `CLAUDE.md`, D242 and D243 in `docs/milestones.md`, `result.md`. The testing guide gains a line only if something there cost time.

#32 changes some of these pages at the same moment. Before the merge: update from `main`, solve the pages by hand, and run every check again.

## Order of the work and verification

One commit for each group, always green: 1 to 7, then the scripts, then the page and its check. The last check is the whole one, with the output in `evidence/`:

| Criterion of the issue | Command or place | Expected |
|---|---|---|
| Tests | `dotnet test MotorcycleRental/MotorcycleRental.sln` | All pass |
| Each test seen failing | `evidence/02-deliberate-breaks.txt` | One entry for each row above; `git diff --stat main -- MotorcycleRental/src` empty |
| Scripts | `evidence/sign-in.sh`, three cases right and three wrong | Exit code 0 three times, 1 three times |
| Page | `node docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs` | 0 differences |
| Artifacts | `node docs/tools/check-artifacts.mjs` | 0 problems |
| Other pages | `check-references.mjs`, `check-roadmap.mjs`, `check-ui-cases.mjs`, `check-plan.mjs` | 0 problems |
| No path of the machine, no secret | search of `evidence/` for `Users` and for `eyJ` | Nothing |

No request can show a change on the local stack, because no behaviour changes: `result.md` says so. The scripts do run on a copy of the stack.

## Leftovers of #29

- **`CrossDriverTests` checks only the id that comes in the address: not included.** No case of the page lacks it, and an id sent in the body is already ignored and tested (`DriverIdentityTests.A_driver_id_that_is_sent_is_ignored`, `An_identifier_that_is_sent_is_ignored`).
- **The document of the API does not say that the key counts for one person: not included.** The text is in `IdempotencyDocumentation.cs`, production code, and changes what a client reads. It fits the next issue that touches the document.

## Not confirmed

Stated here without having been read in the code or run. The first run of the test or script concerned settles each.

1. That `ExecuteUpdateAsync` in `CompleteAsync` runs as a non-query whose text contains `UPDATE "IdempotencyKeys"`. If it differs, the interceptor changes and the test does not.
2. That the save of a return goes through the interceptor of readers with a text that contains `UPDATE "Rentals"`, as the one of a driver does with `UPDATE "Drivers"`.
3. The words and the form of the login page of Keycloak 26 after a wrong password.
4. That the administration API of Keycloak takes a role of the realm from a person, and that the next renewal gives a token without it.
5. That `docker compose restart api` leaves the API with no key of the provider in memory, and that the port of a stopped provider refuses the connection on this machine.
6. That `deliberate-breaks.mjs` of #86 no longer runs clean: concluded by reading it.
