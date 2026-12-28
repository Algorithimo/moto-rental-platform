# Issue #207: plan

Approach: bdd+tdd

The label fits: what a client receives changes in three lists, with several cases. Decisions below were taken by the
recommended option, without waiting for an approval (`CLAUDE.md`, "Working in a loop").

## Today

| List | Answer in `data` | Order | Trips to the database |
|---|---|---|---|
| `GET /api/admin/motorcycles` | `motorcycles`, `totalCount` | plate, which is unique | 1 |
| `GET /api/motorcycles/available` | `motorcycles`, `totalCount` | model alone: ties | 2: the ids of every active rental, then the motorcycles |
| `GET /api/rentals/driver/{driverId}` | a plain array | time of creation alone: ties | 1, joined with the motorcycle, which the answer does not use (`RentalMappingExtensions.cs`) |

None of the queries has a limit (`MotorcycleRepository.cs:39` and `:58`, `RentalRepository.cs:24`). The notifications have:
`MotorcycleEventRepository.GetPageNewestFirstAsync` counts, answers an empty page when it is past the end, and otherwise
reads the page.

## Practice

Behaviour by example, then tests first against the real database. The question of the issue: **yes, the scenarios of #20 are
reused**, as one test class whose theories run against the three lists. `NotificationListingTests` stays as it is and guards
the code that becomes shared.

## Design

1. **One answer.** `PagedResult<T>` (`DTOs/Common`, used by nothing today) gets the fields of the notifications, `items`,
   `page`, `pageSize`, `total`, and loses its calculated ones. The three lists and the notifications answer it;
   `MotorcycleListResponse` and `NotificationListResponse` are removed. The JSON of the notifications does not change. The old
   names (`motorcycles`, `totalCount`) are not kept beside the new ones: no screen reads them yet.
2. **One request.** `ListNotificationsRequest` and its validator are renamed `PageRequest` (to `DTOs/Common`) and
   `PageRequestValidator`: same defaults (1 and 20), maximum (100) and sentences. `DocumentFacts` reads the maximum from it.
   `MotorcycleService` and `RentalService` receive the validator in the constructor, as `NotificationService` does.
3. **One way to cut a page.** The body of `GetPageNewestFirstAsync` becomes an extension of `Infrastructure/Repositories`,
   used by the four lists. It takes an `IOrderedQueryable<T>`, so a list with no order does not compile. It keeps the
   calculation of the offset in `long`, the early answer past the end and the read with no tracking.
4. **The three queries**, each returning the items and the total as the one of the notifications does:
   - motorcycles: the filter by plate of today, by plate;
   - available: no active rental, asked inside the same statement and not from a list of ids; by model, then plate. The plate
     is unique and means something to who reads the list, which an id does not;
   - rentals of a driver: newest first, then by id, as the notifications; without the join with the motorcycle.
5. **Mistakes together.** In the list of motorcycles, a plate that is not accepted and a wrong page are told in one answer.
6. **The document.** The three actions gain `page` and `pageSize`, described as in `NotificationsController`; the available
   list now declares 400.

No migration: the filter of the driver has `IX_Rentals_DriverId_Status`, the active rental has its unique partial index, and
the plate has a unique index.

### Trips after the change

| List | Before | After | Past the end, or empty |
|---|---|---|---|
| Motorcycles | 1 | 2 | 1 |
| Available | 2 | 2 | 1 |
| Rentals of a driver | 1 | 2 | 1 |

One more trip, about 14 ms at the published API, for the motorcycles and for the rentals. Accepted; see the alternatives.

## Alternatives considered

| Option | Why not |
|---|---|
| The total in the same statement as the page, so one trip | A page past the end has no row to carry the total and needs a second statement anyway; it is a second way to page beside the one of the notifications. It saves about 14 ms on two lists. Worth taking if a screen shows the need: it changes one place, the extension |
| Paging by cursor | Out of scope. It would keep a walk stable while rows are added, but has no total and no page number |
| An answer type for each list | Three copies of the same four fields, free to diverge |
| Keep the name `ListNotificationsRequest` for all | Fewer lines changed, and a name that is false in three of four uses |
| A page only on the motorcycles of the available list | The issue says why: the ids of the active rentals would still be read without a limit |
| Unit tests with fakes for the three lists | The filter, the order and the cut are done by the database; a fake would test itself |

The count still visits every row that matches, inside the database. The total is required, so this stays; what is bounded is
what is read, held in memory and answered.

## Behaviour (BDD)

"Each list" means the three. The rows of the scenarios are motorcycles, available motorcycles, or rentals of driver DRV-001.

1. **More rows than the largest page.** Given 101 rows, when each list is asked with `page=1&pageSize=100`, then it answers
   100 rows. Today it answers 101.
2. **No parameters.** Given 101 rows, when each list is asked with no parameters, then it answers the first 20, `page` 1,
   `pageSize` 20 and `total` 101.
3. **Nothing stored.** When each list is asked, then 200 with an empty list and `total` 0. For the rentals this is also the
   answer for a driver that does not exist, as today.
4. **Walking the pages.** Given 5 rows, all of the model "Model A" or all created at the same instant, stored out of order,
   when pages 1, 2 and 3 of size 2 are read, then they have 2, 2 and 1 rows, every row once, in the order of the list, and
   `total` 5 in each.
5. **Past the end.** Given 2 rows, when page 2 of size 20 or page 2147483647 of size 100 is asked, then 200 with an empty
   list and `total` 2.
6. **Invalid page.** Page 0 or -1 is refused with 400, field `page`, "Page must be at least 1". Size 0, -5 or 101 with 400,
   field `pageSize`, "Page size must be between 1 and 100". Both wrong: both told.
7. **Filter by plate with pages.** Given ABC1D21, ABC1D22, ABC1D23 and XYZ9K87, when `plate=abc&page=2&pageSize=2` is
   asked, then ABC1D23 alone, with `total` 3.
8. **Wrong plate and wrong page.** When `plate=%00&page=0` is asked, then 400 with the fields `plate` and `page` together.
9. **Rented motorcycles are in no page.** Given 5 motorcycles and the second and the fourth rented, when the pages of size 2
   of the available ones are walked, then the other three appear once, `total` is 3, and the rented ones are in no page. One
   that was returned is listed again.

The plan adds no lock, transaction, retry, time limit, queue or cache. What it leans on is **two statements with no
transaction**, the count and the page:

10. **Another request between the two.** Given 3 available motorcycles, when the second is rented after the count and before
    the page, then the answer is 200 with the other two and `total` 3, the count of a moment before. The rented one is not
    listed. The next request answers `total` 2. Nothing is stored by the list.
11. **The database fails at either of the two.** Then 500 in the shape of today, with no half page: the answer is written only
    after both. Nothing is stored; the client asks again.
12. **Rows that arrive between two pages.** A rental created after page 1 was read pushes the last rental of page 1 to the
    start of page 2, so that client sees it twice. This is how the notifications work today; only a cursor avoids it, and it is
    out of scope. "Every row once" (4) is about rows that do not change during the walk.

## Test plan (TDD)

#206 and #209 enter first: start from `main` after them. #206 may change what `Rental.ProcessReturn` asks, which the
preparation of test 1 calls.

New class `ListPagesTests` (integration, PostgreSQL in the container of `ApiFixture`, no broker). Each theory runs for the
three lists. Rows are stored through `OnDatabaseAsync` with the entities, not by 101 requests. A driver has one active rental
at a time, so each rental of the preparation is returned before the next is created. `SaveChanges` writes `CreatedAt`, so the
equal instants are set afterwards with `ExecuteUpdateAsync`.

| # | Test | Scenario | Level | Seen red by |
|---|---|---|---|---|
| 1 | `A_list_with_more_rows_than_the_largest_page_answers_one_page` | 1 | Integration | The code of today: 101 rows. It finds the array in either form of the answer, so that it fails by the number and not by a missing name. Output in `evidence/01-red-more-than-a-page.txt` **before any change** |
| 2 | `With_no_parameters_the_first_page_has_the_default_size_and_the_total` | 2, 3 | Integration | The form of today |
| 3 | `A_page_beyond_the_end_is_an_empty_list_with_the_total` | 5 | Integration | The form of today; then by an offset in `int` |
| 4 | `A_page_or_a_size_out_of_range_is_refused_with_the_sentences_of_the_notifications` | 6 | Integration | 200 today |
| 5 | `Walking_the_pages_returns_every_row_once_in_the_order_of_the_list` | 4 | Integration | Removing the second key of the order. It asserts the exact order, because without a tie-break the database may still return every row once by luck |
| 6 | `The_filter_by_plate_works_with_pages_and_its_total_counts_what_it_found` | 7 | Integration | Counting before the filter |
| 7 | `A_plate_that_is_not_accepted_and_a_wrong_page_are_told_together` | 8 | Integration | Returning at the first mistake |
| 8 | `A_rented_motorcycle_is_in_no_page_of_the_available_ones` | 9 | Integration | Removing the filter |
| 9 | `A_motorcycle_rented_between_the_count_and_the_page_is_not_listed` | 10 | Integration, host of its own with an interceptor that does the work of the other request before the statement with the limit, in the manner of `AnotherRequestBeforeTheSave` | Reading the rented ids first, as today |
| 10 | `Each_list_makes_these_trips_and_none_reads_rows_without_a_limit` | criterion 8 | Integration, `DatabaseTrips` on a host of its own | Removing the limit of one query; reading the ids first |

Test 10 asserts, for each list with 2 rows, exactly two trips, and that each statement is a count or has a limit.
`DatabaseTrips` keeps only the verb and the tables, so it also gives the texts it saw; `RentalCreationTripsTests` does not
change.

Scenario 11 has its test today: `ErrorStatusTests.With_the_database_unreachable_a_list_and_a_read_by_id_answer_500_with_no_internal_detail`.
The exception of the second statement leaves the service by the same path. Scenario 12 is a limit that is stated, with no test.

Tests that change:

- `ListNotificationsRequestValidatorTests` is renamed with its class; same cases. `NotificationServiceTests`: names only.
- `ErrorKindTests`: the motorcycle and the rental services state `Validation` for page 0.
- `ApiDocumentTests`: the three rows become `items,page,pageSize,total`. `EveryEndpointTests`: the available list becomes
  `200,400,429`. A number in a wrong format (`page=a%00b`) is already asked of every query parameter there.
- `AvailableAndPlansTests` and `DatabaseAuthenticationTests` read `items` and `total`; what they prove does not change.
- `Fakes` and the constructions of the two services follow the new signatures.

### Order of the work

1. Test 1, red for the three; evidence; commit it with the code that makes it pass, never alone. A list that is not red is left
   as it is, with the evidence; if none is, the issue is closed.
2. The renames of the request and of the validator, and the extension extracted from the notifications: suite green, nothing
   perceived changes.
3. The list of motorcycles (tests 1 to 7), then the rentals, then the available ones (8 and 9), one commit each.
4. Test 10, the document tests, the texts.

### Texts

- `README.md`: the rows of the three lists, the line "Lista as motos" and one short paragraph with the form of a page.
- `MotorcycleRental/docs/Guia_API.md`: scenarios 2 and 11, with the parameters, the form and the two refusals.
- `CLAUDE.md`, "Patterns", one line: a list answers `PagedResult<T>`, takes `PageRequest`, and is cut by the extension, which
  asks for an order with no ties. The counts of tests in "Commands".
- `docs/requirements-specification.md`: FR-03, FR-15 and FR-27 say "in pages (#207)".
- `docs/risk-analysis.md`: no row describes a request whose cost grows with the table. A row is added, and its count and traces
  follow; run `node docs/tools/check-artifacts.mjs`.
- Lines move in files the pages cite: run `check-references.mjs` for `docs/diagnosis.md`, `docs/process.md` and
  `docs/requirements-specification.md`, and read the printed lines.

### Proof of each criterion

| Criterion | Proof |
|---|---|
| Each list seen failing first | Test 1, `evidence/01-red-more-than-a-page.txt` |
| Default page and total | Test 2 |
| Every row once, with ties | Test 5 |
| Past the end | Test 3 |
| Invalid page or size | Test 4, with the refusal read by `AssertInvalid` |
| Filter by plate | Tests 6 and 7 |
| Rented in no page | Tests 8 and 9 |
| No query without a limit | Test 10 |
| Characterization | Build, then `run.sh` on `main` and on the branch, and `diff`. Expected: only the steps "motorcycle: list", "motorcycle: filter by plate" and "rental: list of the driver", and in them only the form. Rows, schema and the start with no broker identical |
| Public URL | After the deploy, with `curl`: each list with no parameters, with `pageSize=1` for pages 1 and 2, past the end, `page=0` and `pageSize=101`; the filter by a plate just registered, `total` 1; a motorcycle just rented in no page of the available ones. The rentals need a driver with two: rent, return, rent |

Each test is also seen failing by the change of its last column; output in `evidence/`.

## Not confirmed

Taken from how the libraries usually behave, not read in this repository. Tests answer the four.

1. That EF Core turns "no active rental" inside the filter into one statement with a subquery, for the count and for the page
   (tests 9 and 10).
2. That the statements sent have `count(*)` and `LIMIT` in their text, which test 10 looks for.
3. That PostgreSQL orders `uuid` as the text of the id is ordered, which test 5 assumes for rentals of the same instant.
4. That the descriptions of a generic positional record reach the document. `ApiResponse<T>` is generic but not positional;
   `Every_operation_parameter_field_and_answer_is_described` tells.
