# Result of #35: Driver screen: sign-up with CNH upload

Done on 2027-01-01, by [the plan](plan.md).

## What was done

- `/registration` shows what is stored about the driver who is signed in, or says that they are not registered; `/registration/sign-up` signs them up, with the five mistakes told before anything is sent; `/registration/photo` sends the photo of the licence, with the part already sent (`web/src/app/registration`).
- A new driver lands on the form after the sign-in, and on the photo after the sign-up.
- The photo reads who is registered first, is given up after 30 seconds with no progress, and is refused by name and size when it is chosen (D266 to D273, in [milestones](../../milestones.md)).
- After a sign-up with no answer, the form keeps saying that the person may be registered, with its link, whatever the next press finds, and no longer says "Nothing was stored" (found by the review of PR 346).
- The check of #32 in a browser waits for the form of the driver, where it waited for the stand-in.
- No C# changed.

## The criteria, one by one

| Criterion | State | Proof |
|---|---|---|
| A new driver completes sign-up and upload on the local Compose stack and the blob exists in the storage emulator | met | B2 and B4 in [browser.txt](evidence/browser.txt) |
| An unsupported file type is refused before upload | in part, if the type is the one of the content (PA-138) | the type told by the name and the size are refused before anything is sent (UT-043, UT-044, B6); a text named `cnh.png` is sent and refused by the API (B7): the first bytes are read only there (D268) |
| Component tests run in CI | met when the job "Front end" of the pull request is green | 304 tests in `web/` |
| The functional cases FT-029 to FT-037, FT-039, FT-041 to FT-043, FT-045, FT-047, FT-048 | in part: FT-030 asks to rent, and that screen is #36 (PA-140) | in the browser, B2 (FT-029, FT-031, FT-037, FT-041), B3 (FT-032), B5 (FT-042), B6 (FT-045), B7 (FT-047), B12 (FT-036); by component tests, as the plan maps them: FT-030 (category B, D271), FT-033 (UT-032), FT-034 (UT-033), FT-035 (UT-029), FT-039 (UT-048), FT-043 (UT-042), FT-048 (the 409 of the photo) |
| Each of UT-029 to UT-033 and UT-035 to UT-050 has a component test | met | the tests with those numbers |
| PA-102: a 500 shows the error of the API and keeps what was typed or chosen | met | the component tests; B10 and B11 |

`npm run lint`, `npm test` (304) and `npm run build` pass in `web/`. Each test was seen failing first, or, when it started green, with the rule broken on purpose, marked "deliberate-break" in [unit-red-green.txt](evidence/unit-red-green.txt).

## In the browser

B1 to B16 pass ([browser.txt](evidence/browser.txt), pictures `evidence/35-*.png`). The checks of #32 (B1 to B11, and B12), #33 and #34 were run whole on the copy, because this issue changes what the driver sees and `styles.css` ([32](evidence/browser-032.txt), [32, B12](evidence/browser-032-b12.txt), [33](evidence/browser-033.txt), [34](evidence/browser-034.txt)).

- **An empty field is not a missing one to the API.** With `"birthDate": ""` it answers "Must be a date in the format yyyy-MM-dd, for example 2026-12-31", and with `"cnhType": ""`, "Must be one of: A, B, AB". B3 therefore sends the body with no empty field. The screen sends neither: its rules stop an empty field.
- **Record of B9.** A photo close to 5 MB sent with no valid token on a slowed network reaches Edge as a broken connection, not as a 401. It is what D273 is for.

## What differs from the plan

- `registration-read.ts`, the read of `/me` of the three screens, was not in the plan; it was added to its list of files.
- The commit `4b04901` has a red test (UT-047), corrected in the next, `6725c3d`: whoever runs `git bisect` skips it.
- The commit `a986591` holds three cycles of the photo, in place of one commit for each.
- The design pass hid the hint of the photo once the file leaves ([design-pass.txt](evidence/design-pass.txt)). Its `measure align` and `shot` were not run.
- RK-72 gained FR-10 besides FR-33, so that it can name FT-032.
- The risk register has no new risk: no defect of a kind nobody foresaw was found.

## Not checked

- Firefox, Safari and a telephone (a HEIC photo among them); the browser checks run in Edge.
- The window of the system that chooses a file: the file is given to the field by the browser check.
- No screen reader.
- A 429, and a 409 of the photo, in the browser: component tests only.
- The characterization of the API (`docs/issues/004-dotnet10/run.sh`): no C# changed.

## What was learned

- A check in a browser that asks right after a click reads the screen of before: it waits for what only the new state has ([testing guide](../../guide/testing.md)).
- A 401 to a large body may not reach the page; a small read before it does.

## What was learned about the practice

The approved cases gave the sentences and the states; the failures of the two calls, which no case draws, gave D267, D269 and D273.

## Open for the owner

- PA-138: the content of the photo is checked only by the API.
- PA-139: at 1100 px the screens of the driver are wider than the prototype draws them, and the buttons are not of the whole width. Narrowing them changes the shell that #36 and #37 use too.
- PA-140: the half of FT-030 that asks to rent has no issue; recommended, #36.

They are in the [progress page](../roadmap-andamento.md).
