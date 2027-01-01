# Plan of #34: Admin screen: notifications list

Approach: bdd+tdd

Issue: [#34](https://github.com/Algorithimo/moto-rental-platform/issues/34). Written on 2026-12-30 against `main` at `231b8a7`.

## Practice

**BDD + TDD, specification by example**, as labelled: the administrator sees something new, with a normal case, boundaries and errors. The examples were approved before: [UT-022, UT-023, UT-025 and UT-027](../../ui-test-cases.md), [FT-025 to FT-028](../../functional-test-cases.md) (the part of the screen) and the states `notifications-*` of the [prototype](../../prototype/README.md). Their text is not written here again: the scenarios below are the ones they leave open. Each becomes a component test, one at a time.

`/notifications` is today the stand-in `web/src/app/area/area.ts`. The API has all that is needed (`GET /api/admin/notifications`, newest first, in pages). **No C# file changes.** The screen is `web/src/app/notifications/`, a route of the shell, and follows the fleet of #33: `ApiClient`, `refusalOf`, the styles of the table, of the pager and of the messages, and `docs/tools/local-browser.mjs`. The pager and the sentence of a failed read, which the fleet has alone today, move to places that both lists use, with no change of what the fleet shows.

## Alternatives considered

- **`tdd` only**, with no scenarios: most of the behaviour is in the approved cases, but the three choices below are behaviour that a person sees and that no case says.
- **A browser test for each case** (Playwright in the pipeline): the end-to-end path is of #38; a new dependency now would be for one screen.
- **Characterization of the stand-in**: it is thrown away, so there is nothing to keep.

### Choices left open by the cases

| Number | Choice | Reason | Not chosen |
|---|---|---|---|
| D257 | "Stored at" is the day and the time of the computer of who reads, written as the prototype draws it: "9 June 2030, 16:20" | The API answers an instant in UTC, and the page has no setting of the time zone of the business. It is when something was stored, not a date of a rule | The zone of the business, which would need a new setting in `/config.json`; UTC, which a person has to convert |
| D258 | When the event kept with a notification cannot be read, the API answers no identifier, model and plate: each of the three cells says "Not available" | The row exists and the total counts it, so it is shown; an empty cell reads as a defect of the page | Hiding the row; a dash, which a screen reader may not say |
| D259 | The page has no button to read again: after a refresh of the browser the list is read again, as the criterion says. The pages are the ones of the fleet, with the size the API gives | The prototype draws no button, and what arrives by itself is of #69 and #70 | A "Refresh" button; asking the API again from time to time |

## Behaviour (BDD)

**S1. More than one page.** Given 22 notifications, when the administrator opens the screen, then the 20 newest are shown with "Page 1 of 2, 22 notifications" and "Previous" closed; "Next" shows the other two, with "Next" closed; "Previous" goes back.

**S2. One only.** Given one notification, then the pager says "Page 1 of 1, 1 notification".

**S3. An event that cannot be read (D258).** Given a notification with no identifier, model and plate, when the list is shown, then its row has the time and the year, and "Not available" three times.

**S4. No answer.** Given a connection that is lost, when the screen is opened, then it says "An error occurred while processing your request", and "Try again" reads the same page.

**S5. Left while loading.** Given the list being read, when the administrator goes to the motorcycles, then the read is cancelled.

**S6. After a refresh.** Given a motorcycle of 2024 just registered and its notification not stored yet, when the page is refreshed after it was stored, then it is the first of the list. Given a motorcycle of another year, then no notification of it appears.

## Test plan (TDD)

Component tests (Vitest, no network and no browser; the API is `HttpTestingController`, with answers in the form of a real one, envelope included), in this order, each seen failing first ([unit-red-green.txt](evidence/unit-red-green.txt)):

1. `UT-022 says that the notifications are being loaded`
2. `UT-023 shows when each was stored, plate, identifier, model and year, newest first`, reached by "See the notifications" after a registration (FT-025)
3. `UT-025 says that no notification is stored yet, with the way to register a motorcycle` (FT-026)
4. `UT-027 shows the error of the API and reads the list again`, and S4
5. `shows 20 in a page, and turns the pages` (S1, S2; FT-027)
6. `says "Not available" for what the event kept cannot tell` (S3)
7. `cancels the read when the screen is left` (S5)

The tests of the stand-in (`area.spec.ts`) move to an area that is still not built.

End to end, by hand in a real browser against the disposable copy of the stack, with the API and the worker (`evidence/browser.mjs`): the empty list, the loading state, a motorcycle of 2024 registered by the screen and listed after a refresh, one of another year with no notification (S6, FT-028), the pages, the 500, an event that cannot be read, pictures at 1100 and 390 beside the prototype, and the fleet again, whose pager moved.
