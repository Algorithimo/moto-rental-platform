# Plan of #57: require the licence photo before a driver can rent

Approach: bdd+tdd

The issue is the specification. It asks for the rule to be confirmed before the code: **the owner confirmed it on 2026-12-29, in the conversation of the project** (question "licence photo required to rent: I recommend yes", answer "yes"). So BR-18 and FR-20 stand as written, and this plan only decides how.

## Practice

Behaviour scenarios first, each one a test named after it, then one test at a time: red, green, refactor. Behaviour that already works and must not change (a rental with a photo, an active rental with none) starts green and is seen failing by a deliberate break.

The rule changes in one place, `Driver.EnsureCanRent()`, which `RentalService.CreateAsync` and `Rental.Create` already call. No new class, setting, column, migration, lock or trip to the database.

## Decisions of this plan

Taken under the standing instruction, to be recorded in `docs/milestones.md`. The numbers are the ones reserved; PA-120, PA-121 and RK-69 are not used.

| # | Decision | Why |
|---|---|---|
| D239 | **409**, with the `detail` **"The photo of your driving licence was not received. Send it before renting"** (code `DRIVER_HAS_NO_PHOTO`, for the domain only). Order: fields (400), not registered, category, active rental, **photo**, motorcycle not found (404), motorcycle not available | Every rule of the driver is already a 409 by `BusinessRuleException` and `ExpectedRefusal.Rule` (ADR 0007). The sentence says what happened and what to do. What the driver cannot solve comes first: category B is never told to send a photo in vain, and who has an active rental is told that. Everything about the driver stays before the motorcycle, as today |
| D240 | The answer of a driver gains `cnhImageReceived` (boolean, always present), after `cnhImageUrl`. It is true when the database has the name of a photo. It is in every answer that carries a driver: sign-up, `GET /api/drivers/me`, by id, by identifier, and the sending of the photo. Not in a rental or a list | FT-039 asks for a field that says it was not received. The storage is not asked: no trip more, and a rental does not depend on the storage |
| D241 | The rule is asked only when a rental is **created**. Who has an active rental and no photo reads, simulates and returns it, and needs the photo for the next one. A driver stored before gets no exemption and no migration | Refusing a return would keep a motorcycle from coming back. The migration of #24 left old drivers with no photo; the way out, sending it, exists |

## Alternatives considered

| Alternative | Why not |
|---|---|
| 422 or 400 | 422 here means a key reused with another body, and 400 a mistake in a field. The request is right; the state of the driver refuses it |
| 403 | It is the answer to a role that may not call the endpoint |
| Photo told first, before category and active rental | Sends a driver of category B to do a useless step |
| Check in `RentalService` | `Rental.Create` could still build a rental that breaks BR-18 (#164) |
| Put the photo inside `CanRent()` | It is the rule of the category, with its own sentence and test |
| Ask the storage whether the file is there | A trip more in the endpoint of #192, and no rental while the storage is down |
| A lock or a constraint of the database | Nothing takes a photo away: `UpdateCNHImage` refuses an empty name and no endpoint removes it. So a check that passed cannot become false before the save, and ADR 0006 does not ask for a guard |
| Not keeping this refusal under the `Idempotency-Key` | Changes ADR 0009 for one rule. A corrected refusal already asks for a new key (SUC-12 A2) |
| Let `cnhImageUrl` being null say it | The issue and FT-039 ask for a field |

## Behaviour (BDD)

Ana has category A, Bruno has category B, both signed in as drivers. M1 is a free motorcycle. "Nothing is stored" means no row in `Rentals`.

### Creation of a rental

1. **A driver with no photo cannot rent.** Given Ana registered with no photo and M1 free, when she rents M1, then 409 with the sentence of D239, as problem details; nothing is stored, and M1 is still in the list of the available ones.
2. **With the photo the driver rents as before.** Given Ana refused as in 1, when she sends the photo and rents M1 again, then 201 with the same body and address as before this issue; one rental is stored.
3. **A refused photo does not count.** Given Ana sent a file that is not an image and got 400, when she rents, then the refusal of 1; nothing is stored.
4. **The category is told before the photo.** Given Bruno with no photo, when he rents, then 409 "Driver cannot rent. Only drivers with CNH type A or AB are allowed"; nothing is stored.
5. **The active rental is told before the photo.** Given Ana with an active rental and no photo, when she rents another, then 409 "Driver already has an active rental"; one rental stays.
6. **The photo is told before the motorcycle.** Given Ana with no photo, when she rents an id that nobody has, and then a rented motorcycle, then the refusal of 1 both times. With the photo: 404 "Motorcycle not found" and 409 "Motorcycle is not available", as today.
7. **Who is not registered, and a request with mistakes, are answered as today.** 409 "Register as a driver before renting", and 400 by field, before the photo is looked at.

### What the driver is told

8. **The registration says whether the photo was received.** Given Ana registered with no photo, then the sign-up, `/me`, by id and by identifier answer `cnhImageUrl` null and `cnhImageReceived` false. When she sends the photo, that answer and each reading say true, with the address. An administrator reads the same.
9. **The document of the API tells the rule.** The description of `POST /api/rentals` says that the photo is required and no longer that it is not; its 409 names it; the driver answer describes the field.

### Drivers and rentals from before

10. **An active rental with no photo is not held.** Given Ana with an active rental whose photo reference was cleared, as the migration of #24 did, when she reads, simulates and returns it, then 200 each time and the rental is completed. When she rents again, the refusal of 1, and no second rental is stored.

### Failures: the idempotency key

11. **Repeated after the photo, with the same key.** Given Ana refused with key K, when she sends the photo and repeats the request with K, then the same 409 with `Idempotency-Replayed: true`; nothing is stored. With a new key: 201, one rental.
12. **The answer of the refusal is lost.** Repeating with K gives the same refusal, replayed; with no key it is judged again. Nothing is stored in either.
13. **The first request with the key is still running, or its process stopped.** Answered as today, 409 "The first request with this Idempotency-Key is still running. Try again in a moment" with `Retry-After`; this issue changes nothing there, and `IdempotencyTests` keeps it.

### Failures: the photo and the rental at the same time

14. **The photo is being saved while the rental is asked.** Given the first photo of Ana written and not committed, when she rents, then 409 of the photo, without waiting: the answer it would have if it came first; nothing is stored. After the commit, a new request gives 201.
15. **The photo is being replaced while the rental is asked.** Given Ana with a photo and the replacement written and not committed, when she rents, then 201 while the other is still open; after the commit both are stored, the rental and the new photo. Should the database make the rental wait (see "Not confirmed"), the wait ends at three seconds with the 409 of today, "The motorcycle was changed or deleted by another request. Read it again and repeat the operation", and nothing stored: the test would then be red and this scenario is planned again.
16. **The save of the photo failed half way.** Given the storage took no file, so the sending was answered 500, then `cnhImageReceived` is false and a rental gets the refusal of 1. Nothing is stored.
17. **The photo was saved and its answer lost.** Given the sending answered 500 after the commit, then `cnhImageReceived` is true and the rental gets 201.
18. **The storage is down.** Given Ana with a photo and a storage that does not answer, when she rents, then 201 and the storage is not called.
19. **Many at once with no photo.** Given 12 requests of Ana together with no photo, then 12 times the refusal of 1; nothing is stored.

| Acceptance criterion | Scenarios |
|---|---|
| A driver with no photo cannot start a rental and gets a clear message | 1, 3 to 6, 10, 14, 16, 19 |
| A driver with the photo rents as before | 2, 6, 11, 15, 17, 18 |
| Verified on the local Compose stack | "Check on the local stack" |
| FT-067 and FT-039 | 1; 8 |

## Test plan (TDD)

Each step ends in a commit with the build and the suite green; a red test is never committed alone.

**0. Baseline.** Run the whole suite on the branch and save the totals. Run `docs/issues/004-dotnet10/run.sh` and keep its output as the reference of "before": the outputs in that folder are older than #28 and #29 and serve for no comparison.

**1. The field (scenario 8).** Integration, `LicencePhotoUploadTests`: `The_registration_says_whether_the_photo_was_received`, over the four readings and the two writings, and as administrator. Red, then `bool CNHImageReceived` in `DriverResponse` and `driver.CNHImageUrl is not null` in `DriverMappingExtensions`. The list of fields of a driver in `ApiDocumentTests` gains `cnhImageReceived` in the same commit.

**2. The tests that rent send a photo first, with no rule yet.** The suite stays green, which proves that this step changes only the fixtures.

- Integration: a new helper in `Support/Api.cs`, `SignUpWithPhotoAsync`, with the parameters of `SignUpDriverAsync`: signs up, sends `Photos.Png`, asserts 200 and returns the answer of the sign-up. `SignUpDriverAsync` stays with no photo, because tests of the sign-up and of the storage need it; `RentAsync` never sends a photo behind the back of a test.
- Unit: `Renting.Driver(category, withPhoto = true)`; `LicencePhotoReadingTests` asks for `withPhoto: false`, because it has a case with no photo.

| Test class | What changes |
|---|---|
| `AvailableAndPlansTests`, `BusinessDayTests`, `ForeignKeyConflictTests`, `MotorcyclePlateTests`, `PlateChangeRaceTests`, `RefusalSentenceTests`, `RentalCreationTripsTests`, `ReturnDateFloorTests`, `ReturnDateTests`, `ValuesTheDatabaseRefusesTests` | The sign-up of each driver who rents uses the new helper. In `RentalCreationTripsTests` the photo is sent before the counting starts, and the list of trips must not change |
| `ConcurrencyTests` | `DriversAsync` |
| `CrossDriverTests` | The drivers who rent, and `StoreAsync`. `AssertOnlyPhotoAsync` reads the photos of all drivers: it compares the driver of the test, or all of them with before |
| `DriverIdentityTests`, `DriverSignUpTests`, `TokenTests` | Only the tests that go on to a rental |
| `ErrorStatusTests` | The unknown motorcycle, which now needs a driver with a photo to reach the 404 |
| `IdempotencyTests` | `RentalRequestAsync`, also for the driver of category B whose category is later changed, and the test that signs up by itself |
| `LicencePhotoUploadTests` | `With_the_storage_down...`: signs up, sends the photo by the ordinary API, rents on the host whose storage is shut. It becomes scenario 18 |
| `ListPagesTests`, `ReadWithoutRentalsTests` | Drivers built in the domain call `UpdateCNHImage`; the others use the helper |
| `RentalFlowTests` | The drivers of category A. Those of category B stay with no photo: they prove scenario 4 |
| `ServicesUseTheClockTests` (unit) | The driver it builds itself |

No change: `TwoPeopleTests` (sends the photo already), `RequestMistakeTests`, `EveryEndpointTests`, `AuthorizationMatrixTests`, `RequestLimitTests`, `HeldTransaction` (its drivers come from the tests), `EachOperationRefusalTests` (the pair of rental and rule exists), and the unit tests that build with `Renting`. The compiler does not find a place that was missed: after step 3, a red test whose answer is the new sentence is one.

**3. The rule (unit, `RentalCreationTests`).** One at a time:

1. `A_driver_with_no_photo_cannot_rent_until_it_is_sent`: code and sentence, no rental on either side, and a rental after the photo (1, 2). Red, then the third check in `EnsureCanRent()`, after the active rental, and its summary.
2. `The_category_is_told_before_the_photo` (4): born green, seen red by moving the check up. Scenario 5 has no unit test: the domain cannot build an active rental with no photo, so the integration test of step 4 clears the photo by SQL.
3. `With_several_rules_broken_the_refusal_is_about_the_driver` gains a driver with no photo and a rented motorcycle (6).

In the same commit `Who_may_rent_says_that_the_photo_is_not_required`, of `ApiDocumentTests`, is rewritten as `Who_may_rent_says_that_the_photo_is_required`: it asks the API first, which refuses, and then the document (9). The comments change with it (step 5).

**4. Through HTTP (integration).**

| Test | Class | Scenarios | Seen red by |
|---|---|---|---|
| `A_driver_with_no_photo_is_refused_and_rents_after_sending_it` | `RentalFlowTests` | 1, 2, 3 | removing the check |
| `With_several_rules_broken...` extended | `RentalFlowTests` | 4, 5, 6 | changing the order |
| `An_active_rental_of_a_driver_with_no_photo_is_returned_and_the_next_one_refused` | `RentalFlowTests` | 10 | asking for the photo in the return |
| `A_refusal_for_the_missing_photo_is_kept_under_its_key` | `IdempotencyTests` | 11, 12 | sending a new key where the same is expected |
| `A_rental_asked_while_the_first_photo_is_being_saved_is_refused_and_accepted_afterwards` | `ConcurrencyTests` | 14 | removing the check |
| `A_rental_does_not_wait_for_a_photo_being_replaced` | `ConcurrencyTests` | 15 | locking the driver `FOR UPDATE` in the held transaction |
| `Requests_together_with_no_photo_are_all_refused` | `ConcurrencyTests` | 19 | removing the check |
| `A_photo_that_was_not_stored_does_not_let_the_driver_rent`, `A_photo_whose_answer_was_lost_lets_the_driver_rent` | `LicencePhotoUploadTests` | 16, 17 | answering the field with a fixed value |

14 and 15 use `HeldTransaction.StartAsync` with the change of the photo saved as the repository saves it (`Update` on the driver); 15 asserts the 201 **before** the held commit, with a limit of time in the test, and ends with `AssertNothingLeftOpenAsync`. 16 and 17 use `StorageDoor` and `FirstCommitAnswerIsLost`. 7 and 13 have tests already.

**5. The text of the document (comments of the code).** In `RentalsController`, the line that says that the photo is not required and the 409 of the creation; in `DriversController`, the sign-up (only category A or AB rents, after sending the photo) and the sending of the photo; in `ApiDocument`, step 3 of the overview, "required to rent"; in `DriverResponse`, the new field. `ApiDocumentTests` gains an `Expect` for BR-18.

**6. Whole suite**, unit and integration, and the build with no new warning.

## Scripts

| Script | What to do |
|---|---|
| `perf/response-time.js` | Would fail at `create_rental`. Send the photo between the sign-up and the rental, outside the measured endpoints and `perf/endpoints.json` (ADR 0010 names the five), and stop the iteration with a failure when it is not 200. **The pause has to count one request more** (`endpoints.length + 1`): with the present one, six requests in each iteration are 96 a minute against a limit of 100. Correct the comment and `perf/README.md`, which also says what a run leaves behind: now a photo too. Run it locally with few iterations |
| `docs/milestone-1/192-rental-creation-time/measure.mjs` | Mode `seed`: send the photo after the sign-up. Its `post` accepts only 201 and JSON, so the photo is a call of its own that accepts 200. Run the seed and a short measure |
| `MotorcycleRental/docs/Guia_API.md`, run by `docs/milestone-1/281-pages-match-code/run-guide.sh` | It sends the photo before renting, so nothing is refused. The answers of a driver gain `cnhImageReceived`, and the rental says that the photo is required and shows the refusal. Run it |
| `docs/issues/004-dotnet10/scenario.mjs` | It sends the photo of the first driver before renting, and the second is of category B, refused by the category. Add one step, "rental: driver with no photo", before the photo. Compare with step 0: only the new field and the new step may differ |
| `MotorcycleRental/smoke-test.sh`, `docs/tools/`, `perf/outbox-baseline.*`, `docs/milestone-2/039-redis-cache/measure/` | No change: none creates a rental through the API |

Left as records: every output in `evidence/`, the old plans and results, `docs/milestone-1/180-business-day/container-check.sh` (it sends no token, so it stopped working at #28) and `docs/milestone-2/029-driver-identity/evidence/stack-check.sh` (it rents with no photo: evidence of #29).

`deliberate-breaks.mjs` of #88 and of #89 look for the text `#57` in the pages. When it goes, they no longer find it: point them to the text of another open issue and run them.

## Pages

The checkers of the pages refuse "planned (#57)" and "decided in #57" as soon as `docs/roadmap.html` lists #57 as closed, so these go together.

| Page | Change |
|---|---|
| `docs/system-use-cases.md` | SUC-09 A2: the field exists. SUC-12: step 2 of the main flow, E9 with status and sentence ("Nothing is stored"), rules with no exception for BR-18, and the row of section 9 out |
| `docs/functional-test-cases.md` | FT-039 and FT-067 automated, FT-067 with its status and sentence; the data of section 2 and the "given" of the cases that rent say that the driver has a photo; new tests in section 8; the row of #57 out of section 9; FT-039 out of the missing tests. Counts: automated 63, planned 15, no test 1, and the number of tests as the checker counts |
| `docs/collaborations.md` | COL-04: the sentence under the drawing, the row of the missing photo (409), and the row of the open choice out |
| `docs/ui-test-cases.md`, `docs/prototype/README.md`, `docs/prototype/states.js` | `confirm-no-photo` shows the sentence of the API (A) and keeps the button "Send the photo"; "Decided: #57" in place of "Not decided", in the README and in the note alike. UT-066: the screen tells this refusal by `cnhImageReceived` of the registration, not by comparing sentences |
| `docs/requirements-specification.md` | FR-20 Met, with its reference |
| `docs/process.md` | BR-18 with its reference; divergence 4 resolved; the source of P3; counts: 22 rules, all pointing to code; 9 divergences resolved, none with an open issue, 1 never a requirement |
| `docs/process/build.mjs` | The note of the divergence out and the check of the photo in the text of the step; then `node docs/process/build.mjs` writes `rental-start.bpmn` and `rental-start.svg`, and the image is looked at |
| `docs/risk-analysis.md` | RK-10 from 3 x 2 to 1 x 2, with a line in the reviews. The table of 2026-12-29 is a record and stays |
| `docs/business-use-cases.md`, `docs/architecture.md`, `docs/test-plan.md`, `docs/threat-model.md` | The rental exists whole; FR-20 no longer planned; the test of RK-10; the reason of RK-10 |
| `README.md` | Who rents needs the photo; the field in the answer; the list of what diverges loses its only item, so the paragraph is rewritten |
| `docs/roadmap.md`, `docs/roadmap.html`, `docs/milestones.md`, `docs/milestone-1/roadmap-andamento.md` | #57 closed; D239 to D241; T14 done |
| `docs/guide/testing.md` | The driver left with no photo by #24 cannot rent until it is sent; a test that rents uses `SignUpWithPhotoAsync` |
| `CLAUDE.md` | State of the project, totals of the tests and of the references, and the rule in the line about the rentals of the domain |

`docs/diagnosis.md` and the history of the roadmap are records and stay. Lines are added to `Driver.cs`, `RentalsController.cs`, `DriversController.cs`, `DriverResponse.cs` and `DriverMappingExtensions.cs`: read each `path:line` reference to them against the text.

Checks to run: `check-artifacts.mjs`, `check-references.mjs`, `check-roadmap.mjs`, `check-plan.mjs`, the checkers of #84 to #89, and the tests of `docs/tools/`.

## Check on the local stack

In a copy that shares nothing with the development stack: `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh` (project `i27`, own names, volumes and ports, `.env` of its own). `make` copies a **commit**, so commit first; `remove` erases only what is of `i27` and compares the containers, volumes, networks and images of others with before. If a port or a name of `i27` is taken, stop and see whose it is.

In the folder it prints: `bash init-env.sh`, `docker compose up -d --build --wait`, and the tokens by `get-token.sh`, never printed. One script in `evidence/` does, printing status and body:

1. The administrator registers two motorcycles; the driver signs up: `cnhImageReceived` false.
2. Rent with key K: 409 and the sentence; no row in `Rentals`.
3. Send a PNG: 200, true, and `/me` says the same.
4. Rent with K: the same 409, `Idempotency-Replayed: true`. With a new key: 201; one row.
5. Clear the reference of the photo by SQL: the rental is read and simulated, 200; returned with the date of tomorrow, its first day, 200. A new rental: 409 of the photo.
6. Send the photo again, stop the service of the storage, rent: 201.
7. The description of `POST /api/rentals` in the document of the API says that the photo is required.

Then `local-copy.sh remove <folder>`, with its last lines in the evidence. Before committing, search the evidence for tokens, passwords and paths of the machine.

## Risks of the change

- A client that rents with no photo starts to get 409. It is the purpose; the only clients today are the tests, the scripts above and the guide. The front end does not rent yet, and #36 receives FT-067 and needs a new key after the photo is sent.
- Who has a development stack may find their driver refused until a photo is sent.
- The number of trips of the creation of a rental does not change: the driver is already read whole in the first statement. `RentalCreationTripsTests` proves it.
- Out of scope, as the issue says: whether the content of the photo is a licence, and the front end.

## Not confirmed

- PostgreSQL: that inserting a rental, whose foreign key locks the row of the driver with `FOR KEY SHARE`, does not wait for an uncommitted update of that row that writes the unique columns with the same values (`Update` marks every column). Expected, from how PostgreSQL chooses `FOR NO KEY UPDATE`; scenario 15 proves it.
- k6: that `http.file` accepts an `ArrayBuffer` built in the script. If not, a text body in multipart form does it.
