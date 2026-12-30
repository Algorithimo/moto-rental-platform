# Result of #33: Admin screen: motorcycle list and registration

Done on 2026-12-30, by [the plan](plan.md).

## What was done

- `/motorcycles` lists the fleet in pages, searched by part of the plate, with its empty, loading and error states; `/motorcycles/new` registers a motorcycle and shows each refusal of the API in its place (`web/src/app/motorcycles/motorcycle-list.ts`, `web/src/app/motorcycles/motorcycle-form.ts`).
- After a registration the list opens on the page of the new motorcycle, with its row marked (D250).
- Each page has one `<main>`, with the menu outside it.
- The part of the check of #32 that drives the browser moved to `docs/tools/local-browser.mjs`, which the next screens use.
- **Added, asked by the owner** (PA-119): when the access has expired and the provider does not answer the renewal, the person is put out of the page and told so.
- No C# changed.

## The criteria, one by one

| Criterion | State | Proof |
|---|---|---|
| The administrator registers a motorcycle and sees it in the list | met | UT-016 and S14 in `motorcycle-list.spec.ts`; C1 and C4 in [browser.txt](evidence/browser.txt), one row in the database |
| A duplicate plate shows the API error | met | UT-020; C2 |
| Component tests run in CI | met when the run of the pull request is green | the job "Front end" runs `npm test`: 234 tests locally |
| Verified on the local Compose stack | met | C1 to C11, [browser.txt](evidence/browser.txt), pictures `evidence/33-*.png` |
| UT-009 to UT-021 | met | the tests with those numbers |
| A 500 keeps what was typed (PA-102) | met | S10; C5 |
| FT-012 to FT-015 and FT-018 to FT-024, the part of the screen | met | the table of the plan; C2 to C4 |

The .NET suite was not run here: no C# changed, and the pipeline runs it.

**No request can show** the look (read by a person in the pictures, beside the prototype), the focus after a refusal (S19) and the order of answers that cross (S3): the last two are proved by component tests.

The check of the sign-in of #32 was run again, whole, after the change that the review asked and with `main` of #320 merged: all pass ([browser-032.txt](evidence/browser-032.txt)). The check of #33, both parts of C11 included, ran after the change and before that merge, which touched no file of `web/` ([browser.txt](evidence/browser.txt)).

## What differs from the plan

- **The client read the answers without `data`.** `http.get<T>` checks nothing, the fixtures were written from the type, and every component test agreed. The browser check found it; the fixtures now have the envelope of the API.
- **PA-119 changed `auth/session.ts` and `signin/`**, which the plan kept out; C11 was added for it.
- **`<main>` moved** out of `App` into the shell and the pages outside it, as the plan says of the shell; `app.spec.ts` proves one in every address.
- **The script of #33 raises the limit of requests in its copy only**, because C4 stores 25 motorcycles in a few seconds.
- **The design pass** ([design-pass.txt](evidence/design-pass.txt)) drew the messages of the sign-in as the prototype does, put the four things of a narrow card two by two, gave the new one a green border there, made long values wrap and added a pressed state. It kept the two findings of the detector that are of the approved prototype: the band of the plate and the green edge of the new row.
- The output of the check of #32 is `evidence/browser-032.txt`, beside the one of #33.

- **The review found a session that ended with the person left on the page** (its first point on 41b306d). Only the request that got the 401 led to the sign-in, so a screen left while the renewal waited, or the 30 s limit of the client, cancelled it: the session was cleared and the person stayed, with no name and no menu. `Session` now leads to the sign-in when its renewal fails, once, whoever is still waiting. The tests are in `web/src/app/motorcycles/session-end.spec.ts`, seen failing for this first, and the browser check has the case as the second part of C11.  A second 401 and a 403 of a cancelled request end nothing: no answer is read. The defect was in `main` since #32 (db0303d), and the risk register has it as RK-74.
- **`docs/prototype/README.md` changed, and the plan said not touched**: one sentence of its note says what the product does and does not draw, and PA-119 added such a behaviour (the person is put out and told). Without it the note would be false. Nothing of the prototype itself changed.
- **Checkers**: all of the plan exit 0 ([checkers.txt](evidence/checkers.txt)). `deliberate-breaks.mjs` of #88 names 21 of its 22 breaks: (g) takes out a sentence that `main` no longer has, which was so before this issue and was left.

## What was learned

- What must happen after a shared operation belongs to the operation, not to one of those who wait for it: a waiter can be cancelled. Every test of the interceptor kept its subscriber until the end, so none showed it; a test of a screen has to leave the screen while something waits.
- A test made from a type agrees with the mistake of the type. A screen is run against the running API before it is called done.
- An element that draws nothing still takes a row of a CSS grid: the empty `router-outlet` added a gap, seen only beside the prototype.

## What was learned about the practice

The examples approved before (UT-009 to UT-021) gave the sentences and the states, so the scenarios of the plan were only the open cases. Component tests in jsdom said nothing about the envelope, the layout or the outlet: the run in a browser is part of the practice for a screen, not an extra.

## Open for the owner

PA-126: what was typed is lost when the session ends during a registration ([progress page](../roadmap-andamento.md)).
