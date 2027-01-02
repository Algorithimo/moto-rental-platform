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

The proofs are component tests against a fake API. No browser and no Compose stack was run.

| Criterion | State | Proof |
|---|---|---|
| UT-099 to UT-102: the states of the payment | met by component tests; UT-099 and UT-100 end to end left for the merge | `rental/payment.spec.ts` |
| UT-092: the charge was asked for, and the payment opens by itself | met by component tests; end to end left for the merge | `rental/return.spec.ts` |
| UT-076: a returned rental says its payment | met by component tests | `rental/rental.spec.ts` |
| UT-055, UT-056: the free motorcycles change and say it | met by component tests | `rental/available.spec.ts` |
| UT-024, UT-026: the new notifications appear | met by component tests | `notifications/notification-list.spec.ts` |
| FT-028, FT-052, FT-105 to FT-107, FT-115, FT-116 on the running stack | left for the merge | none |
| The measurement of step 1 (ADR 0012) | left for the merge | none |

The paths of the tests start at `web/src/app/`. The text of the issue was not read for this page: the criteria are the cases that the plan lists.

## What differs from the plan

- The plan forgot `auth/guards.spec.ts`, which compares the addresses of the driver with the routes. The new address made three of its tests fail, and it was added to the list.

## How the practice worked

BDD and TDD, with the tests written as one group, all red, and then the code, as the owner approved for this step.

- A test that only says that something does not happen passes with no code. Each one was joined to something that does happen.
- The group did not foresee the test of the routes above: it showed only when the route existed.
- The tests do not see the shape of the code. A reading of the difference after they passed found two subscriptions where one is enough, in both lists, and a count of notifications written by hand that the page can derive.

## Left for later

- The end-to-end test: UT-099 and UT-100 in `web/e2e/happy-path.spec.ts`. Its line "Returned. R$ 114.00" changes: the checks after it are made on a screen that now leaves after 3 s.
- The check on the local Compose stack and the measurement of step 1, in `evidence/`.
- The records: UI and functional test cases, system use cases, milestones (D327 to D329), risks, roadmap and README.
- PA-169 and PA-170 wait for the owner; both are built as recommended.
- Step 2.
