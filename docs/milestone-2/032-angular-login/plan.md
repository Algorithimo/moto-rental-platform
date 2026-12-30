# Plan of #32: Angular login (OIDC) and role guards

Approach: tdd

Issue: [#32](https://github.com/Algorithimo/moto-rental-platform/issues/32). Written on 2026-12-30 against `main` at `9ad4527`.

## Practice

**TDD: red, green, refactor**, as labelled. The issue is a protocol, a token that ends and a guard: logic with no rule of the business. The behaviour a person sees is already written and approved in the [functional](../../functional-test-cases.md) and [UI test cases](../../ui-test-cases.md), so no scenario is written again here; the tests carry their identifiers.

What no unit test sees (Keycloak itself, the policy of the page, a reload) is checked by the smoke test and in a browser.

### How it is today

- `web/` has a home page that asks `GET /health`, and a page for an unknown address. No sign-in, no menu, no request with a token.
- `/config.json` has `apiUrl` only, and `connect-src` of `web/nginx.conf.template` allows the page itself and the API.
- The realm has the public client `moto-rental-web`: code flow, PKCE `S256` required, `http://localhost:4200/*` as return address and origin. Its access token lasts 5 minutes and carries `roles`; the ID token does not (`id.token.claim` is `false`).
- The token endpoint accepts the origin of the page (`sign-up.mjs` of #27 saw it), and a 401 of the API carries the CORS headers (#28), so the page can read it.
- The API tolerates 30 seconds after the end of a token (D202).

### How it will be

```
web/src/app/
  config/app-config.ts        gains "issuer"
  auth/identity-provider.ts   the port: signIn, resume, complete, renew, signOut
  auth/oidc-provider.ts       the port over the library; the only file that imports it
  auth/claims.ts              the name of the ID token, the roles of the access token
  auth/session.ts             who is signed in (signals), one renewal at a time, the return address
  auth/auth.interceptor.ts    the token on calls to the API; 401: renew and repeat once; 403
  auth/guards.ts              signedIn, role, start
  signin/sign-in.ts           the states of the sign-in; signin/callback.ts
  shell/shell.ts              the menu, the name, "Sign out"
  area/area.ts                what stands in for each screen until #33 to #36
```

| Address | What it shows | Who |
|---|---|---|
| `/` | UT-001; who is signed in goes to their first screen | anyone |
| `/signin/callback` | UT-004, while the code is exchanged | the provider sends here |
| `/signin/unavailable`, `/signin/ended`, `/signed-out` | UT-005, UT-006, UT-008 | anyone (corrected in the review: the last two, only who has no session; else, as the start) |
| `/signin/forbidden` | UT-007, with no menu, as drawn | signed in (corrected in the review: else, as the start, and this address is not one to come back to) |
| `/motorcycles`, `/notifications` | the area of the administrator | role `admin` |
| `/rent`, `/rentals`, `/registration` | the area of the driver | role `driver` |
| `/status` | what `/` shows today: whether the API answers | anyone |

- **The first screen** is `/motorcycles` for `admin` and `/registration` for `driver`: from there #35 sends a person with no registration to the sign-up, as UT-002 asks. Who has both roles sees both menus and starts at `/motorcycles`. Who has neither gets UT-007.
- **An area** shows its title, "This screen is not built yet", and the answer to one small read of the API, with the button "Ask the API again". The read exists because the renewal and the 403 cannot be seen in a browser without a request. It is `GET /api/admin/motorcycles?pageSize=1`, `GET /api/admin/notifications?pageSize=1` or, in the area of the driver, `GET /api/motorcycles/available?pageSize=1`. #33 to #36 delete it.
- **The API status page** leaves `/` because UT-001 asks for one button there. The component does not change.
- **The guards are for the eyes.** The API decides, as today; the page reads the role only to choose what to show, so it does not check the signature of the token.

### What the adapter does around the library

Read in the source of `oidc-client-ts` 3.5.0 and of Keycloak 26.8.4 by a researcher on 2026-12-30, not run.

- **Settings that are not the default:** `stateStore` in `sessionStorage` (the default is `localStorage`), `userStore` in memory (`new WebStorageStateStore({ store: new InMemoryWebStorage() })`; the default is `sessionStorage`), `automaticSilentRenew` off. `monitorSession` and `loadUserInfo` are off already.
- **Limits of time.** The library has none by default for the document and the exchange, and its clock stops when the headers arrive, so a body that never ends has no limit. `requestTimeoutInSeconds` and `silentRequestTimeoutInSeconds` are 10, and the adapter puts a limit of its own, 10 s, around the whole exchange and the whole renewal. What arrives after it is dropped, from the memory of the library too.
- **Is the provider there?** The library asks for the document once and keeps it. The adapter asks by itself, with its own `fetch`, no cache and 5 s for the whole answer, before each trip to the provider.
- **A refusal or no answer?** The class of the error does not tell: an error of the provider in JSON is an `ErrorResponse` also for a 5xx, with no status. The value of `error` tells: `login_required`, `interaction_required`, `access_denied` and `invalid_grant` are refusals; everything else (`unknown_error`, a timeout, a network error, an answer that is not JSON) is no answer.
- **A code this tab did not ask for** ends in a plain `Error`, as an answer that is not JSON does. The adapter looks for the `state` in the storage of the flow before it calls the library.
- **Renewal.** With no refresh token `signinSilent` opens a hidden frame, so the adapter looks for the token first. Called twice it sends two requests, so `Session` keeps it to one.
- **Sign-out.** `signoutRedirect` forgets the person before it reads the document, and the hint for the provider goes with them. So: `Session` clears what the page shows, the adapter asks whether the provider is there with the person still in the memory of the library, and only then calls it. In every ending the library has forgotten the person.
- **Leaving the page.** The promise of `signinRedirect` settles only when the browser brings the page back, so nothing waits for it. Tests give the navigation in the second parameter of `UserManager` (an `INavigator`).
- **The signature of the ID token is not checked** by the library. It is used for the name in the menu and as the hint of the sign-out only.

`docs/milestone-2/027-local-identity-provider/evidence/sign-up.mjs` has the same flow, with PKCE, in Node.

### Decisions taken in this plan

Under the standing instruction; they enter the table of `docs/milestones.md`.

| # | Decision | Why, and what was not chosen |
|---|---|---|
| D236 | The tokens stay in the memory of the page, never in a storage of the browser. `sessionStorage` keeps two things with no token: what the code flow needs while the person is at the provider, and a mark that this tab was signed in. After a reload, a tab with the mark goes to the provider with `prompt=none` and comes back signed in, to the same address, with nothing typed. Signing out clears the page first and then ends the session at the provider | See the table below. TM-46 |
| D237 | `oidc-client-ts` 3.5.0 (2026-03-13, Apache 2.0, no peer dependency, brings only `jwt-decode`), behind a port of our own. The token is renewed only when the API answers 401, with the refresh token, one renewal at a time | It has no tie to a version of Angular or to one provider (driver 4 of ADR 0003), and its storage is chosen by us. Not chosen: `angular-auth-oidc-client` and `angular-oauth2-oidc`, whose major has to follow Angular's; `keycloak-js`, tied to Keycloak while #30 has not chosen; writing the protocol ourselves. A timer that renews by itself was not chosen: it keeps the session of an absent person alive, and FT-004 asks for the 401 |
| D238 | The page asks the provider for its document, with 5 s of limit, before it sends the person there. The issuer is a setting (`OIDC_ISSUER`), and the policy allows calls to that address and what is under it; the name of the client, `moto-rental-web`, is in the code | Without the question, a provider that is down shows the error page of the browser and not UT-005. One setting feeds the page and the policy, so they cannot disagree. The name of the client becomes a setting in #30 if the published provider needs another |

**Where the tokens could be kept:**

| Place | Who can take them | On a reload | Chosen |
|---|---|---|---|
| Memory of the page | A script that runs in the page while it is open | One trip to the provider, nothing typed. With the provider down, the person waits for it | yes |
| `sessionStorage` | The same script with one line, and who opens the tools of the browser in that tab | Nothing happens | no: easier to take, for the comfort of a reload |
| `localStorage` | The same, from any tab, and after the browser was closed | Nothing happens | no |
| A cookie that no script reads, kept by a server of ours | Nobody in the page | Nothing happens | no: the strongest, and it needs a server between the page and the API, which today is nginx with files. To be looked at in #30 |
| A hidden frame of the provider | As in memory | No visible trip | no: the policy refuses frames, and browsers block the cookie of another site, which the published provider will be |

**What answers TM-46**, piece by piece: a stolen code is useless without the PKCE proof, which never leaves the tab; a code that this tab did not ask for is refused by its `state`; a token lasts 5 minutes and is in no storage, and the ones that open something, the access token and the refresh token, are in no address (corrected in the review: this said that no token is in an address, and the ID token goes in the one of the sign-out, `id_token_hint`); the policy of #31 runs only our files; signing out ends the session at the provider, so the refresh token ends too. **What is left** is a script or an extension inside the open page, and a person at a computer left open: RK-68.

## Alternatives considered

| Practice | Why not |
|---|---|
| BDD and TDD | The scenarios exist and are approved: FT-001 to FT-011 and UT-001 to UT-008. Writing them again would make two homes for one fact |
| An end-to-end test in the pipeline | It is #38. Here a browser is used once, by a script kept in `evidence/` |
| Tests against a real Keycloak in Vitest | Slow, and they cannot lose an answer or hold it. The library runs for real in tests 17 to 29, with only the network replaced |

## Test plan (TDD)

One test at a time, seen red. Vitest, no network and no browser. `Session`, the interceptor, the guards and the screens use a fake `IdentityProvider`; the API is the HTTP testing backend of Angular; time is the fake timers. **No test holds a written token**: it is built from its content when the test runs, or the gate of the pull requests refuses it as a secret.

### Unit tests of `web/`, in this order

**`api-client.spec.ts`** (left by the review of #31)

1. `says unavailable for another 2xx with the body Healthy`: 202 and 206. It starts green; seen red with `status === 200` removed.

**`app-config.spec.ts`**

2. `reads the address of the provider`
3. `refuses a configuration with no usable provider`: absent, empty, a path, another protocol

**`claims.spec.ts`**

4. `reads the name, also with accents, and the roles`: with no `name` in the ID token, `preferred_username`
5. `gives no role for a token with none, or that cannot be read`

**`session.spec.ts`**

| # | Test | Case |
|---|---|---|
| 6 | `after the sign-in it knows the name and the roles, and no storage of the browser holds a token` | FT-001, TM-46 |
| 7 | `several renewals asked together are one` | FT-004 |
| 8 | `a renewal brings the new roles` | FT-009 |
| 9 | `a renewal that the provider refuses ends the session` | UT-006 |
| 10 | `a renewal with no answer keeps the session, so a later one may work` | FT-010 |
| 11 | `a renewal that arrives after the sign-out does not bring the person back` | FT-003 |
| 12 | `signing out clears the person, the mark and the return address before the provider is asked` | FT-003 |
| 13 | `signing out with the provider silent still signs out of the page, and says that the provider was not told` | FT-003 |
| 14 | `resumes only in a tab that was signed in` | UT-001 |
| 15 | `a resume that the provider refuses ends the session and is not tried again` | UT-006 |
| 16 | `after the sign-in the person goes back to the address they asked for, or to the first screen of their role` | FT-001 |

**`oidc-provider.spec.ts`** (the library for real; `fetch` and the navigation are given)

| # | Test |
|---|---|
| 17 | `sends the person to the provider with the code flow, a PKCE challenge S256 and the callback address` |
| 18 | `a resume asks the provider to show no page` (`prompt=none`) |
| 19 | `does not leave the page when the provider does not answer`: network error, 500, silence for 5 s, and a body that never ends |
| 20 | `asks again each time whether the provider answers`: up at the first sign-in, down at the second. Red with the library alone, which keeps the document |
| 21 | `exchanges the code with its proof, and leaves nothing of the flow stored` |
| 22 | `refuses a code that this tab did not ask for, and exchanges nothing` |
| 23 | `tells a refusal of the provider from a provider that does not answer`: refusals are `login_required`, `interaction_required`, `access_denied` and `invalid_grant`; not refusals are a 500 in JSON with `unknown_error`, a 502 with a page, a network error, 10 s of silence and a body that never ends |
| 24 | `renews with the refresh token, and opens no frame` |
| 25 | `a renewal is refused, or gets no answer`: the same split as 23; what arrives after the 10 s is dropped |
| 26 | `with no refresh token a renewal is refused, nothing is sent and no frame is opened` |
| 27 | `signs out at the provider with the ID token as the hint and the address to come back to` |
| 28 | `does not leave the page to sign out when the provider does not answer, and forgets the person all the same` |
| 29 | `keeps no token in localStorage or sessionStorage, at any step` |

**`auth.interceptor.spec.ts`**

| # | Test | Case |
|---|---|---|
| 30 | `sends the token to the API` | FT-001 |
| 31 | `sends no token anywhere else`: `/config.json`, `/health` of the API, and an address that only starts like the one of the API (`http://api.test.evil`) | TM-46 |
| 32 | `on a 401 renews the token and repeats the same request once`: same method, body and `Idempotency-Key` | FT-004 |
| 33 | `several 401 together make one renewal, and each request is repeated` | FT-004 |
| 34 | `a 401 that arrives after another request renewed repeats with the new token, and does not renew again` | FT-004 |
| 35 | `a second 401 ends the session and is not repeated` | UT-006 |
| 36 | `a refused renewal shows that the session ended, and gives the 401 to who asked` | UT-006, FT-007 |
| 37 | `a renewal with no answer shows that the sign-in is unavailable, and gives the 401 to who asked` | UT-005, FT-010 |
| 38 | `a screen that is left while it waits cancels its own request and not the renewal of the others` | FT-004 |
| 39 | `on a 403 shows that the account may not, and repeats nothing` | UT-007, FT-008, FT-009 |
| 40 | `any other answer reaches who asked as it came`: 404, 409, 500, no answer | – |

**`guards.spec.ts`** (criterion 2)

| # | Test | Case |
|---|---|---|
| 41 | `with nobody signed in, an area leads to the sign-in and its address is kept` | UT-001 |
| 42 | `after a reload, an area resumes the session` | FT-001 |
| 43 | `an administrator opens each address of the administrator, and none of the driver` | FT-001 |
| 44 | `a driver opens each address of the driver, and none of the administrator` | FT-001 |
| 45 | `who has both roles opens every area, and who has none opens no area` | FT-001 |
| 46 | `the start leads who is signed in to the first screen of their role` | FT-001 |

43 and 44 read the addresses from the table of routes, so an area added with no role makes them fail.

**`sign-in.spec.ts`, `callback.spec.ts`, `shell.spec.ts`, `area.spec.ts`**: each name starts with the case.

| # | Test |
|---|---|
| 47 | `UT-001 says what the application is for and has one button` |
| 48 | `UT-004 says "Signing you in" and the button cannot be pressed`; a second press sends nothing |
| 49 | `UT-005 says that the sign-in is unavailable, and "Try again" asks again` |
| 50 | `UT-006 says that the session ended and offers to sign in` |
| 51 | `UT-007 says that the account may not open the page, and shows nothing of it` |
| 52 | `UT-007 "Sign in with another account" signs out first`: otherwise the provider signs the same person in again |
| 53 | `UT-008 says that the person signed out, and shows nothing of the role` |
| 54 | `the button is ready again when the browser brings the page back`: Back from the page of the provider restores the page as it was left. The screen listens to `pageshow` itself, and does not wait for the promise of the library |
| 55 | `the callback leads to the address asked for, and its own does not stay in the history` |
| 56 | `the callback opened with no code, or a second time, leads to the start` |
| 57 | `UT-105 the menu of the administrator`: "Admin One", each link to its address, the open one with `aria-current="page"`, "Sign out", no link of the driver |
| 58 | `UT-106 the menu of the driver`: "Driver One", the same |
| 59 | `an area asks the API when it opens and when asked again, and says what it was answered` |

**`app.routes.spec.ts`**: the two tests of today change.

60. `shows the sign-in at the root, and the state of the API at /status`
61. `an unknown address was not found` stays; its link leads to `/`

### What happens in each failure

The page stores nothing in the platform. A request that got a 401 or a 403 stored nothing either ([system use cases](../../system-use-cases.md), section 3), so repeating it is safe.

| Leans on | Failure | What the person or the caller receives | What is kept | Test |
|---|---|---|---|---|
| The document of the provider | No answer in 5 s, or an error | "Sign-in is unavailable now. Try again later" and "Try again" | Nothing; the address asked for | 19, 49 |
| The same | The provider stops between the question and the trip | The error page of the browser; Back returns to the start. Known limit | Nothing | 54 |
| The code flow | The person comes back and the exchange never ends | "Signing you in" for 10 s, then unavailable | Nothing | 23, 49 |
| The same | The provider did the exchange and its answer was lost | Unavailable; "Try again" signs in with nothing typed, because the session exists at the provider | Nothing in the page | 23 |
| The same | The callback is reloaded, or opened by hand | The start | Nothing | 22, 56 |
| The same | The code ended, or the person refused | "Your session ended. Sign in again" | Nothing | 23, 50 |
| One renewal at a time | It never ends | After 10 s every request that waited gets its own 401, and the page says that the sign-in is unavailable | The session: the next request tries again | 10, 25, 37 |
| The same | It is refused (30 minutes idle, 10 hours, or signed out in another tab) | "Your session ended. Sign in again"; each request gets its 401 | Nothing | 9, 36 |
| The same | The provider renewed and the answer was lost | As no answer. The refresh token of before still works, because the realm does not rotate it (PA-118) | The session | 10, 25 |
| The same | Another request gets a 401 while it runs | It waits for the same renewal | The new token | 33 |
| The same | "Sign out" while it runs | "You signed out"; the token that arrives is dropped | Nothing | 11 |
| The repeated request | It gets another 401 (E6: the provider changed its keys) | The session ended; no third attempt. Signing in again works when the API has the new keys | Nothing | 35 |
| The repeated request | Its answer is lost | What the screen says for "no answer"; the interceptor repeats only a 401 | Whatever the API stored | 40 |
| The mark of the tab | The session at the provider is over | "Your session ended. Sign in again", once: the mark is removed, so there is no loop | Nothing | 15 |
| The mark of the tab | The account has something pending at the provider (`interaction_required`) | "Your session ended. Sign in again"; pressing it opens the page of the provider, which asks for what is pending | Nothing | 15, 23 |
| The mark of the tab | The provider is down at a reload | Unavailable; "Try again" resumes later | The mark | 19, 49 |
| Memory of the page | Another tab signs in as somebody else, and this one reloads | It resumes as the other person; an area of another role gives UT-007 | The other person | 43, 51 |
| Signing out | The provider does not answer in 5 s | "You signed out", and a second sentence that says that the session at the provider may still be open (PA-119) | Nothing in the page; at the provider, the session until it ends | 13, 28 |
| Signing out | Somebody else signed in in a second tab, so the session of the browser is not the one of this token | The provider shows its own page and asks whether to sign out. With a yes, "You signed out", and the session of the other person ended. If the person leaves that page, this tab is signed out all the same and the other person stays signed in | Nothing in this tab; at the provider, what was answered there | 12, B6 |
| Signing out | It is pressed twice | One sign-out | Nothing | 12 |
| Signing out | Another tab is open with the same person | It works until its token ends (5 minutes and 30 seconds at most), and then says that the session ended | Nothing | 9 |

### Smoke test of the stack (`MotorcycleRental/smoke-test.sh`), each check seen failing first

- **S1.** `/config.json` has the issuer of the setting, and it is the one of the tokens (`$issuer` of the script). The file of `ng serve` has the same value, so the check of the image that must not hold that file stays as it is.
- **S2.** `connect-src` is `'self'`, the API and the issuer with a slash at its end, and nothing else. Without the slash a policy matches that one address, and not what is under it.
- **S3.** The document of the provider, asked with `Origin: http://localhost:4200`, answers `Access-Control-Allow-Origin` with that origin. With no `Origin` in the request Keycloak sends no such header, so the `curl` has to send one.
- **S4.** The provider accepts the callback address of the page (`/signin/callback`, 200), and refuses the same with `http://127.0.0.1:4200` (400).

The health check of `web` also asks for an `issuer` that starts with `http`, for the reason of #31: with the variable empty, nginx starts with no error.

### In a browser, on a disposable stack

`docs/milestone-2/028-api-authorization/evidence/local-copy.sh` makes the copy `i28`: its database and its broker are on other ports, so `motorcycle_rental_db` and `motorcycle_rental_rabbitmq` keep running. It needs 4200, 8080, 8180, 8090 and 8091 free and stops if one is taken; then tell the owner, and stop nothing.

**No `.env` is read.** Before the first start, the script of the check writes in the `.env` of the copy the passwords of the two test people and of the console, made by itself at random; `init-env.sh` keeps them and adds the rest. The script passes them to the browser in memory and prints none.

| # | Check | Expected |
|---|---|---|
| B1 | Sign in as the administrator; open `/rent` by its address | The menu of UT-105 with "Test Administrator", the API answers; UT-007 at `/rent` (criterion 1) |
| B2 | The same as the driver, with `/motorcycles` | UT-106; UT-007 (criterion 1) |
| B3 | Read `localStorage` and `sessionStorage` after the sign-in | The mark alone; no token |
| B4 | Reload `/notifications` | The same page, signed in, nothing typed |
| B5 | Wait 331 seconds, press "Ask the API again" | In the network: 401, one call to the token endpoint, 200. The page shows the answer |
| B6 | Sign out in a second tab; in the first, wait for the end of the token and ask again | The second says "You signed out", and "Sign in again" asks for the password; the first, "Your session ended. Sign in again". Then, with the administrator in the first tab, sign out and in as the driver in the second, and sign out in the first: the page of the provider asks, and the first tab shows nothing of the administrator |
| B7 | Take the role `admin` away in the provider (its administration, with the password of the copy), wait for the end of the token, ask again | 401, renewal, 403, UT-007 (FT-009) |
| B8 | Stop `keycloak`: press "Sign in"; signed in before the stop, ask with the token still valid, ask after its end, sign out. Start it and try again | UT-005; answered (FT-005); UT-005 (FT-010); UT-008 with the second sentence; the sign-in works |
| B9 | Press "Sign in" and then Back | The button can be pressed |
| B10 | The console in each step | No violation of the policy but the ones of the antivirus of the machine (#31); the header is read with `curl` |
| B11 | Start `web` with `OIDC_ISSUER` absent, and with it empty | nginx stops and names the variable; unhealthy. `up --wait` ends with an error in both |
| B12 | `npm start` against the API run by the SDK, with the database and the provider of the copy | The sign-in and one answer of the API |

At the end, `local-copy.sh remove`, which compares the containers of others with before.

### Quality gate

`npm ci`, lint, tests, build and `npm audit --omit=dev` in `web/`; the size of the first load under the limit of `angular.json`; the whole .NET suite (752 and 755, unchanged); `bash MotorcycleRental/smoke-test.sh`, in the copy; every checker of the pages.

| Criterion | Proved by |
|---|---|
| The administrator sees their area and not the one of the driver, and the reverse | 43, 44, 57, 58, B1, B2 |
| Unit tests cover the guards | 41 to 46 |
| Verified on the local Compose stack | S1 to S4, B1 to B11 |
| FT-001, FT-003, FT-004 | 6, 30, 43, 44, B1; 11 to 13, 53, B6; 32 to 34, B5 |
| UT-001, UT-004 to UT-008, UT-105, UT-106 | 47 to 53, 57, 58 |

### Order of the work

1. Install `oidc-client-ts` 3.5.0; the lock file is written in a Linux container (testing guide); `npm audit`.
2. Tests 1 to 29, then 30 to 46, then 47 to 61.
3. S1 to S4 red, then nginx, the Compose file and the health check.
4. B1 to B12, then the pages and the checkers.

One commit for each red, green, refactor.

## Files the coder may touch

- `web/**`, except the version of Angular and `overrides`.
- `MotorcycleRental/docker-compose.yml` (the service `web`), `MotorcycleRental/smoke-test.sh`.
- `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh`: `OIDC_ISSUER` among the addresses it changes.
- `check-ui-cases.mjs` (#88), `check-test-cases.mjs` (#86) and `check-collaborations.mjs` (#89), as said below, with their deliberate breaks run.
- The pages below and this folder.

Nothing in `MotorcycleRental/src`, `MotorcycleRental/tests`, `MotorcycleRental/keycloak`, `.github/`, `infra/` or `.gitleaks.toml`. The realm file does not change: with no `post.logout.redirect.uris`, Keycloak takes the addresses of `redirectUris` for the return from a sign-out. If a test asks for a change there, stop and say so. The job "Front end" and the smoke test of the pipeline already run everything new.

**Three checkers stop when #32 closes, and have to learn that a case is done:**

- `check-ui-cases.mjs` refuses `component (#32)` of a closed issue. New form: ``component (#32), in `web/src/app/signin/sign-in.spec.ts` ``. For it, the script asks that the file exists and that one of its tests has the identifier of the case; an open issue has no file.
- `check-test-cases.mjs` finds tests in C# only. It learns the project `web`, with rows ``| `auth.interceptor.spec.ts: <title>` | web | FT-004 |``.
- `check-collaborations.mjs` takes a step as `exists` only with a file of `MotorcycleRental/` or `docs/`. It learns `web/`.

#33 to #37 use the same forms.

## Pages of record

| Page | Change |
|---|---|
| `docs/roadmap.html` | 32 in `SNAPSHOT.closed`, and the date |
| `docs/roadmap.md` | A row in the timeline |
| `docs/milestone-2/roadmap-andamento.md` | The row of the task (T74), PA-118, PA-119, and what the reviewer of #31 left and stays: the `overrides`, with `ng add` and `ng update` not tried |
| `docs/milestones.md` | D236 to D238 |
| `docs/risk-analysis.md` | RK-68: "Who runs a script in the open page, or sits at a computer left signed in, acts as the person: with the token until it ends, and with the refresh token until the session at the provider ends". Security, 1 x 3, Medium, FR-30; kept by tests 6, 29 and 31 and by the policy that the smoke test reads. A note in RK-67: the issuer and the callback address have to agree too (S1 to S4). Counts: RK 45, Medium 23, Security 9; version |
| `docs/threat-model.md` | TM-46 treated, with RK-68, D236, the tests and the smoke test. The arrow of the sign-in and TB-7: the page signs in. "Answered by #32": question 10, how a sign-in ends. Section 7 loses TM-46, section 9 loses the row of #32. Counts: 37 treated and 16 open; 38 from a risk and 20 with none; 17 of 45 risks have a threat; 9 security risks |
| `docs/adr/0003-identity-provider.md` | A section "What #32 settled": where the tokens are, how a sign-in ends, and what #30 has to look at again (a provider at another site, the name of the client, a server of ours with a cookie) |
| `docs/architecture.md` | The two arrows of #32 become solid; the rows of Keycloak and of the front end; version |
| `docs/collaborations.md` | COL-01: steps 1 to 5 and 10 `exists`; "If it stops here", steps 2 and 8, with what the page says; section 5; the open choice leaves section 6; version |
| `docs/system-use-cases.md` | SUC-01: the screen and its steps exist; the precondition and the endpoint lose "until the application exists"; the open choice leaves section 9; version |
| `docs/requirements-specification.md` | FR-30 from Planned to Partial: the local sign-in is done, #30 is left. Any count of states there; version |
| `docs/functional-test-cases.md` | FT-001, FT-003 and FT-004 automated, their rows in section 8; #32 leaves section 9, and FT-001 and FT-004 the line of what waits; FT-010 loses "a renewal is not asked for"; RK-68 in section 10. Counts: automated 64, partly automated 36, planned 15, partly checked by a script 1, and the number of tests; version |
| `docs/ui-test-cases.md` | The eight rows in the new form, what the form means in section 1, "No case is automated yet"; version. UT-005: the sentence of PA-119 is not of a case |
| `docs/prototype/README.md` | The line of the open choice |
| `docs/test-plan.md` | The row of the component tests names #32; version |
| `docs/guide/testing.md` | The number of tests and what the smoke test checks, with the date; how the script of the browser is run; `npm start` with the result of B12 |
| `README.md` | What the front end does (sign-in, menu, areas not built, `/status`), the library, `OIDC_ISSUER`, and the corrections below |
| `CLAUDE.md` | State; the number of tests; the count of RK; a pattern: the token is only in `Session`, a new screen is a route with a role inside the shell, a screen does not treat 401 or 403, tests build their tokens; the correction below |

### The corrections left by the review of #31, each checked in the files

| Point | Holds? | What is done |
|---|---|---|
| `api-client.ts`: removing `status === 200` turns no test red | Yes: 429, 500 and 503 reach the page as errors, and never the comparison | Test 1 |
| `README.md`: "os três processos não rodam como root" | Yes: the script checks four, the API, the worker, the simulator and the front end | "os quatro processos" |
| `docs/guide/cloud.md`: "since #31" twice in one sentence | Yes, in the row of the ruleset | One of them goes |
| `CLAUDE.md`: the end of the pattern of the front end | Yes | "A new address that the page calls enters `connect-src` of `web/nginx.conf.template`. When two settings have to agree (the address in `/config.json` and the origin the API accepts, for example), the smoke test gets a check that compares them (#31)" |
| `README.md` does not say that `npm start` was not tried | Yes; only the testing guide says it | B12 tries it. If it works, the guide gets the date and the README needs no warning; if it cannot be run, the README says so |
| `web/nginx.conf.template`: the address of a screen with a dot in its last part answers 404 | Yes: the last `location` takes it for a file. The sign-in is not affected, because the code of the provider comes after the `?`, which a `location` does not read | A comment there: no screen ends its address with a text that a person typed. No address of the prototype does |
| `overrides` of `web/package.json` | Yes | Recorded only. This plan adds one package with `npm install` and uses neither `ng add` nor `ng update` |

## Decisions for the owner

**PA-118. Whether the provider gives a new refresh token at each renewal, and refuses the one of before.**

| | As it is, the same one (recommended) | A new one each time |
|---|---|---|
| A refresh token that was stolen | Works until the session ends: 30 minutes idle, 10 hours, or the sign-out | Its second use is refused, and shows the theft |
| An answer that was lost | The next renewal works | The person has to pass by the provider again |
| Cost | None | Two lines in the realm file, which a stack that exists does not read; two tabs of one person have to be tried first |

Recommended for the local stack, where the token is in memory only; #30 looks at it again for the published provider.

**PA-119. What is said when the person signs out and the provider does not answer.** The prototype has no such state. Recommended, and planned: "You signed out", as drawn, and below it "The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser". Otherwise "Sign in again" could let the next person in with no password, and nothing would have said so. The other option is to show only what is drawn.

## Not confirmed

A researcher answered the rest on 2026-12-30 by reading the source, and nothing of it was seen running. What is left is seen in the work:

1. That `npm audit` finds nothing with `oidc-client-ts` 3.5.0 and `jwt-decode` 4 installed. The advisory database of GitHub has none for the library. Step 1.
2. That `crypto.subtle` exists in Vitest 4.1.12 with jsdom 28.1.0. Expected, because it is the one of Node; the PKCE challenge needs it. Test 17.
3. That the ID token of `moto-rental-web` has `name`. It was seen only in the access token of `moto-rental-cli`. B1; without it the menu shows `preferred_username`.
4. What Keycloak does after the yes in its page of confirmation, when the session of the browser is of another person: that it ends that session and comes back to `/signed-out`. B6.

If the library has to be left, the second choice is `angular-auth-oidc-client` 21.0.3 (MIT, supports Angular 21): only `oidc-provider.ts` and its tests change.
