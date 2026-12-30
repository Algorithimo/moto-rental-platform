# Plan of #29: bind the driver identity to the token

Approach: bdd+tdd

Issue: [#29](https://github.com/Algorithimo/moto-rental-platform/issues/29). Planned on 2026-12-29, from `main` at 34a5d33 (after #88), whose suite has 606 unit and 616 integration tests. Nothing was run to write this plan.

**Today.** Since #28 the API knows who calls, and does not use it. Any person with the role `driver` reads the documents of another driver, changes the photo and closes the rental, with only an id. The rental is created for the `driverId` of the body.

**After.** Each driver is tied to one person of the identity provider, at the sign-up and for good. A driver sees and changes only what is theirs; anything else answers as an id that does not exist.

**Already decided, not asked again:** D150 (404 for the resource of another driver), D181 (only who signed in registers, once, for themself), D183 (a new account is a driver, never an administrator), D198 (the role of each endpoint), PA-92 (the platform makes the code).

**Not in this issue:** the photo required to rent. It is #57 (BR-18, FR-20, RK-10); the code does not apply it and this plan does not change that. The front end, Azure, `infra/`, `.github/` and `.claude/` are not touched either.

## Practice

**Specification by example, then TDD**, as the issue names. It fits: the behaviour has many small cases, and "who asks for whose data" is told well by two people with names. The scenarios have concrete values and become tests with their names.

Another practice looked at: a table of permissions alone, as in #28. It is good for "which role calls what" and says nothing of whose data it is. One piece of it is used: the list of the addresses that take an id is compared with the endpoints that exist, so a new one with no owner check fails a test.

## The design

### Decisions

They follow the recommended option of each choice, under the standing instruction. They enter the table of `docs/milestones.md`. Three of them and the second open point were renumbered on 2026-12-30, after #66 had taken D208 to D210 and PA-104.

| # | Decision | Why |
|---|---|---|
| D207 | **The tie.** `Drivers` gains the column `Subject`: the `sub` of the token, text of up to 255, nullable, with the unique index `IX_Drivers_Subject`. Only the constructor of `Driver` writes it, and no method or endpoint changes it. The issuer is not stored | The database keeps "once", as in ADR 0006. ADR 0003 says a person is the pair issuer and subject: the API believes one issuer only, so today the subject alone is the pair. If #30 changes the issuer, it has to look at this |
| D211 | **The key of idempotency** counts for one person: the `sub` enters the text that becomes the scope. The table does not change, and answers stored before are given to nobody | ADR 0009 left this place for the caller |
| D212 | **The code of the driver** is the `Id` of the driver, as text, in the column `Identifier` that exists. `identifier` leaves the sign-up; one that is sent is ignored | It is unique with no new rule and the column has space for it (50). Stored drivers keep theirs, and the reading by identifier goes on |
| D213 | **A driver finds their registration** at a new endpoint, `GET /api/drivers/me`, for the role `driver`. **The list of the rentals of an id that no driver has** answers 404, "Driver not found", to a driver and to the administrator | The token has no id of the driver, so a screen has nothing else to ask with. If the unknown id kept answering an empty list, a 404 would tell that the id belongs to somebody |
| D214 | **Reading and changing are apart.** Who has the role `admin` reads any driver and any rental, also when they are a driver too. The photo, the rental, the simulation and the return are only for the driver themself, whatever other role they have | D198 already gave the administrator the reading and nothing more. Two roles add up, and none of them gives the right to act for somebody |

### Every endpoint that touches a driver or a rental

| Endpoint | A driver, theirs | A driver, of another or unknown | Administrator (or both roles) |
|---|---|---|---|
| `POST /api/drivers` | registers themself | – | 403 with only `admin`; with both, registers themself |
| `GET /api/drivers/me` (new) | 200 | 404, "Driver not found", when not registered | 403 with only `admin`; with both, their own |
| `GET /api/drivers/{id}` | 200 | 404, "Driver not found" | any driver |
| `GET /api/drivers/by-identifier/{identifier}` | 200 | 404, "Driver not found" | any driver |
| `POST /api/drivers/{id}/cnh-image` | 200 | 404, "Driver not found" | 403; with both, their own only |
| `POST /api/rentals` | for themself | no id is asked for | 403; with both, for themself |
| `GET /api/rentals/{id}` | 200 | 404, "Rental not found" | any rental |
| `GET /api/rentals/driver/{driverId}` | 200, empty when there is none | 404, "Driver not found" | any driver; 404 for an unknown id |
| `POST /api/rentals/{id}/simulate-return` | 200 | 404, "Rental not found" | 403; with both, their own only |
| `POST /api/rentals/{id}/return` | 200 | 404, "Rental not found" | 403; with both, their own only |

The order of the checks does not change, so a wrong body (400) or a photo too large (413) is told before the owner is looked at. It is the same for an unknown id, so it tells nothing.

### Changes in the code

| Part | Change |
|---|---|
| `Driver` (domain) | The constructor takes the subject and no identifier, and makes `Identifier` from `Id`. `BelongsTo(string subject)` is false when the stored subject is null |
| `IDriverRepository`, `DriverRepository` | `GetBySubjectAsync` and `ExistsBySubjectAsync` |
| `IRentalRepository.WithPartiesAsync`, `RentalRepository` | The first parameter is the subject; the filter becomes `d.Subject == subject`, in the same statement |
| `DriverConfiguration`, `UniqueViolations`, one migration (`DriverSubject`) | The column, the index and its sentence |
| `Application/Common/Caller.cs` (new) | `record Caller(string Subject, bool IsAdministrator)`: who asks, with no type of ASP.NET. The services receive it as a parameter. **It cannot be made with a null or empty subject**: see "A subject that is empty" |
| `DriverService`, `RentalService` | The owner is checked where the record is read. One place decides who may read: `caller.IsAdministrator \|\| driver.BelongsTo(caller.Subject)`; to change, only the second half |
| `Api/Security` | An extension that makes the `Caller` from `User`, used by the two controllers. The `sub` is read by one method, used also by the request log and the idempotency |
| `TokenAuthentication` | A token with no `sub`, or with one longer than 255, is not valid: it is failed in `OnTokenValidated`, set in the same `JwtBearerEvents` that already has `OnMessageReceived`. The 401 is the one of today: the default challenge, then `UseStatusCodePages` and `ErrorAnswer` |
| `IdempotencyMiddleware.ScopeOf` | The text of the hash becomes the `sub`, a line break, and what it is today. The `sub` comes first because the address is written by the client |
| `CreateDriverRequest`, `CreateRentalRequest` and their validators | `Identifier` and `DriverId` leave |
| `DriversController`, `RentalsController` | The new endpoint, the 404 of the list, and the texts of the document (what is said of the identifier, of `driverId` and their examples) |

`Rentals.GetByIdAsync` already brings the driver, so the owner of a rental costs no trip to the database.

**A subject that is empty.** A comparison of EF Core with a null value becomes `IS NULL` in the database, so a search by a null subject would find a driver stored with no person, and rent in their name. `BelongsTo` does not protect a search. Two guards do: the 401 of S9, at the door, and `Caller`, whose constructor refuses a null, empty or blank subject. The services give the repositories only `caller.Subject`, so one check covers the three searches (`GetBySubjectAsync`, `ExistsBySubjectAsync`, `WithPartiesAsync`). If the first guard were lost, the request would end in the 500 of today with nothing read. Each guard has its test: steps 1 and 12.

**Trips to the database.** The creation of a rental stays at two (`RentalCreationTripsTests`). The sign-up gains one, before the two checks of the documents, and the list of rentals gains one. In the published environment, now off, each is about 14 ms; neither is the slow path of #192.

### Sign-up: the order of the refusals

1. Fields: 400.
2. The person is already a driver: 409, "You are already registered as a driver".
3. Company number, then licence number: 409, as today.
4. The save. The unique indexes are the guard.

The second step comes before the third so that a registered person does not learn whose numbers exist (it narrows PA-97), and is not told "CNPJ already exists" about their own number.

**One detail.** Two sign-ups of one person with the same data break three indexes at once, and the database names only one. PostgreSQL 16 looks at them in the order they were created, so it is probably the licence number, and the new index comes last. The refused request would then read "CNH already exists", and not what it would read if it had come later. So, when a sign-up ends in a refusal, the service asks once more whether the person is a driver now and, if so, gives the sentence of step 2, whichever index was named. It is a question after the refusal and no `catch`, as the pattern of the services asks.

The refused driver is still in the memory of the context at that moment. So the question is `ExistsBySubjectAsync`, which goes to the database, and never a reading by id, which looks in memory first; and nothing is saved after it, or the refused driver would be inserted again. `UnitOfWork.DiscardChanges()` is there if a later change needs to save.

### Drivers stored before

They have no person, and nothing in them says who it is. They keep `Subject` null: the administrator reads them, nobody acts for them, and a sign-up with their document is refused with 409, as today. See "Decisions for the owner".

### Clients that send the old fields

| Sent | What happens |
|---|---|
| `identifier` in the sign-up | Ignored: 201 with the code the platform made |
| `driverId` in the rental, of the same person, of another or not even an id | Ignored: the rental is of who signed in |
| No `driverId` | Accepted, and it was 400 before |

`RequestBodyFormatter` already ignores a field it does not know.

### The questions of the threat model

| # | Answer |
|---|---|
| 5 | By the `sub` of the token, written once at the sign-up. A unique index keeps one driver for each person, and no method or endpoint changes it |
| 6 | Nothing shows it. The platform checks the form of the document and that nobody has it; the first who registers keeps it. **TM-02 is not closed by this issue** (see "Decisions for the owner") |
| 7 | The table above. Another's and unknown are the same 404 |
| 8 | Reads any driver and rental. Does not register, send a photo, rent, simulate or return for them |
| 9 | The `sub` enters the scope. An answer stored before has a scope with no person, which no request makes any more: it is replayed to nobody, and expires and is removed as today |

**Threats:** TM-01, TM-03 and TM-06 are closed. TM-02 stays open until the owner answers. TM-31 (reading a photo back) stays with #24.

## Alternatives considered

| Choice | Not chosen | Why |
|---|---|---|
| Where the tie is | A table of people | One more table and one more read for a relation of one to one |
| | The `sub` as the `Id` of the driver | It would change the key of every stored driver, and put the id of the provider in addresses and rentals |
| | The e-mail | ADR 0003: nothing proves it locally, and it changes |
| | Storing the issuer too | Always the same value while one issuer is believed |
| The code of the driver | A short code (`DRV-0001`) or a sequence | It needs a rule, a test of collision and, for a sequence, tells how many drivers exist. Nobody types the code |
| Finding the registration | `GET /api/drivers/{id}` accepting the `sub` | Two kinds of id at one address |
| | A list of drivers filtered by who asks | A list to answer at most one |
| | `me` for the rentals too | The answer of `me` has the id that the list of today takes |
| Not registered, at `me` | 200 with nothing | The other readings answer 404 for what does not exist |
| The rental of a driver not registered | 404, "Driver not found" | ADR 0003 and FT-071 already say 409, register first: the request names no driver |
| The rentals of an unknown id | An empty list for the administrator, 404 for a driver | Two answers for one case, and the administrator could not tell a wrong id from a driver with no rental |
| A second sign-up | 200 with the driver that exists | D181 and ADR 0003 say 409. `me` gives the driver |
| An old field sent | 400 | The API ignores what it does not know, and PA-92 says so of this one |
| Where the owner is checked | A filter of the framework, or a global filter of EF Core | The first does not know the record. The second hides rows in the checks of the documents and in the worker, and has to be turned off for the administrator |
| Two sign-ups together | A lock, or a longer transaction | The index already decides. A lock adds a wait |

## Behaviour (BDD)

**The people.** Ana and Bruno have accounts with the role `driver`; Carla has `admin`; Duda has both. Today is 10 June 2030.

- Ana: company number 12345678000195, licence 12345678901, category A.
- Bruno: company number 98765432000110, licence 10987654321, category A.
- Motorcycles: ABC1D23 and XYZ9K88. "Unknown" is the id `11111111-1111-1111-1111-111111111111`.

"The same 404" means the same status, title and sentence as for the unknown id; only `traceId` differs.

### Only their own data (criterion 1)

**S1. A driver reads the record of another.** Given Ana and Bruno registered, when Ana asks for the driver of Bruno by its id, and then by its identifier, then both answer the same 404, "Driver not found", and nothing of Bruno is in the answer.

**S2. A driver sends a photo to the record of another.** When Ana sends `licence.png` to the id of Bruno, then the same 404. No file is stored and Bruno has no photo.

**S3. A driver reads the rental of another.** Given Bruno renting ABC1D23, when Ana asks for that rental by its id, then the same 404, "Rental not found".

**S4. A driver asks for the list of another.** When Ana asks for the rentals of the id of Bruno, then 404, "Driver not found". For the unknown id, the same.

**S5. A driver simulates or registers the return of another.** When Ana asks for each on the rental of Bruno, for 18 June 2030, then the same 404, "Rental not found". The rental stays active with no final amount.

**S6. A driver reaches what is theirs.** Ana reads her record by id, by identifier and at `me`; sends her photo; reads, lists, simulates and returns her rental. All answer as before this issue. With no rental, her list is empty with a total of 0, and not 404.

**S7. The administrator reads.** Carla reads the record of Bruno, his rental and his list: 200. For the unknown id, all three are 404. The changes answer her 403, as since #28.

**S8. Somebody with both roles.** Duda reads the record and the rental of Bruno: 200. When she sends a photo to his record, or simulates or returns his rental: 404, and nothing changes. When she rents, the rental is hers.

**S9. A token that does not say who.** Given a signed token with the role `driver` and no `sub`, or with one of 256 characters, when any protected address is asked for, then 401, "Sign in to do this. ...". Nothing is stored. Given also a driver stored before, with no person and category A: a rental asked with that token is 401 too, and no rental is stored for that driver.

### The rental is of who signed in (criterion 2)

**S10. A rental without `driverId`.** Given Ana registered, when she rents ABC1D23 for 7 days, then 201 and the driver of the rental is Ana.

**S11. A client of before.** When Ana sends also `driverId` with the id of Bruno, or with `abc`, then 201 and the rental is of Ana. Bruno has none.

**S12. Not registered.** Given Bruno with an account and no registration, when he rents ABC1D23, then 409, "Register as a driver before renting". No rental is stored. The same when the motorcycle does not exist, because the driver is told first.

### Registering once (D181, D212)

**S13. The first sign-up.** When Ana signs up with no identifier, then 201; the `identifier` of the answer is equal to its `id`; the driver is stored with the `sub` of Ana, which is not in the answer.

**S14. An identifier sent.** When Ana sends `identifier: "DRV-001"`, then 201 and it is ignored. By the identifier `DRV-001` she gets 404.

**S15. A second sign-up of one person.** Given Ana registered, when she signs up with the documents of Bruno, not registered, then 409, "You are already registered as a driver". One driver is stored. The same when the number she sends belongs to another driver.

**S16. The answer of the first was lost.** Given that the sign-up of Ana was stored and its answer did not arrive, when she sends the same again, then 409, "You are already registered as a driver", and `me` shows her record.

**S17. The document of somebody else.** Given Ana registered, when Bruno signs up with her company number, then 409, "CNPJ already exists"; with her licence number, "CNH already exists". Bruno has no record, and `me` answers him 404.

**S18. Twelve sign-ups of one person together.** Once with different documents and once with the same ones: one 201 and eleven 409, all "You are already registered as a driver". One driver is stored.

**S19. A sign-up waits for another of the same person.** The first was written and not yet confirmed; the second waits for it in the index.

- The first is confirmed: the second answers 409, "You are already registered as a driver". One driver.
- The first fails half way and is undone: the second answers 201. One driver, of the second.
- The first never ends: the second stops after 30 seconds, the time limit of a command, and answers the 500 of today, "An error occurred while processing your request". Nothing of it is stored when the cancel reaches the database. When it does not, the connection is broken and what the database does with the waiting insert was not confirmed. In both cases the index keeps one driver at most: sent again, the sign-up answers 201, or 409 when one was stored, and `me` shows it. The indexes of the documents already behave like this. It is not expected in practice, because the sign-up is one save, with nothing slow in the middle. It is not a test: the limit is of the library, and the first two cases prove the wait.

**S20. The system fails in the sign-up.** The database refuses the save for another reason, or cannot be reached: 500, "An error occurred while processing your request". No driver is stored, and the repeated sign-up is accepted. If the connection is lost after the save was done, the driver is stored and the repetition is S16.

### Drivers stored before

**S21. A driver with no person.** Given two drivers stored before, with a null subject, one renting ABC1D23: Carla reads both and the rental. Ana gets 404 for all. When Bruno signs up with the company number of one, 409, "CNPJ already exists", and the stored driver still has no person.

**S22. The migration.** It adds an empty column and an index, in one step.

- It fails half way: nothing of it stays, the start of the API or the job of the migrations fails with its error, and it can run again.
- It runs again after it was applied: nothing to do.
- The code of before runs over the new table: it registers drivers with no person, because the column may be empty.
- The new code runs over the old table: the readings of a driver answer 500. The migration comes first, as it already does at the start of the local stack.
- Somebody writes a driver while the index is being made: the write waits and then is done. The table is small.
- It is undone: the column goes away, and with it who each driver is.

### Repeating a request with a key (D211)

**S23. One key, two people.** Given Bruno who returned his rental with the key `K1` and the date 18 June 2030, when Ana sends the same request, with the same key, body and address, then 404, with no `Idempotency-Replayed`. Nothing of the answer of Bruno is given.

**S24. The same key for two rentals.** Ana and Bruno each rent a motorcycle with the key `K1`: two 201 and two rentals. Neither gets 422, and neither waits for the other.

**S25. The same person repeats.** Ana repeats her request with `K1`, also with a renewed token: the first answer comes back, with `Idempotency-Replayed: true`. One rental.

**S26. An answer kept before this issue.** Given a rental of Ana kept under the scope of before, when she repeats the request with the same key, then it runs again and is refused by the rule: 409, "Driver already has an active rental"; for a return, 409, "Rental is not active". Nothing is stored twice. The old line goes away at its time.

**S27. Refused for not being registered, with a key.** Bruno rents with `K2` and gets the 409 of S12. He registers and repeats with `K2`: the same 409, because a refusal is kept (ADR 0009). With a new key: 201.

**S28. The rest of the key does not change.** While the first request runs, the repeated one of the same person gets 409 with `Retry-After`; one that ended in 500 can be repeated; one stopped half way is free after 60 seconds. The tests that exist prove it and stay as they are.

### Where each answer comes from

No new status and no new way of answering. 409, 404 and 401 are written by `ErrorAnswer`. The two sentences are the ones the prototype already shows (`signup-already` and `confirm-not-registered`).

## Test plan (TDD)

One test at a time: red, green, refactor. Each step is a commit that builds and passes.

### Step 0: the support, with no change of behaviour

Many tests sign up two or more drivers with one client, which is one person. They have to become several people **before** the rule exists, on the code of today, with the suite green.

- `TestIssuer.Token` gains an optional subject. The default stays the one of today, so a test with one driver does not change.
- `Support` gains one way to get a client of person number *n*, with both roles, on any host. Tests that check a role or an owner ask for tokens of one role.
- Changed to one person for each driver: `ConcurrencyTests` (`DriversAsync` and who uses it), `RentalFlowTests.With_several_rules_broken...`, `IdempotencyTests.RentalRequestAsync` (number 2), `ErrorStatusTests`, `DriverSignUpTests`, `TwoPeopleTests`, `RequestMistakeTests` and `ValuesTheDatabaseRefusesTests` (more than one sign-up in a test), `ApiDocumentTests` (its loop). The run of the suite after step 4 tells if one was missed.
- `RentAsync` keeps `driverId` until step 5 and loses it there.

### Steps

| # | Test | Level | Scenario |
|---|---|---|---|
| 1 | `DriverTests.A_driver_belongs_to_the_person_who_signed_up_and_to_nobody_else`, `A_driver_with_no_person_belongs_to_nobody`, `The_platform_makes_the_code_of_a_driver`; `CallerTests.A_caller_with_no_person_cannot_be_made` (null, empty, blank) | unit | S9, S13, S21 |
| 2 | `CreateDriverRequestValidatorTests`: the rules of the identifier leave; the rest stays | unit | S13 |
| 3 | `DriverIdentityTests.A_sign_up_stores_who_signed_in_and_answers_a_code_made_by_the_platform`, `An_identifier_that_is_sent_is_ignored` (with the migration) | integration | S13, S14 |
| 4 | `DriverIdentityTests.A_person_who_is_a_driver_is_told_so_at_a_second_sign_up`, `A_repeated_sign_up_is_told_the_person_is_a_driver_and_the_registration_can_be_read`, `The_document_of_another_driver_is_still_refused` | integration | S15 to S17 |
| 5 | `DriverIdentityTests.A_rental_is_of_who_signed_in`, `A_driver_id_that_is_sent_is_ignored`, `Who_is_not_a_driver_is_told_to_register_before_renting`; `CreateRentalRequestValidatorTests` without the driver; `RentalCreationTripsTests` with the same list of trips | integration, unit | S10 to S12 |
| 6 | `DriverIdentityTests.A_driver_finds_their_registration_with_the_sign_in_alone`, `Who_is_not_registered_finds_none` | integration | S6, S12, S17 |
| 7 | `CrossDriverTests.What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist`: a theory with one row for each address that takes an id, comparing the whole answer but `traceId` | integration | S1 to S5 |
| 8 | `CrossDriverTests.An_attempt_on_another_driver_changes_nothing`: the photo, the file and the rental are read after it | integration | S2, S5 |
| 9 | `CrossDriverTests.Every_address_a_driver_calls_with_an_id_has_a_row`: the endpoints of the matrix of #28 that the role `driver` may call and that take an id, against the rows of step 7. It is seen failing with a row removed | integration | criterion 1, for the endpoints to come |
| 10 | `CrossDriverTests.A_driver_reaches_everything_that_is_theirs`, `The_administrator_reads_any_driver_and_rental`, `Who_has_both_roles_reads_any_and_changes_only_their_own` | integration | S6 to S8 |
| 11 | `DriverIdentityTests.A_driver_stored_with_no_person_is_read_by_the_administrator_only_and_claimed_by_nobody`: two rows written by SQL | integration | S21 |
| 12 | `TokenTests.A_token_that_does_not_say_who_is_refused`: no `sub`, an empty one, and one of 256 characters. It asks for a rental with a driver of no person stored, and reads that none was created | integration | S9 |
| 13 | `ConcurrencyTests.One_person_signed_up_many_times_at_the_same_moment_is_one_driver`: a theory with different and with equal documents. It takes the place of `One_identifier_signed_up_many_times...` | integration | S18 |
| 14 | `ConcurrencyTests.A_sign_up_that_waits_for_another_of_the_same_person_answers_as_if_it_had_come_after`: a theory, the first confirmed or undone, with `HeldTransaction` and `UntilWaitingForALockAsync` | integration | S19 |
| 15 | `EachOperationRefusalTests` and `ErrorKindTests`: the sign-up of before with a caller; the refusal turned into the sentence of the person when the person is a driver by then | unit | S18, S20 |
| 16 | `IdempotencyMiddlewareTests.One_key_of_two_people_is_two_keys` | unit | S24 |
| 17 | `IdempotencyTests.A_key_gives_the_answer_of_another_person_to_nobody`, `Two_people_rent_with_the_same_key`, `An_answer_kept_with_no_person_is_not_replayed_and_the_rule_refuses_the_repetition`, `A_refusal_for_not_being_registered_is_kept_under_its_key` | integration | S23, S24, S26, S27 |

S20 is already proved by `ErrorStatusTests.With_the_database_unreachable_a_sign_up_answers_500...`, S25 by `IdempotencyTests.A_repetition_with_a_new_token...` and S28 by the rest of that class. They are only run.

**Tests that start green.** Step 10, and part of step 11, prove what already works. Each is seen failing once by changing the rule on purpose: the owner check removed, and the `IsAdministrator` half removed. Step 7 is seen failing for each row by removing the check of that endpoint.

### Tests that change because the behaviour changed

| Test | Change |
|---|---|
| `AuthorizationMatrixTests.Matrix` | New row: `GET /api/drivers/me`, 401, 404, 403. The row of the list of rentals: 401, 404, 404 |
| `EveryEndpointTests` (statuses of the document) | `me`: 200, 401, 403, 404, 429. The list of rentals gains 404 |
| `ApiDocumentTests` | The shape of `me`; the examples with no identifier and no `driverId` |
| `ErrorStatusTests.A_rental_for_an_unknown_driver...` | Only the motorcycle is left; the driver is S12 |
| `ErrorStatusTests.A_second_driver_with_the_same_identifier...` | Removed: the client no longer sends it |
| `RentalFlowTests.With_several_rules_broken...` | The unknown driver becomes a person not registered: 409 |
| `RequestMistakeTests` | `identifier` and `driverId` leave the lists of mistakes |
| `ListPagesTests`, `ReadWithoutRentalsTests` | The drivers they write by hand get the subject of the client that reads or sends the photo |
| `TwoPeopleTests.Only_who_signed_in_learns...` | The second sign-up is of another person |
| Tests that call the services or `new Driver(...)` directly | The caller, or the subject in place of the identifier. The first text of the constructor changes its meaning and the compiler does not see it: use named arguments and read each one |

### After the tests: the check on the local stack

In a copy of the stack with its own project name, as #28 did, with the output in `evidence/` (statuses and sentences, no token and no password):

1. With the images of `main`, the test driver signs up and rents. The stack is updated to the branch, keeping its data. The migration runs over a table with rows.
2. The test driver gets 404 at `me`, at that record and at that rental, and 409 on a new sign-up with the same company number. The test administrator reads both.
3. The way out of PA-103 is run as it is written, and the same person then reaches the record and returns the rental.
4. The test driver, against a driver of another person written by SQL: 404 for each row of the table of endpoints.
5. The document of the API is opened: the new endpoint, no `identifier` and no `driverId` in the requests.
6. The whole suite, `run-guide.sh`, the characterization of #4 and the smoke test.

## Scripts and clients of before

| File | Change |
|---|---|
| `docs/tools/test-issuer.mjs` and its test | `/token` accepts `sub`; with none, the person of today |
| `docs/issues/004-dotnet10/scenario.mjs` | One person for each sign-up, no `identifier` nor `driverId`, the code read from the answer, and three new steps: a second sign-up, `me`, and the rental of another. It is run on `main` before being changed (the progress page says that nobody ran it since #28), and the difference is read line by line |
| `MotorcycleRental/docs/Guia_API.md` | One driver only, because the local stack has one test driver. The sign-ups of the other two and the refusals that need them (category B, motorcycle already rented) become a sentence. New: `me`, the second sign-up (409), the list of an unknown id (404). `run-guide.mjs` does not change |
| `perf/response-time.js`, `perf/README.md` | Each iteration signs up a driver, so each needs a person: the script asks the test issuer for a token for each iteration, by an address in `ISSUER_URL`, in place of the two tokens. The workflow already cannot run it (PA-100), and is not touched |
| `docs/milestone-1/192-rental-creation-time/measure.mjs` | The same: a person for each pair, kept in its file. `CLAUDE.md` names it as the way to count trips |
| `docs/milestone-1/162-migration-identity/local-transition-test.sh` | The expected number of migrations goes from 9 to 10 (the cloud guide asks for it) |
| `MotorcycleRental/client-agent/` | None: the charter asks for one driver and gives no field; the agent reads the document |
| `MotorcycleRental/smoke-test.sh`, `get-token.sh` | None: they do not touch a driver |
| `checks.sh` of #27 and #28, `container-check.sh` of #180, `measure.mjs` of #212 | None: records of closed issues |

## Pages that change

| Page | What |
|---|---|
| `docs/system-use-cases.md` | **No label moves** (see below). SUC-08: steps 1 and 2; E4 is rewritten in place (an identifier sent by a client of before is ignored, and the sign-up goes on); E5 stops being planned and gains its sentence. SUC-09: `me` in the endpoints and in step 1; A1 with the code the platform made; E1 with another's. SUC-10, 14, 15: another's in their 404. SUC-12: E3 is rewritten in place (a `driverId` sent by a client of before is ignored, and the rental is of who signed in); E13 stops being planned and gains its sentence. SUC-13: A2 and E2. The preconditions and the rule BR-22 stop saying "planned (#29)". Section 9 loses the five rows of #29. Counts: 18 endpoints |
| `docs/functional-test-cases.md` | FT-029, 036, 037, 071 and 077 stop being planned. FT-035 (SUC-08 E4) and FT-061 (SUC-12 E3) keep their flows and say what the field sent does now: 201, and it is ignored. FT-038, 040, 046, 074, 076, 085 and 097: the code and the record of another. The tables of tests, of statuses and of issues, and the counts |
| `docs/process.md`, `docs/process/build.mjs` | BR-22 applied, with its code; divergence 7 closed; 21 rules point to code and 1 is not applied. The models of the sign-up and of the start of a rental are rebuilt |
| `docs/architecture.md` | The column and the index; the endpoint `me`; the line "Any driver who signed in reads and changes the record and the rentals of another one" leaves |
| `docs/architecture-target.md` | The sentence that names #29 |
| `docs/requirements-specification.md` | FR-31 met; FR-10, FR-12 and FR-17 with their references; DR-02 with the person and who makes the identifier |
| `docs/risk-analysis.md` | RK-01: what is left is the document (TM-02) and the published environment (#30). New **RK-60**: a driver left with no person cannot act, and the motorcycle of their active rental stays rented. Counts |
| `docs/threat-model.md` | The answers 5 to 9; TM-01, TM-03 and TM-06 treated, with their tests; TM-02 as the owner decides; RK-60 in the list of risks with no threat; counts |
| `docs/test-plan.md` | The row of RK-01 |
| `docs/adr/0003...`, `docs/adr/0009...` | A dated addition to each: the tie, and the caller in the scope |
| `docs/prototype/README.md`, `docs/prototype/states.js` | Only the notes "Not decided: #29" and "planned in #29", and the mark of the two sentences, from `(screen)` to `(A)`, because the API now says them. The screens and the flow of each state stay |
| `docs/ui-test-cases.md` | The notes of #29 leave, together with the ones of the prototype, because its checker compares the two: the introductions of the sign-up and of the registration (lines 83 and 115), UT-035 and UT-067 (lines 94 and 154), whose sentences are now the ones of the API. UT-034 stays not automated, and its note says that the API ignores the identifier. No case and no count changes |
| `README.md`, `CLAUDE.md` | What the API does with who signed in; the migrations and tests counted again; a pattern: an endpoint that takes an id receives the `Caller` and has a row in `CrossDriverTests` |
| `docs/guide/testing.md` | How a test gets a second person; the way out of PA-103, as a hurdle |
| `docs/milestones.md`, `docs/roadmap.md`, `docs/roadmap.html`, `docs/milestone-2/README.md`, `docs/milestone-2/roadmap-andamento.md` | D207, D211 to D214; #29 closed; T67; PA-92 done; PA-97 narrowed; PA-103 and PA-106. In `roadmap-andamento.md`, two lines left behind are also corrected: T64 (#28) is done (PR 319), and not in review; the baseline in the header is 606 unit and 616 integration, and not 598 and 540 |

**Why no label moves.** SUC-08 E5 and SUC-12 E13 are cited by the functional cases, the prototype, the UI test cases and the records of #85 to #87. The checker of the use cases asks for labels with no gap, so removing E4 or E3 would move the ones after it. A label that moved would still exist and mean something else, and no checker sees that. So the two flows that end are rewritten in place, and say what happens now to a client that sends the old field. They sit among the exceptions and refuse nothing; the text says so.

The sentence "Identifier already exists" stays in `UniqueViolations`, because the index stays. The state `signup-identifier-exists` of the prototype, which quotes it, stays true to the code.

After the edits, all the checkers run: artifacts, references (the lines of the services and controllers move), roadmap, plan, and the ones of #84 to #88. The numbers written are the ones they print. The checker of #86 refuses a page that calls #29 open once the roadmap shows it closed, so the pages and the roadmap change in the same commit.

## Decisions for the owner

None of them stops the work: the plan follows the recommended option.

**PA-103. What to do with the drivers that have no person.** They are the ones stored before this issue, and the ones whose account was erased at the provider and made again. The second happens on the local stack: the `sub` of a person is stable while the database of Keycloak exists, but the test people have no fixed id in the realm file. Erasing only the realm, or only the database `keycloak`, gives them another `sub` and leaves their drivers behind; erasing everything with one command does not. If one has an active rental, nobody can return it through the API, and the motorcycle stays rented.

| Option | Good | Bad |
|---|---|---|
| **Leave them, with a documented command (recommended)** | No code. Only invented local data exists, and the published environment is off. The command writes the `sub` of a person in the driver, by SQL, by who runs the stack | By hand. If the platform had real drivers, it would not be enough |
| The person claims the driver by sending the same documents | Nobody works by hand | Whoever knows two numbers takes the record and the rental: it is TM-02 made worse |
| An endpoint for the administrator to tie or to return | Works for real people | A new rule and a new power, and D198 says the administrator does not act for a driver. An issue of its own |
| Erase them | Simple | Loses rentals, and erasing data is asked first |

**PA-106. TM-02: nothing shows that a document belongs to who sends it.** Somebody with an account can register with the numbers of another person, who is then refused. It cannot be closed with what the platform has.

| Option | Good | Bad |
|---|---|---|
| **Accept it while the people are invented (recommended)** | True to what the project is. The state of TM-02 becomes "accepted", with the condition written: it is opened again before real people use the platform | The threat exists |
| The administrator approves each driver before the first rental | Somebody looks at the photo | A new state, a screen and work. An issue of its own, after #24 and #57 |
| An outside service checks the number | The strongest | Cost, contract and personal data sent out |

Until the answer, TM-02 stays "open" and points to PA-106.

## Not confirmed

The first version of this plan had eleven points about the database and the libraries. The research confirmed the others in official sources (PostgreSQL 16, EF Core 10.0.16, the Npgsql provider 10.0.4, Keycloak 26.8.4), and what it found is in the text above. Two are left:

1. PostgreSQL: which index is named when one row breaks several. By the order of creation it is probably the one of the licence number. The plan does not depend on it: step 13 proves the sentence with equal documents.
2. Npgsql: what the database does with an insert that was waiting, when the time limit ends and the cancel does not reach it (S19). The client gets the 500, and the index keeps one driver at most.
