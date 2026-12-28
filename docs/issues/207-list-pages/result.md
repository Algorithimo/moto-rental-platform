# Issue #207: result

The three lists (motorcycles, available motorcycles, rentals of a driver) now answer pages, with the parameters, the
defaults, the maximum, the refusals and the form of the notifications. The count and the cut are done by the database.

## Proof of the criteria

| Criterion | Proof |
|---|---|
| Each list seen failing first | `evidence/01-red-more-than-a-page.txt`; then by list in `02` (motorcycles), `03` (rentals) and `04` (available) |
| Default page and total; past the end; invalid page; filter by plate; every row once | `ListPagesTests` |
| Rented motorcycles in no page | `A_rented_motorcycle_is_in_no_page_of_the_available_ones`, `A_motorcycle_rented_between_the_count_and_the_page_is_not_listed` |
| No query without a limit | `Each_list_makes_these_trips_and_none_reads_rows_without_a_limit` |
| Each test seen failing by the change of the plan | `evidence/05-deliberate-breaks.txt` |
| Only the form of the answers differs | `evidence/06-characterization.txt`: rows, schema and the start with no broker identical |
| Suite and pages | `evidence/07-suite-and-checks.txt`: 475 unit and 430 integration pass |
| Public URL | `evidence/08-public-url.txt` (2026-12-28): in each of the three lists, pages 1 and 2 of size 1, a page past the end empty with the total, `page=0` and `pageSize=101` 400 by field; a plate just registered found with total 1; a motorcycle just rented in no page of the available ones; a driver with two rentals |

## What differs from the plan

- One test more: `The_rentals_of_a_driver_come_newest_first`, because the walk with equal instants does not prove the first
  key of the order.
- Another: `With_nothing_stored_the_list_is_empty_with_a_total_of_zero`, scenario 3 apart from test 2.
- The "seen red" of tests 2 to 9 before the code is by the form of the old answer; the change of the last column of the plan
  was applied afterwards, in `evidence/05`.
- The simplification was reviewed by the coder alone, without the four agents of the skill.

## Learned

- A script that moves only the `path:line` references leaves the second numbers ("line N") behind, and the checker stays green because the lines exist: the review found three.

## Left as it is

- A page past the end costs one statement and any other two, so the motorcycles and the rentals make one trip more (D123).
- A rental created between two pages can show a rental twice; only a cursor avoids it, out of scope.
- At the published API, with 287 motorcycles, the server took a median of 46 to 56 ms for a list (`evidence/08`). No measurement compares with it: the one of #018 (`../018-managed-postgres/evidence/04-pipeline-and-running.txt`, 470 ms) is of the side of the client with the table almost empty, so the cost of the second statement alone (D123) is not known. The response time workflow (run 52228498994) met every target; it does not measure the lists.
