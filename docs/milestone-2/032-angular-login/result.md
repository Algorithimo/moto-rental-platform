# Result of #32: Angular login (OIDC) and role guards

2026-12-30. Plan: [plan.md](plan.md).

## What was done

A person signs in and out in the front end, through Keycloak (code flow with PKCE, `oidc-client-ts` 3.5.0 behind a port of our own). Each area is a route with a role: the menu and the guards show the ones of the role, and an address of the other role shows "Your account may not open this page". An interceptor sends the token to the API and nowhere else, renews it once when the API answers 401, repeats the request, and shows the screen of a 403. The areas ask the API one small thing and say that they are not built (#33 to #37). The page of #31 is at `/status`. No C# file, realm file or workflow changed.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| The administrator sees their area and not the one of the driver, and the reverse | met | tests 43, 44, 57 and 58; B1 and B2 in [browser.txt](evidence/browser.txt), [administrator](evidence/32-ut-105-administrator.png), [driver](evidence/32-ut-106-driver.png), [refused](evidence/32-ut-007-forbidden.png) |
| Unit tests cover the guards | met | `web/src/app/auth/guards.spec.ts` (41 to 46) and the test of the routes, [red and green](evidence/unit-red-green.txt) |
| Verified on the local Compose stack | met | S1 to S4 in [smoke-red-green.txt](evidence/smoke-red-green.txt), B1 to B11 in [browser.txt](evidence/browser.txt), in a disposable copy of the stack |
| FT-001, FT-003, FT-004 | met | section 8 of the [functional cases](../../functional-test-cases.md), project `web`; B1, B5, B6 |
| UT-001, UT-004 to UT-008, UT-105, UT-106 | met | tests with the number of the case, in `sign-in.spec.ts` and `shell.spec.ts` |

## Checks

| # | Result |
|---|---|
| S1 | Another issuer in the setting: refused. Passes with the one of the tokens |
| S2 | The policy without the slash: refused |
| S3 | As planned it could not fail (see below). Changed, and refused with the origin of the page out of the realm |
| S4 | Refused with the callback address out of the realm, and with `127.0.0.1` in it |
| B1 | The menu of UT-105 with "Test Administrator", the API answers 200; `/rent` shows UT-007 |
| B2 | The menu of UT-106; `/motorcycles` shows UT-007 |
| B3 | `sessionStorage` has the mark alone, `localStorage` nothing |
| B4 | `/notifications` reloaded: the same page, signed in, nothing typed, no page added to the history |
| B5 | After 331 s: 401, the document of the provider, one call to the token endpoint, 200 |
| B6 | The second tab signed out and "Sign in again" asks for the password; the first, after its token ended, UT-006. With another person in the second tab, the provider asks before it ends the session, shows nothing of the administrator, and after the yes comes back to `/signed-out` |
| B7 | The role taken away: the token of before works; after its end, 401, renewal, 403, UT-007 |
| B8 | The provider stopped: UT-005; the API still answers a valid token; a sign-out says that the session there may still be open; after the end of the token, UT-005; started again, "Try again" signs in |
| B9 | After Back the button can be pressed |
| Review | `/signin/forbidden` in a new tab, then the sign-in: the first screen of the role. Signed out, signed in again and Back twice, or `/signed-out` and `/signin/ended` typed with a session open: the first screen, and nothing says that the session is over. The four failed [on the commit refused](evidence/review-before.txt) |
| B10 | No violation of the policy but the ones of the antivirus of the machine; no error thrown |
| B11 | `OIDC_ISSUER` absent: nginx stops with `unknown "oidc_issuer" variable`; empty: unhealthy. `up --wait` ends with an error in both |
| B12 | `npm start` with the API run by the SDK: signed in, 200 ([output](evidence/b12.txt)) |
| Front end | 144 tests pass (25 before), lint, build (325.17 kB, 84.21 kB sent) and `npm audit --omit=dev` (0) ([output](evidence/web-verification.txt)) |
| .NET | 752 unit and 755 integration pass, as before; with #57 merged from `main`, 754 and 764, the numbers of `main` ([output](evidence/dotnet-test.txt)) |
| #57, merged after the checks | The smoke test passes again, and a driver with no licence photo sees the three areas as before: they read the available motorcycles, which do not ask for the photo ([output](evidence/after-merge-57.txt)). B1 to B12 were not run again then: no file of `web/` changed. B1 to B11 were, after the review |
| Pages | Every checker with 0 problems ([output](evidence/checkers.txt)) |

What the plan left to confirm: the audit finds nothing; `crypto.subtle` exists in Vitest; the ID token has `name`; the provider ends the session after the yes (B6).

## What differs from the plan

- **S3 asks the token endpoint, not the document.** Keycloak gives its document to any origin, so the planned check passed with the page unknown to the realm: it proved nothing. Seen when it was broken on purpose.
- **One `UserManager` for each operation**, thrown away at its end, in the place of one that is kept. What arrives late or after the sign-out stays in an object nobody reads, and the document of the provider is never an old one. The cost: a renewal reads the document too, one request more (B5). The limits of 5 s and 10 s are ours, and the two settings of the library are not used; the request that passed its limit is not cancelled, only ignored.
- **A resume leaves with `location.replace`**, so Back does not stop at an empty page. While the guard asks a provider that is silent, the page is empty for 5 s at most.
- **The start page resumes too**, in a tab that was signed in; the plan said it of the areas.
- **"Sign out" shows `/signed-out` at once**, with the button off until the provider is asked.
- **After "Sign-in is unavailable" with the person still in memory**, "Try again" leads to the first screen of the role, and not to the one where they were.
- **Two files that the plan does not name:** `auth/testing.ts`, which makes the tokens of the tests, and `area/areas.ts`, the table from which the routes and the menu are made. The guard of a role is called `has`.
- **More tests than the 61 of the list**, for a sign-out or a late answer in the middle of a request; test 45 is two. The red of the interceptor was in part a cascade of one failure, so each of its rules was also broken on purpose and seen red. Two records of `unit-red-green.txt` were compile errors of the work itself and were taken out.
- **`jwt-decode` is not called by us**: a decoder of a few lines reads the claims.
- **The card of SUC-01 keeps the word "planned" after "Screen:"**, because `check-prototype.mjs` (#87) finds the cards with a screen by it, and that script is not among the files of this plan. It is in the [progress page](../roadmap-andamento.md).
- **The deliberate breaks of the three checkers:** six were added and all are named. Nine older ones (six of #86, one of #88, two of #89) change a text that the pages lost with #24, #28 and #29; they were already so on `main` and were left.

## What the review changed

- **The refusal is not an address to come back to.** `/signin/forbidden` kept itself as the return address, so an administrator who opened it with no session signed in and read that their account may not open the page. Its guard is now `refused`: with nobody signed in, it leads to the start. It had no test, against criterion 2; without the guard two tests are red now.
- **`/signed-out` and `/signin/ended` are said only where they are true.** One rule serves both, the guard `signedOut`: with a session, or in a tab that has one to resume, they are as the start. The plan let anyone open them. The browser may bring back a page it kept, and then no guard runs, so the page looks again when it is shown.
- **The end of a session drops the refresh token too.** After a second 401 the page forgot the person and the adapter did not. The sign-out still has the ID token, which the provider needs.
- **The plan said that no token is in an address, and it was wrong.** The sign-out puts the ID token in the address of the provider (`id_token_hint`), as the library and the protocol do. After a usual sign-out the history of the tab does not have it; when the provider stops to ask "Do you want to log out?", it does ([browser.txt](evidence/browser.txt)). A log of the provider was not looked at. The API refuses that token with 401. The sentence was corrected in the plan, RK-68, TM-46, TB-7, D236, ADR 0003, the architecture, `CLAUDE.md`, the README and the comments.

Each correction has its test, [seen red first](evidence/review-red-green.txt).

## What was not checked

- Another browser than Edge, or a machine without the antivirus that adds content to the pages.
- A provider at another address or by https: it is of #30.
- The accessibility with a screen reader. The states have `role="status"` or `role="alert"`, and the linter has its rules.
- **Known limit:** with the token ended and the provider down, the person cannot sign out: each area asks the API, and leads to "Sign-in is unavailable now", which as drawn (UT-005) has no "Sign out". The page keeps a token that is worth nothing and a refresh token, in its memory, until the tab is closed or the provider is back. Found by B8, and part of PA-119.
- What a person sees when the provider stops between the question and the trip: the error page of the browser, a known limit of the plan.

## Risks and open points

RK-68 was added, TM-46 is treated, and RK-67 has the two settings more. PA-118 (a new refresh token at each renewal) and PA-119 (what is said when the provider does not hear the sign-out) wait for the owner, and the recommended option was built.

## What was learned about the practice

A check has to be seen failing for the fault it names. S3 was written from what the documentation says of the origin, and only the break on purpose showed that the answer does not depend on it. In the browser script the same happened too: a sentence of the answer before was still on the page and made a check pass or fail for the wrong reason, so the script now waits for the request itself.
