# Result of #34: Admin screen: notifications list

Done on 2026-12-30, by [the plan](plan.md).

## What was done

- `/notifications` lists what the platform stored about the motorcycles of 2024, newest first and in pages, with its loading, empty and error states (`web/src/app/notifications/notification-list.ts`).
- The pager of the fleet is now `app-pages` (`web/src/app/list/pages.ts`), and the sentence of a read that failed is `sentenceOf` (`web/src/app/api/refusal.ts`); both lists use them.
- The tests of the stand-in moved to an area of the driver, which is still not built.
- One line break inside the comment at the top of `web/src/app/auth/auth.interceptor.ts` was put right (seen in the review of #33).
- PA-126, answered by the owner, is recorded as decided: no change of code.
- No C# changed.

## The criteria, one by one

| Criterion | State | Proof |
|---|---|---|
| After registering a cutoff-year motorcycle, the notification appears on the page after refresh | met | N2 in [browser.txt](evidence/browser.txt): registered by the screen with the worker stopped, listed only after the refresh |
| Verified on the local Compose stack | met | N1 to N7, pictures `evidence/34-*.png` |
| UT-022, UT-023, UT-025 and UT-027 have a component test; the empty state is tested | met | the tests with those numbers in `notification-list.spec.ts` |
| FT-025 to FT-028, the part of the screen | met, but for "appears by itself" (#69, #70) | UT-023, UT-025 and the test of the pages; N3, N4 |

Each test was seen failing first, or, for the two that started green (the singular, and the read cancelled on leaving), with the code broken on purpose ([unit-red-green.txt](evidence/unit-red-green.txt)). `npm run lint`, `npm test` (244), `npm run build` and `npm audit --omit=dev` pass in `web/`.

The .NET suite and the characterization of the API (`docs/issues/004-dotnet10/run.sh`) were not run: no C# changed. The pipeline runs the suite.

The review refused the first head: "Try again" was tested only on page 1. A test of page 2 was added, and two assertions (the busy sentence while a page is turned, and no repeated sentence with the empty list), each seen failing with the code broken on purpose.

## What differs from the plan

- **The checks of #32 and #33 in a browser waited for the stand-in at `/notifications`.** The lines that did (three in the one of #32, one in the one of #33) now wait for the screen, and both were run whole, B12 too, and pass ([browser-032.txt](evidence/browser-032.txt), [browser-033.txt](evidence/browser-033.txt)). The evidence of those issues was not recorded again. The fleet, whose pager moved, is checked in N6 too.
- **The design pass** changed nothing ([design-pass.txt](evidence/design-pass.txt)). Its `measure align` and `shot` were not run: their browser has no session.
- The risk register did not change: no defect was found. The copy of the types of the API is RK-72, and the answers of the tests are real ones.

## What was learned

- A screen that stands in for another is named by the checks of earlier screens: replacing it breaks them. A check of a screen should reach only its own screen and the menu.

## What was learned about the practice

The approved cases gave the sentences and the states; what was left to decide were three things a person sees (D257 to D259).

## Open for the owner

Nothing new.
