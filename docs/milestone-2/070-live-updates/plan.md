# Plan of #70, step 1: the screens ask again

Approach: bdd+tdd

Issue: [#70](https://github.com/Algorithimo/moto-rental-platform/issues/70). Written on 2027-01-02 against `f7d4845`. Short code paths start at `web/src/app/`.

**This plan is step 1 only** (the note of the issue "in two steps"; [ADR 0012](../../adr/0012-payment-events-and-live-updates.md), its change of 2026-12-30; PA-105): three screens read the state again every 5 s, with no live channel. Step 2, with the channel of #69 and the reserve of 60 s, is not here, so the issue stays open.

## Practice

BDD and TDD, specification by example. The label is right: a person sees the change, with many cases. The cases are the approved ones: UT-024, UT-026, UT-055, UT-056, UT-076, UT-092, UT-099 to UT-102 of the [UI test cases](../../ui-test-cases.md); FT-028, FT-052, FT-105 to FT-107, FT-115, FT-116 of the [functional test cases](../../functional-test-cases.md). The sentences and the drawing are the ones of the [prototype](../../prototype/states.js) (`payment-*`, `available-changed`, `available-reconnecting`, `notifications-new`, `notifications-reconnecting`, `return-done`, `rental-completed`) and its [styles](../../prototype/style.css).

**No C# changes.** The API gives all of it: `paymentStatus` of a rental (#68) is `Waiting`, `Paid`, `Refused`, or null while the rental is active and in one returned before #320.

The tests are written as one group, all red, and then the code. The tests read the screens by their address and text and import nothing that does not exist, so each one fails for its own reason and not because the project does not compile.

### How it will be

| Where | What changes |
|---|---|
| `api/api-client.ts` | `Rental` gains `paymentStatus: 'Waiting' \| 'Paid' \| 'Refused' \| null`. No new request |
| `api/ask-again.ts` (new) | The one place that asks again (below) |
| `rental/payment.ts` (new), route `rentals/:id/payment`, role driver | The screen of the payment, on `oneRental`, as `rental/rental.ts` |
| `rental/return.ts` | Done says "Returned. R$ 114.00. The charge was asked for"; the action is the link "Follow the payment"; after 3 s it goes there by itself |
| `rental/rental.ts` | A returned rental says how its payment is |
| `rental/available.ts`, `notifications/notification-list.ts` | Ask again, and say what changed |
| `web/src/styles.css` | `.news`, `.amount`, `.simulated` from the prototype |

The helper, which is the only thing with no model in the code:

```ts
/** From one answer to the next question. A choice of step 1 (PA-105), not measured. */
const ASK_EVERY = 5_000;

/** Asks again for as long as the screen listens. A question that brings nothing only tells it, and the next one is asked. */
export function askAgain<T>(question: () => Observable<T>, stopped: WritableSignal<boolean>): Observable<T> {
  return timer(ASK_EVERY).pipe(
    switchMap(question),
    tap(() => stopped.set(false)),
    catchError(() => {
      stopped.set(true);
      return EMPTY;
    }),
    repeat(),
  );
}
```

- It starts only after a first read that was shown, and a new read of the person (another page, "Try again", "Look again") cancels it: an old answer never falls over a newer page. `available.ts` has the pattern (`running`); the list of notifications gains it.
- It draws over what is there: no "Loading", no focus moved, the plan marked stays, and the cards and rows that stay keep their element (`track` by id, as today).
- 401 and 403 are of the interceptor, as in every read.

**The payment**, title "Payment of the rental", focus on the title when it opens (`focusAfterRender`), and, under the message, the amount (`finalAmount`, class `amount`) and "Simulated payment: no real money moves" (class `simulated`):

| State | Message | Action |
|---|---|---|
| `Waiting` | busy: "Waiting for payment" | none |
| `Waiting`, last question with no answer | bad: "Live updates stopped. Reconnecting; the state will be read again" | none |
| `Waiting`, 60 s after the first read | bad: "The confirmation has not arrived. The rental stays waiting for payment" | none |
| `Paid` | good: "Payment confirmed" | "See the rental" (second) |
| `Refused` | bad: "Payment refused" | "See the rental" (second) |
| null | only the paragraph "No charge was asked for this rental", with no amount and no "Simulated payment" | "See the rental" (second) |
| reading, not found, failed read | as `rental/rental.ts`, with the title of this screen | the same |

"Stopped" is said before "late". It asks while the state is `Waiting` or `Refused`: a good event may still pay a refused one (ADR 0012), and also after "late". `Paid` and null are for good, and end the questions.

**One rental** (`rental/rental.ts`), only when it is not active, between the facts and the actions: `Paid`, good "Payment confirmed"; `Refused`, bad "Payment refused"; `Waiting`, the paragraph "Waiting for payment" (`p.payment`) and, before "Back to my rentals", the main link "Follow the payment"; null, nothing. This screen does not ask again: the one of the payment does.

**The free motorcycles** (`rental/available.ts`): each question reads only the page of motorcycles shown, and not the plans: 12 requests a minute, as the ADR counts. Messages go between "The rental starts" and the plans.

- Bad "Live updates stopped. Reconnecting" while the last question had no answer.
- News (class `news`, role `status`, mark `i`) "DEF4G56 was just rented and left the list"; of two, "DEF4G56 and XYZ9K87 were just rented and left the list"; of three, with commas and "and". It stays while the page does not change; a question that brings another page writes it again or takes it away; a read of the person takes it away.
- A motorcycle that is not on the page may only have moved to the page before or after, because another came or went. It is said only of one that surely left: on a page after the first, one that stayed is before it; and one that stayed is after it, or this is the last page.
- When the page shown no longer exists, the last one that exists is read, as today. When none is free, "No motorcycle is free now", and it goes on asking.

**The notifications**: good "1 new notification" ("2 new notifications"), over the table, counting since the last read of the person (`total` of now less `total` of then); nothing when it is 0 or less. Bad "Live updates stopped. Reconnecting", over the list, also over the empty one. Both go between the paragraph and the list.

### Decisions

Under the standing instruction; they go to [milestones](../../milestones.md) with the version that is merged.

| Id | Decision | Why, and what was not chosen |
|---|---|---|
| D327 | The 5 s are a constant of one file, counted from the answer and not from the question, and the late is 60 s from the opening of the screen | One question at a time, also when the API is slow. Not chosen: a setting of `/config.json`, which nobody needs to change by environment today; `interval`, which piles up questions. 60 s is past three repeats of the provider (5, 10 and 20 s apart), and the API gives no time of the return to count from |
| D328 | The payment has an address of its own, and the return goes to it in its place in the history | The page can be reloaded and reached from the rental (the story of the ADR: "I find its state when I come back"), and "Back" does not end in "Rental is not active". Not chosen: one more state of the return |
| D329 | "Live updates stopped. Reconnecting" is said when a question has no answer | In step 1 the dropped connection is the question that fails; step 2 adds the channel to the same sentence |

## Alternatives considered

- **`tdd` alone**: the lost connection, the late confirmation and the motorcycle that only changed page are behaviours of a person, and would stay implicit.
- **One test at a time**, the rule of the repository: each test is seen failing against the code before it. Here the group is approved by the owner; what is lost is that the design does not grow with the tests, so this plan fixes the shape before.
- **The channel first**: the owner chose the two steps (PA-105).

## Behaviour (BDD)

R1: returned on 14 June 2030, R$ 114.00. The list has ABC1D23, DEF4G56, XYZ9K87, BRA2E19, JKL1234 and, on page 2, MNO5P67.

**Payment**

1. Given R1 was just returned, when 3 s pass, or D1 presses "Follow the payment", then the screen of the payment is open (UT-092). Given D1 left the screen before, nothing opens.
2. Given R1 waits, when the provider confirms, then at the next question, 5 s after the last answer, "Payment confirmed" and "See the rental" are there with no reload, and nothing else is asked (UT-099, UT-100, FT-105).
3. Given a question has no answer, or an error, then the amount stays with "Live updates stopped. Reconnecting; the state will be read again"; when the next one is answered, the state of now is there, paid or waiting (UT-101, FT-106).
4. Given 60 s with no confirmation, then the screen says that it has not arrived, and goes on asking; a confirmation after that is shown (UT-102, FT-107).
5. Given the charge is refused, then "Payment refused" and "See the rental"; if it is paid later, "Payment confirmed".
6. Given a rental with no payment, then "No charge was asked for this rental", and nothing is asked again.
7. Given R1 is opened later, then paid, waiting or refused is said, and from waiting D1 reaches the screen of the payment (UT-076). Nothing of it stops D1 from renting again (PA-104).

**Motorcycles**

8. Given page 1, when another driver rents DEF4G56, then it leaves, MNO5P67 enters, "DEF4G56 was just rented and left the list" and "Page 1 of 1, 5 motorcycles", with the plan marked as it was (UT-055, FT-052, FT-115); when it is free again, it is back and the sentence goes away.
9. Given page 1, when a motorcycle comes in before and JKL1234 goes to page 2, then nothing says that JKL1234 was rented. Given page 2 of three and its first one goes to page 1, the same.
10. Given page 2 with MNO5P67 alone, when the list has one page, then page 1 is shown.
    - Given page 1 then has no answer, then the list stays with "Live updates stopped. Reconnecting", and the next question, 5 s later, shows page 1 (found by the review: the list gave way to the error, and nothing was asked any more).
11. Given the last free one is rented, then "No motorcycle is free now"; when one is free, it is there by itself.
12. Given a question has no answer, then the list stays with "Live updates stopped. Reconnecting"; the next answer takes it away and shows the list of now (UT-056, FT-116).
13. Given a question under way, when the driver turns the page, then it is cancelled.

**Notifications**

14. Given two stored, when PQR2S34 is stored, then it is on top with "1 new notification"; one more, "2 new notifications"; another page takes the sentence away (UT-024, FT-028). The same from the empty list.
15. As 12, on this list (UT-026). As 13, on this list.

**Every one**

16. Given the screen is left, between questions or during one, then nothing is asked any more and the one under way is cancelled.
17. Given the first read failed, then nothing is asked before "Try again".
18. Given a question takes long, then no second one leaves beside it; after 30 s with no answer (`LIMIT` of `api/api-client.ts`) it ends as one with no answer, and 5 s later the next one leaves.

## Test plan (TDD)

Component tests (Vitest, `HttpTestingController`, `vi.useFakeTimers`), by the address and the text. Fixtures are the real answers of `rental/testing.ts`, `api/testing.ts` and the specs, with the state changed. Each UT number in a plain `it`.

| # | Test | Scenarios | File |
|---|---|---|---|
| 1 | role driver; loading, not found, failed read and "Try again" under the title of the payment; focus on the title | table | `rental/payment.spec.ts` (new) |
| 2 | UT-099 waiting, with the amount and the sentence of the simulation, and nothing asked before 5 s | 2 | same |
| 3 | UT-100 confirmed at the next question; nothing asked after | 2 | same |
| 4 | UT-101 no answer and a 500, then the state of now; paid, and waiting | 3 | same |
| 5 | UT-102 at 60 s, still asking, then confirmed | 4 | same |
| 6 | refused, then paid; no payment | 5, 6 | same |
| 7 | leaves between questions, and during one; no second question beside a slow one, which ends after 30 s | 16, 18 | same |
| 8 | UT-092: the sentence, the link, 3 s, and left before; the tests of today that say otherwise change | 1 | `rental/return.spec.ts` |
| 9 | UT-076: paid, waiting with its link, refused, none, and an active one; asks nothing again | 7 | `rental/rental.spec.ts` |
| 10 | UT-055: left and said, the plan kept; back; two at once | 8 | `rental/available.spec.ts` |
| 11 | moved to the page after, and to the page before: not said | 9 | same |
| 12 | the page that is gone; the last free one, and one free again | 10, 11 | same |
| 12b | the page that is gone, and the read of the last page fails: the list stays, the sentence is said, and the next question brings page 1 | 10 | same |
| 13 | UT-056; the page turned during a question; left; a first read that failed; the plans not asked again | 12, 13, 16, 17 | same |
| 14 | UT-024: one, two, another page, from the empty list | 14 | `notifications/notification-list.spec.ts` |
| 15 | UT-026; the page turned during a question; left; a first read that failed | 15 to 17 | same |

Order of the code: the helper with the payment (1 to 7), the return, the rental, the motorcycles, the notifications.

### Checks with the stack, in the disposable copy

Written on 2027-01-02, when the owner chose this version for `main`. The copy is the one of `docs/milestone-2/028-api-authorization/evidence/local-copy.sh`, made from a commit; no `.env` of the machine is read.

1. `MotorcycleRental/end-to-end.sh` also starts `payment-simulator`, which confirms 10 s after the charge in this run and 2 s as before anywhere else: with 2 s, a charge can be paid before the screen opens by itself, 3 s after the return, and "Waiting for payment" is never seen. The seconds come from a variable that the Compose file reads, with 2 as its default.
2. `web/e2e/happy-path.spec.ts`: the notification shows with no change of screen; after "Returned. R$ 114.00" the payment opens by itself (UT-092), with "Waiting for payment", the amount and the sentence of the simulation (UT-099), then "Payment confirmed" (UT-100), all with no reload; what the return tells is read after that, in the rental. The plans are read by role and label, not by the classes `.plan .days` and `.plan .sum`, as the plan of #38 asked.
3. `evidence/browser.mjs`, two sessions: a motorcycle rented by another driver leaves the list and is back when returned (UT-055, FT-052, FT-115); the API stops and comes back with each of the three screens open (UT-026, UT-056, UT-101, FT-106, FT-116); the keyboard focus when the card that has it leaves; the console has no error of ours.
4. `evidence/measure.mjs`: for each of the three screens, at least 30 changes, the time from the change stored to the screen showing it (median and slowest), and the requests a minute of one open screen. Changes leave at random moments, so that they do not follow the rhythm of the questions. The machine and the command are told. Expected: a median near 2.5 s, a slowest a little over 5 s, at most 12 requests a minute.

## Decisions for the owner

- **PA-169**: "Payment refused" and "No charge was asked for this rental" are not in the prototype. Recommended, and planned so: these sentences, since ADR 0012 names the state and the prototype does not draw it.
- **PA-170**: a screen that asks renews the token of who left it open, so the session does not end by being idle while it is open. Recommended: accept it, because it is what "ask while it is open" means. Other: stop asking while the page is hidden.
