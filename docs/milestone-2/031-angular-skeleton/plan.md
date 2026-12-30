# Plan of #31: Angular skeleton

Approach: tdd

Issue: [#31](https://github.com/Algorithimo/moto-rental-platform/issues/31). Written on 2026-12-30 against `main` at `7280262`.

## Practice

**TDD: red, green, refactor**, as labelled and approved with the milestone. The logic of this issue is small and has no business scenario: read a configuration, ask one address, show one of three states. Each piece gets its test first.

What no unit test sees (the image, the headers, the origin that the API accepts) is checked by the smoke test that already exists. Each check is added there before the part it asks for, and seen failing.

### How it is today

- There is no front end: no `web/`, no `package.json`.
- The API allows no origin by default (#159). The list is `Cors:AllowedOrigins`, read by `MotorcycleRental/src/MotorcycleRental.Api/Cors/CorsSettings.cs`; `appsettings.Development.json` has `http://localhost:4200`, and the API of the Compose file, which runs as Production, has none.
- `GET /health` answers 200 with no token, outside the limit of requests, and writes no log entry for its 200 (`Program.cs`, `RequestLoggingMiddleware.cs`). It says that the process answers, and nothing about the database.
- The realm of Keycloak already accepts `http://localhost:4200` for the client `moto-rental-web`.
- The pipeline builds .NET only. The gate already reads every package of a pull request.

### How it will be

```
web/
  package.json, package-lock.json, angular.json, tsconfig*.json, eslint.config.js, .nvmrc, .gitignore, .dockerignore
  Dockerfile                  Node builds the files; nginx, with no root user, serves them
  nginx.conf.template         the files, /config.json, the headers
  public/config.json          for "ng serve" only: the API run by the SDK, http://localhost:5067
  src/index.html, main.ts, styles.css
  src/app/app.ts, app.config.ts, app.routes.ts
  src/app/config/             app-config.ts, start-failure.ts
  src/app/api/api-client.ts
  src/app/home/home.ts, src/app/not-found/not-found.ts
```

- **Standalone, signals, routing:** the defaults of the CLI. No server rendering, no component library, no state library. The project is made with `ng new web --skip-git --ssr=false --style=css --ai-config=none`, and what it generates and nobody uses is deleted, `.vscode/` included. In `angular.json`, `optimization.styles.inlineCritical` is `false`: its default writes a style and an `onload` inside the page, which the policy refuses.
- **Image:** `nginx/nginx-unprivileged:1.30.9-alpine` (user 101, port 8080), and not `nginxinc/nginx-unprivileged`, which is archived. It writes `/etc/nginx/templates/*.template` to `conf.d` at the start. In our template every `add_header` has `always`, so a 404 carries the headers too, and they and `expires -1` are written once, in the block `server`: a block inside it with an `add_header` of its own would lose the others.
- **Health check of `web`:** it asks for `/config.json` and requires an `apiUrl` that starts with `http`. "nginx answers" would say too little: the image starts, with no error, when `API_URL` is empty, and when it could not write the template (then `/config.json` is not ours).
- **Configuration at run time.** `main.ts` reads `/config.json` (`{"apiUrl":"http://localhost:8080"}`) before it starts Angular. In the container nginx answers that address from the variable `API_URL`, so one image serves any environment (NFR-07). #32 adds the address of the provider there, which it needs before the first route.
- **Typed client.** `ApiClient.health(): Observable<ApiStatus>`, with `type ApiStatus = 'available' | 'unavailable'`. It never fails: whatever is not a 200 with the text `Healthy` within 5 s is `unavailable`.
- **Home page.** Asks once when it opens. No polling. The sentences are "Checking the API", "The API is available" and "The API is unavailable now" with the button "Try again", in an element with `role="status"`.
- **Compose.** A service `web`, `127.0.0.1:4200:8080`, in a network of its own, because it only gives files and talks to no other service. It waits for nobody: with the API down the page has to open and say so. The service `api` gains `Cors__AllowedOrigins__0: http://localhost:4200`.
- **No C# file changes.**

The address of the page is `http://localhost:4200`, never `127.0.0.1:4200`: the browser takes them for two origins, and neither the API nor Keycloak accepts the second.

### Decisions taken in this plan

Under the standing instruction; they enter the table of `docs/milestones.md`.

| # | Decision | Why, and what was not chosen |
|---|---|---|
| D233 | The types of the client are written by hand, one operation at a time, by the issue that uses it. D189 is kept: no checked file with the document of the API and no contract test here. #33 looks at it again | `/health` is the only call of this issue, and it is not in the document of the API, so nothing generated would be used. #33 is the first to read a documented body: the plan there compares writing by hand with types generated from the document (`openapi-typescript` or similar), on a real case. Not chosen: generating the types of 19 operations now, with a versioned document and one more check in the pipeline |
| D234 | The page is served by nginx in a container of its own, with its configuration read at run time, and calls the API directly, at another origin. It sends a strict `Content-Security-Policy`, `nosniff` and `X-Frame-Options: DENY`; the styles are in `styles.css` and not in the components | The issue asks for the API to accept that origin. Not chosen: nginx passing `/api` on to the API, which needs no CORS but gives every visitor the address of the proxy in the limit of requests; the API serving the files, which ties two deliveries; the address of the API fixed in the build, one image for each environment. A style in a component is written inside the page by Angular, which the policy refuses; if a screen needs one, its issue adds a nonce |
| D235 | Vitest, the runner that the CLI brings, and angular-eslint with its accessibility rules for templates. The pipeline has a job of its own, "Front end": install, audit of what reaches the browser, lint, tests, build | Not chosen: Karma and Jasmine, or Jest, one more tool to keep; steps inside "Build and test", which would make them required at once and make every pull request wait for both in a row. The audit covers `dependencies` only: the gate already refuses a vulnerable package of any kind when it enters, and the tools of the build have hundreds of packages, whose advisories would stop work that has nothing to do with them |

## Alternatives considered

| Practice | Why not |
|---|---|
| BDD and TDD | One page with three states, for whoever runs the stack. There is no rule of the business to describe |
| Verification only | The time limit, the button and the configuration are logic, and it is the base of seven screens |
| An end-to-end test in the pipeline | It is #38. Here a browser is used once, by hand, with its proof in `evidence/` |
| Component tests against the real API | Slow, and they cannot make an answer that never comes |

## Test plan (TDD)

### Unit tests of `web/` (Vitest, no network), in this order

The API is replaced by the HTTP testing backend of Angular, `fetch` is given as a parameter, and time by the fake timers of Vitest. One test at a time, seen red.

**`app-config.spec.ts`**: `loadConfig(fetch, timeoutMs)`

1. `reads the address of the API from config.json`
2. `removes the slash at the end of the address`
3. `refuses a configuration with no usable address`: `{}`, an empty text, `/api`, `ftp://x`, and an answer that is a page and not JSON
4. `refuses an answer that is not 200`
5. `gives up on config.json when it does not answer in time`: a `fetch` that ends only when cancelled, with a limit of 10 ms in the test (10 s in `main.ts`)

**`start-failure.spec.ts`**

6. `says that the application could not start`: any failure of 3 to 5 leaves in the page, with `role="alert"`, "The application could not start. Reload the page", and not a blank page

**`api-client.spec.ts`**

7. `asks GET /health at the configured address and says available for Healthy`: with no `Authorization` and no cookies
8. `says unavailable when there is no answer` (network error, which is also what a refused origin looks like)
9. `says unavailable for any other status`: 429, 500, 503
10. `says unavailable for a 200 that is not of the API`: another program at that address
11. `gives up after five seconds and cancels the request`

**`home.spec.ts`**

12. `says that it is checking until the answer arrives`: and shows no button
13. `says that the API is available`
14. `says that the API is unavailable and offers to try again`
15. `asks again and shows the new state`: after the click it is checking again and the button is gone, so a second click sends nothing
16. `cancels the request when the page is left`

**`app.routes.spec.ts`**

17. `shows the home page at the root`
18. `says that an unknown address was not found, with a link to the home page`

### Smoke test of the stack (`MotorcycleRental/smoke-test.sh`), each check seen failing first

19. `web` starts with the others (`up --wait`), and its process is not root.
20. `http://localhost:4200/` answers 200 with the page; an address of a screen, `/any/screen`, answers the same page; a file that does not exist, `/missing.js`, answers 404 and not the page.
21. The page, `/config.json` and the 404 of `/missing.js` carry the three headers, and the policy allows calls to the page itself and to the address of the API only.
22. `/config.json` has `http://localhost:8080`. The file of `ng serve` has another address, so this fails if nginx gives the file and not the variable.
23. **The API accepts the origin of the page and no other.** With the address read in 22: `GET /health` with `Origin: http://localhost:4200` has `Access-Control-Allow-Origin` with that origin; with `Origin: https://evil.example`, and with `http://127.0.0.1:4200`, the header is absent. The same for a preflight of `GET /api/motorcycles/available` that asks for the header `authorization`.

The log of `web` enters what `finish()` prints on a failure.

The third criterion was met by #159 and is checked again: `CorsTests`, `CorsLimitTests`, `CorsSettingsTests` and `VersionedSettingsTests` stay green, unchanged, and check 23 proves it on the stack.

### What happens in each failure

Nothing here stores data: every request is a read. "Stored" is always "nothing".

| Failure | What the person sees | Test |
|---|---|---|
| The API never answers | After 5 s, "The API is unavailable now" and "Try again"; the request is cancelled | 11, 14 |
| The answer stops in the middle, or is lost | The same, at once. Asking again is harmless | 8, 15 |
| The button is pressed twice | One request | 15 |
| An old answer arrives after a new question | It cannot: a request that was given up is cancelled | 11, 16 |
| The API is up and refuses the origin | "Unavailable", which is not true: the browser does not tell the page why. The console of the browser does. New risk, RK-67 | 8, 23 |
| `/config.json` does not answer, or is wrong | "The application could not start. Reload the page", after 10 s at most | 3 to 6 |
| `API_URL` is not defined | No page: nginx stops with `unknown "api_url" variable`, and `docker compose up --wait` ends with an error | check C3 |
| `API_URL` is defined and empty | nginx starts, `/config.json` has an empty address and the policy allows calls to the page alone. Who opens the page reads "The application could not start. Reload the page". The container is unhealthy, so `docker compose up --wait` ends with an error and whoever starts the stack knows first | 3, 6, check C3 |
| nginx could not write the template | The same: `/config.json` is not there, the container is unhealthy and the page, if it opens, says that it could not start | 4, 6, check C3 |
| Port 4200 is taken, by `ng serve` for example | Compose says that the port is in use and `web` does not start; the other services do | README |
| The API is down or still starting | The page opens and says unavailable; "Try again" is enough when it is up | check C2 |

### Pipeline (`.github/workflows/ci.yml`)

A job `front-end`, named "Front end", with no path filter (a filtered job that is required would block for ever): checkout, `actions/setup-node@8fccf151e3ba8038c300f83b40c8fd1e94f9c5ce # v7.2.0` with `node-version-file: web/.nvmrc`, `cache: npm` and `cache-dependency-path: web/package-lock.json`, and in `web/`: `npm ci`, `npm audit --omit=dev`, `npm run lint`, `npm test`, `npm run build`. The script `test` is `ng test --no-watch`. A run that finds no test file may end with 0, so the number of tests in the log is read, and not only the colour. Each command is run locally first, on a clean clone. The image is built by "Container smoke test", which is required already, so a front end that does not compile blocks a merge in any case.

### Checks outside the tests

| # | Check | Expected |
|---|---|---|
| C1 | On a disposable copy of the stack, open `http://localhost:4200` in a browser (screenshot, console) | "The API is available"; no error and no violation of the policy in the console |
| C2 | Stop the container `api`, reload, start it, press "Try again" | Unavailable, then available |
| C3 | Start `web` three times: with no `API_URL`, with it empty, and with `/etc/nginx/conf.d` not writable | The first stops and says why; the other two are unhealthy; each time `up --wait` ends with an error |
| C4 | Open `http://127.0.0.1:4200` | Unavailable, with the refusal of the origin in the console. Recorded as the known limit |
| C5 | A lint error, a red test and a type error, one at a time, in a sample branch | "Front end" goes red for each (criterion 2) |
| C6 | `npm audit` (everything), before the first push: the gate reads the packages brought by others and the ones of development too | Nothing. A vulnerable package brought by another is solved by an update or by `overrides`; with no fixed version, stop and tell the owner |
| C7 | The whole .NET suite and `bash MotorcycleRental/smoke-test.sh` | Green |
| C8 | `check-artifacts`, `check-references`, `check-roadmap`, `check-architecture`, `check-collaborations`, `check-plan` | 0 problems, 0 differences |

If the antivirus of the machine rewrites the policy (seen in #327), the header is read with `curl` and `result.md` says so.

| Criterion | Proved by |
|---|---|
| The front end opens on the local stack and shows the API status | C1, C2, 19 to 22 |
| CI runs lint, tests and build for `web/` on pull requests | The run of the pull request, C5 |
| The API no longer allows any origin | 23 and the tests of #159 |

### Order of the work

1. `ng new`, cleaned, with lint, one trivial test and the build green; C6.
2. Tests 1 to 18.
3. Checks 19 to 23 red, then the Dockerfile, nginx and the Compose file.
4. The job of the pipeline.
5. C1 to C5, the pages, C7 and C8.

## Files the coder may touch

- `web/**` (new).
- `MotorcycleRental/docker-compose.yml`, `MotorcycleRental/smoke-test.sh`.
- `.github/workflows/ci.yml`; `.github/dependabot.yml` (an entry `npm` for `/web` and `/web` among the folders of `docker`, both with version updates off, as D135 says).
- `.github/rulesets/main.json`, only with the yes of the owner to PA-117.
- `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh` and the one of `028-api-authorization`: the testing guide gives them as commands, and they copy the folder `MotorcycleRental` alone, so the copy would lose `../web`. They take `web` too when the commit has it, and port 4200, the image and, in the first, the changed addresses (page, API and allowed origin).
- The pages below and this folder.

Nothing in `MotorcycleRental/src`, `MotorcycleRental/tests` or `infra`. If a test asks for a change there, stop and say so.

## Pages of record

| Page | Change |
|---|---|
| `docs/roadmap.html` | #31 in `SNAPSHOT.closed`, and the date |
| `docs/roadmap.md` | A row in the timeline |
| `docs/architecture.md` | The front end exists: drawing (it asks `/health` today; the requests with a token and the sign-in are planned (#32)), table of the parts, service `web` in section 3 and out of the planned ones, section 8, services: 12, version. No "planned (#31)" may stay: the script refuses a closed issue |
| `docs/collaborations.md` | The two "planned (#31)" (COL-01 and section 5): the application exists and its sign-in is planned (#32). The correction of COL-03 below. Version |
| `docs/threat-model.md` | The front end leaves the class `planned` in the drawing; TB-1 names the page and its headers; TM-08 says that the local stack allows one origin; new TM-58, "Another site puts the page inside its own, or a script that is not ours runs in it", TB-1, Tampering, treated, no risk, kept by the smoke test. RK-67 in section 7. Counts: 58 threats, 36 treated, TB-1 19, 21 with no risk; 44 risks, 28 with no threat |
| `docs/risk-analysis.md` | RK-67: the page says that the API is unavailable when it is up, because the address of the page, the one of the API and the allowed origin are three settings that have to agree. Delivery, 1 x 2, Low, FR-32; kept by check 23. A note in RK-21 (npm: the gate at the entry, the audit of what reaches the browser). Counts: RK 44, Low 17, Delivery 8. Version |
| `docs/milestones.md` | D233 to D235 |
| `docs/milestone-2/roadmap-andamento.md` | The row of the task, PA-116, PA-117 |
| `docs/test-plan.md` | Finding 1 (looked at again, D233, next in #33); the component tests start here; version |
| `docs/architecture-target.md`, `docs/architecture-review.md` | The hosting of the front end in the cloud is of #308 and not of #31; the job of the pipeline exists |
| `docs/guide/testing.md` | The commands of `web/` (install, `ng serve`, lint, test, build) with their date; the list of services; what the smoke test checks; the correction below |
| `README.md` | Technologies, structure, address of the page, `ng serve` (stop the container `web` first: same port), `Cors:AllowedOrigins` in Compose, `API_URL`, what the smoke test does. Two sentences there are false since #28 and are corrected: that the API does not use the identity provider yet, and that no route asks for authentication |
| `CLAUDE.md` | State of the project; the commands; one pattern (configuration at run time, styles in `styles.css`, a new address that the page calls enters the policy of nginx); `web/` in the row of the testing guide; the count of RK |
| `docs/readme-claude-setup.md`, `docs/guide/cloud.md` | Only with PA-117: seven checks. The same number is in `CLAUDE.md`, `docs/test-plan.md`, `docs/risk-analysis.md` and `docs/threat-model.md` |

Not changed: `docs/requirements-specification.md` (FR-32 and FR-33 stay planned: there is no screen yet), the prototype, the use cases, the test cases, the guide of the API.

**The two small corrections, verified:**

- `docs/guide/testing.md`, "Run every request of the guide of the API": says 53 requests on 2026-12-30. The run of #24, of that day, has 54 (`docs/milestone-1/024-licence-photo-storage/evidence/09-guide-run.txt`). It becomes 54. The other "53 requests" of that page is the session of the client agent, and is right.
- `docs/collaborations.md`, COL-03: one row puts at step 11 two cases. A driver who sent no photo stops at step 10, because the record has no name and the storage is not asked (`GetCNHImageAsync` of `DriverService`); a photo that is not in the storage stops at step 11. The row becomes two.

#303 is open in another conversation and may change `docs/collaborations.md`, the roadmap and the progress page: update the branch from `main` before the merge and run C8 again.

## What this leaves to other issues

- A browser gives the page only a few headers of an answer from another origin. `Retry-After`, `Location` and `Idempotency-Replayed` are not among them, and the API exposes none (`Program.cs`). The first screen that needs one (#33 or #36) adds it to the policy of CORS, with its test.
- CodeQL analyses C# and the workflows, not TypeScript. Adding it is one word in `codeql.yml`, but it would also read every script of `docs/` for the first time, and the check "CodeQL" is required. Not asked by the issue: proposed to the owner as an issue of its own.
- `check-references.mjs` follows references that start with `MotorcycleRental/`, not with `web/`: cite files of `web/` with no line number.

## Decisions for the owner

**Decided by the owner on 2026-12-30: PA-116, Angular 21.**

**Decided by the owner on 2026-12-30: PA-117, yes, "Front end" is a required check of `main`.**

**PA-116. Which version of Angular.** The plan is written for 21, as the title says; the question was asked on 2026-12-30.

| | 21 | 22 (recommended) |
|---|---|---|
| Support ([releases](https://angular.dev/reference/releases), 2026-12-30) | Long-term phase, until 2027-06 | Active until 2027-06, long-term until 2028-06 |
| Cost now | None | The title of the issue, here and on GitHub; Node 24.15 or newer on the machine of the owner, which has 24.12.0 |
| Cost later | An upgrade before June 2027, with the screens written | One year more |

What changes with the choice: the versions in `package.json` (`@angular/*` and angular-eslint 21 or 22, TypeScript 5.9 or 6.0) and the words "Angular 21" in the pages. The structure, the tests and the checks are the same. `.nvmrc`, the pipeline and the image use the newest Node 24, which serves both. If there is no answer when the work starts, it starts with 21.

**PA-117. Whether "Front end" is a required check of `main`.** Recommended: yes, as the six of today.

- **With a yes:** `main.json` gains the line and the pages say seven. The ruleset is applied on GitHub right after the merge, and not before: until then the other open pull requests do not have the job and would wait for it. After the merge they have to be updated from `main` in any case, and get it.
- **Without an answer, or with a no:** `main.json` does not change, because the file has to say what is applied. The three criteria are met all the same. Lint and tests of `web/` going red would not block the button of the merge; the rule of the loop, "CI is green on the pull request", does.

## Not confirmed

A researcher answered the rest on 2026-12-30: CLI 21.2.34 brings Vitest 4, jsdom 28 and no `zone.js`, a failing test ends with 1, the files go to `dist/web/browser`, and angular-eslint 21.4.0 takes ESLint 9 or 10. What is left is seen in the work:

1. What `ng test` ends with when it finds no test file: maybe 0. Seen once in C5, with the tests moved away.
2. That the page runs in a browser under `script-src 'self'; style-src 'self'`. Read in the source of Angular, not seen running: C1.
3. How long a new connection to `http://localhost:8080` takes in a browser on Windows, which tries `::1` first: about 0.3 s by the way Chromium works, not measured. The limit of 5 s is a choice.
4. With PA-116 answered 22: all that was confirmed for the CLI and the lint of 21, again for 22, which needs an angular-eslint of its own major.
