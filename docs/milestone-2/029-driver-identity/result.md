# Result of #29: bind the driver identity to the token

2026-12-30. A driver is the person who signed in. They register once, rent for themself, and see and change only what is theirs; what belongs to another driver answers as an id that does not exist. The administrator reads any driver and any rental, and changes none.

## Acceptance criteria

| Criterion | State | Evidence |
|---|---|---|
| Tests prove that the access to the record of another driver answers 404, the same answer of an id that does not exist | Met | `CrossDriverTests.What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist`: one row for each of the seven addresses that take an id, comparing the whole answer but the id of the request. `An_attempt_on_another_driver_changes_nothing` reads the photo, the folder and the rental after it. An address to come with no row turns `Every_address_a_driver_calls_with_an_id_has_a_row` red ([breaks](evidence/02-deliberate-breaks.txt)). The same addresses by `curl`, with a token of Keycloak: [03](evidence/03-local-stack.txt) |
| Creating a rental uses the driver of the token | Met | `DriverIdentityTests.A_rental_is_of_who_signed_in`, and `A_driver_id_that_is_sent_is_ignored` with the id of another driver and with a text that is not an id |
| The key of repetition (`Idempotency-Key`) counts for one person (TM-06, D211; not a criterion written in the issue) | Met | `IdempotencyTests.A_key_gives_the_answer_of_another_person_to_nobody`; an answer kept before this issue, `IdempotencyTests.An_answer_kept_with_no_person_is_not_replayed_and_the_rule_refuses_the_repetition` |
| The functional cases of the note of 2026-12-30: FT-029, FT-036, FT-037, FT-071, FT-077 | Met in part: FT-029 and FT-037 lack what is left to #323 | The next section |

## The functional cases that waited for this issue

What each one asked of #29, and the test that proves it. The rest of FT-029 and FT-037 is of #323.

- **FT-029**, the driver is the person who signed in and the platform makes the identifier: `DriverIdentityTests.A_sign_up_stores_who_signed_in_and_answers_a_code_made_by_the_platform`. Left to #323: that the name is read in the answer and in the driver stored.
- **FT-036**, a second sign-up of one person: `DriverIdentityTests.A_person_who_is_a_driver_is_told_so_at_a_second_sign_up`; two at the same moment, `ConcurrencyTests.One_person_signed_up_many_times_at_the_same_moment_is_one_driver` and `ConcurrencyTests.A_sign_up_that_waits_for_another_of_the_same_person_answers_as_if_it_had_come_after`; the first one repeated after its answer was lost, `DriverIdentityTests.A_repeated_sign_up_is_told_the_person_is_a_driver_and_the_registration_can_be_read`.
- **FT-037**, how the registration is found: `DriverIdentityTests.A_driver_finds_their_registration_with_the_sign_in_alone`, which also compares it with the answer by id. Left to #323: that the name and where the photo is stored are read in those answers.
- **FT-071**, a person who is not a driver rents: `DriverIdentityTests.Who_is_not_a_driver_is_told_to_register_before_renting`, with a motorcycle that exists and with one that does not.
- **FT-077**, the rentals of another driver: `CrossDriverTests.What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist`, the row of `/api/rentals/driver/{driverId}`.

On the way, three cases that #323 lists are now proved whole and left the list of missing tests of the page: FT-061 (its flow changed: a `driverId` that is sent is ignored), FT-074 (the unknown id is no longer an empty list; an empty list is in `CrossDriverTests.A_driver_reaches_everything_that_is_theirs`) and FT-097 (that a refused return stores nothing). FT-046 is proved in one part more: that no file is written is read for the record of another, and not yet for an unknown id.

## Verification

| What | Result | Evidence |
|---|---|---|
| The whole suite | Green: 616 unit and 657 integration (606 and 616 before) | [01](evidence/01-suite.txt) |
| Each rule broken on purpose | Red each time, and put back | [02](evidence/02-deliberate-breaks.txt) |
| A copy of the stack with its own project and ports, updated from `main` to the branch with its data | The migration ran over a table with rows; the driver of before belongs to nobody; the way out of PA-103 gave them their person; every address answers for another as for an unknown id; the document of the API has the new endpoint and neither old field. Nothing of the copy is left | [03](evidence/03-local-stack.txt), [script](evidence/stack-check.sh), [Swagger](evidence/06-swagger.png) |
| The guide of the API, request by request | 53 requests, 0 differences | [04](evidence/04-guide-run.txt) |
| The scripts of the measurements | Run in small | [05](evidence/05-scripts.txt) |
| The checkers of the pages | 0 problems and 0 differences by themselves; against GitHub, only that #29 is still open there, until the merge | [07](evidence/07-pages.txt) |

### Not run

- **The characterization of #4 (`docs/issues/004-dotnet10/run.sh`) still has to be run.** The plan asked for a run on `main` and one on the branch, with the difference read line by line. It was not run on either, by order: it uses fixed ports and a lock that does not open in this kind of session. `scenario.mjs` was changed (a person for each sign-up, neither old field, three new steps) and only its syntax was checked. It had not been run since #28 either. Until somebody runs it, it is not a reference.
- The smoke test of the image: it needs the development stack stopped, and that stack is not of this work. The pipeline runs it on the pull request.
- `docs/milestone-1/162-migration-identity/local-transition-test.sh`: only its number of migrations changed, from 9 to 10, and it was not run in the work. The reviewer of #29 reports that it passed in the review; its output is not in the folder.
- The published environment, which is off.

## What differs from the plan

- **The numbers of the decisions.** #66 reached `main` first and took D208 to D210 and PA-104, so ours are D207, D211 to D214, PA-103 and PA-106. No commit message names one.
- **The first commits.** Steps 1 to 3 became: who asks (`Caller`), the driver tied with its migration, and the identifier that leaves the sign-up, because the driver cannot change without the service that makes it.
- **The order of two removals.** `One_identifier_signed_up_many_times...` and `ErrorStatusTests.A_second_driver_with_the_same_identifier...` left with the identifier, before step 13, because nothing could reach what they asked.
- **The list of rentals of a driver costs three trips to the database, and not two.** The plan says that it gains one; the test that counts them (`ListPagesTests.Each_list_makes_these_trips...`) was not in its list and changed too. The creation of a rental stays at two.
- **`Rental.Create` keeps the driver in the rental.** The check of the owner reads `rental.Driver`, which a rental just built did not have: only one read from the database had it.
- **Two tests more:** a person with the longest id a provider may give signs up (`TokenTests`), and a driver who signs up is somebody (`DriverTests`).
- **`RequestMistakeTests`:** the rows about the identifier became rows about the name, so what they prove of the reading of a body stays.
- **The red of each row of step 7** is the one seen before the code existed, all seven at once, and not one removal for each endpoint. "Everybody owns every driver" was then broken on purpose, and the seven were red again.
- **`perf/README.md`:** the measurement on a machine needs the test issuer now, because each iteration signs up another person. The Compose stack, with one test driver, is not enough.
- **Line references.** 30 references of three pages, and five second numbers beside them, moved with the code. The new line of each was found by the text it pointed to.

## What was "not confirmed" and was seen

1. Two sign-ups of one person with equal documents: PostgreSQL named the index of the licence number, so the refused one would have read "CNH already exists". With the question after the refusal it reads "You are already registered as a driver".
2. What the database does with a waiting insert when the time limit ends and the cancel does not reach it was **not** seen.

## For the owner

- PA-103: what to do with the drivers that have no person. Recommended: leave them, with the command of the [testing guide](../../guide/testing.md).
- PA-106: nothing shows that a document belongs to who sends it. Recommended: accept it while the people are invented. TM-02 stays open until the answer.

## What was learned about the practice

- **People before the rule.** Most tests signed up two drivers with one client. Giving each driver a person first, on the code of `main` and with the suite green, left each later red about the rule alone.
- **Comparing two answers proves more than asking for a status.** The test asks for the answer of an unknown id and for the one of another driver, and compares them whole. A word that differed would tell that the record exists, and a test of the status alone would pass.
- **A table compared with the endpoints that exist** (the matrix of #28 again) is what keeps the rule for an endpoint that nobody has written yet.
