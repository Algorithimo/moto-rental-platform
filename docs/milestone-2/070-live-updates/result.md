# Result of #70, step 1: the screens ask again

Written on 2027-01-02, by [the plan](plan.md). Step 2, with the live channel of #69 and the reading every 60 s as a reserve, is not here, so the issue stays open.

## What was done

- `api/ask-again.ts` asks a question again 5 s after each answer, and tells when one brought nothing. The payment, the free motorcycles and the notifications use it.
- `/rentals/:id/payment` says how the charge of a return is: waiting, paid, refused, not asked for, late after 60 s, or not updating (`rental/payment.ts`).
- The return says that the charge was asked for, and goes to the payment after 3 s or by its link, in its own place in the history.
- A returned rental says how its payment is, and leads to it while it waits.
- The list of free motorcycles changes by itself and names the ones that surely left. The notifications change by themselves and count the new ones.
- No C# changed.

## The criteria

The criteria are the ones of the text of [the issue](https://github.com/Algorithimo/moto-rental-platform/issues/70). Everything run on a stack was run on 2027-01-02, on a disposable copy of the local Compose stack made from commit `0788b92a`.

| Criterion | State | Proof |
|---|---|---|
| After a return, the payment shows as confirmed without a reload | met | end-to-end test ([output](evidence/e2e.txt)) |
| A motorcycle rented in another session leaves the list of the first one without a reload | met | [browser check](evidence/browser.txt): the other driver rents by the API |
| A new notification appears in the list of the administrator without a reload | met | [browser check](evidence/browser.txt), end-to-end test |
| After a dropped connection the screen comes back and shows the current state | met for step 1, where the drop is the API stopped and started again | [browser check](evidence/browser.txt), with the three screens open; the reconnection of the channel is of step 2 |
| Component tests cover the scenarios, the end-to-end test covers the confirmation, verified on the local Compose stack | met | 522 tests of `web/` with lint and build ([gate](evidence/gate.txt)), 2 end-to-end tests |
| With no live channel, the three screens show the change by asking | met | [browser check](evidence/browser.txt), [measurement](evidence/measure.txt) |
| With the channel connected and one notice lost, the next question of the reserve shows the change | not started: step 2 | none |
| For each step, the time to the screen and the requests a minute are measured and the two compared | in part: step 1 is measured; step 2 and the comparison are of step 2 | [measurement](evidence/measure.txt) |

UT-024, UT-026, UT-055, UT-056, UT-076, UT-092 and UT-099 to UT-102 have component tests; UT-099 and UT-100 are in the end-to-end test. Of the functional cases, FT-107 (the late confirmation) and the refused charge are proved by component tests only: no stack was made to wait the 60 s or to refuse.

## The measurement of step 1

Measured locally, not in a published environment. `node docs/milestone-2/070-live-updates/evidence/measure.mjs <folder of the copy>`, on an AMD Ryzen 5 5600 (12 threads), 32 GB, Windows 11 Pro, Node 24.12.0; the three screens at the same time.

| Screen | Changes | Median | Slowest | Requests of the API a minute, one open screen |
|---|---|---|---|---|
| Notifications | 35 | 2346 ms | 5025 ms | 11 |
| Free motorcycles | 35 | 2765 ms | 4867 ms | 12 |
| Payment | 36 | 2060 ms | 4980 ms | 12 |

The changes were written by SQL, with no worker and no payment provider: a notification inserted, a free motorcycle deleted, and the payment turned between Waiting and Refused (three tabs, one rental each). The time goes from the answer of `psql` to the change seen in the page, on the clock of one machine; a write took at most 375 ms, so a time may be shorter than the real one by up to that. No preflight was counted in the minute, because the API lets the browser keep it for 10 minutes.

## What was found

- The review found a defect: when the page of motorcycles shown was gone and the read of the last one failed, the list gave way to the error and nothing was asked any more. Test 12b reproduced it ([red](evidence/12b-red.txt)); now the last page is asked inside the question.
- The first run of the scripts had two errors of their own: an event type that does not exist in an insert, and the higher limit of requests written twice into a copy used again.
- When the card that has the keyboard focus leaves the list, the focus goes to the page, and the next Tab reaches the button of the neighbouring card.

## What differs from the plan

- The plan forgot `auth/guards.spec.ts`, which compares the addresses of the driver with the routes. The new address made three of its tests fail, and it was added to the list.
- The second session of `browser.mjs` is the second driver acting by the API, not a second browser.
- In the end-to-end test the days used are still read on the screen of the return, before it leaves: the screen of the rental does not show them.

## How the practice worked

BDD and TDD, with the tests written as one group, all red, and then the code, as the owner approved for this step. Four versions of the step were built, and the owner chose this one to go to `main`.

- A test that only says that something does not happen passes with no code. Each one was joined to something that does happen.
- The group did not foresee the test of the routes above: it showed only when the route existed.
- The tests do not see the shape of the code. A reading of the difference after they passed found two subscriptions where one is enough, in both lists, and a count of notifications written by hand that the page can derive.

## Left for later

- Step 2, with the channel of #69 and the reading every 60 s as a reserve, and its measurement.
- PA-169 and PA-170 wait for the owner; both are built as recommended.
- The observations of the review, in [the progress page](../roadmap-andamento.md).
