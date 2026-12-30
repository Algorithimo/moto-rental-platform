# Plan of #28: protect the API with tokens and roles

Approach: bdd+tdd

Issue: [#28](https://github.com/Algorithimo/moto-rental-platform/issues/28). It changes what every client of the API receives, with many cases (who asks, for what, with which token), so it starts with scenarios.

Today anybody who reaches the API can do everything. After this issue the API believes only a token signed by the identity provider, and each endpoint says which role may call it. Which driver owns which record stays with #29, and the screens with #32.

## Practice

**Specification by example, with the authorisation matrix as the table of examples.** The matrix below (endpoint by caller) is the specification. One parameterised test runs all of its rows, and another compares the rows with the endpoints the API really has, so a new endpoint with no rule turns the suite red (question 14 of the [threat model](../../threat-model.md)).

The implementation follows test-driven development: one test, seen red, then the smallest code, then the clean-up; one commit for each.

## Alternatives considered

| Alternative | Why not |
|---|---|
| `tdd` alone | The rules are read by people (who may do what). A list of tests would hide the matrix |
| Only an architecture test that asks for a mark on each action | It proves that a mark exists and not what the client receives. Kept as a complement: the comparison of the matrix with the endpoints |
| A real Keycloak in a container for the integration suite | Slower to start, and it cannot be told to be slow, to fail half way or to change its keys. The suite uses a test issuer in memory; the real one is proved by the smoke test and in the browser |
| Leave each endpoint open until it is marked | Forgetting a mark would open an endpoint (TM-04) |
| Ask the provider about each token (introspection) | One more trip in each request, against the target of 100 ms (NFR-16). The delay of a lost role is accepted by the owner (PA-87) |

## Decisions for the owner

Nobody waits for these: each was taken by the recommended option. The first three get the numbers D198, D202 and D203; the others are recorded inside them.

| # | Decision | Other options | Cost of undoing |
|---|---|---|---|
| D198 | **Closed by default.** An endpoint with no mark asks for a signed-in caller; the open ones say so one by one. Public: `/health`, `/health/ready`, the plans, and the document of the API where it is turned on. The rest follows the matrix | The available motorcycles open to everybody (it shows plates, and its query is the heaviest); `/health/outbox` open, as D104 left it (TM-07) | One mark and one row of the matrix for each endpoint |
| D198 | **Who signs up: a caller with the role `driver`** (D181). The answer 409 that says a company number or a licence is already registered **stays**, now only for who signed in. PA-97 keeps what is left: a person who signed in can still learn it. #29 reduces it, because who is already a driver is refused before that check | One sentence for every refusal of the sign-up, which stops telling the person what to correct | One sentence and its tests |
| D198 | **An administrator does not sign up, rent or return** for a driver, and reads drivers and rentals. A person with both roles may do both | Let the administrator do everything | One policy |
| D202 | **What is checked in a token:** signature, issuer, audience and expiry, with **30 seconds** of tolerance between clocks. ADR 0003 recommends 30 seconds; the owner was not asked about this number | 0 seconds refuses good tokens when clocks differ a little; the default of .NET is 5 minutes, which doubles the life of a token | One number |
| D202 | **The setting `Authentication:Issuer` decides alone which issuer is believed**, by a check of our own. By default the library also accepts the issuer that the document of the provider names, so a wrong setting would refuse nobody | Trust the issuer of the document and drop the setting, one setting less: then an address of the document that points to another realm would accept the people of that realm; or keep the setting as the library reads it, which looks like a check and is not one | One function of two lines and its tests |
| D202 | **Keys that cannot be read answer 500**, as ADR 0003 recommends and as ADR 0007 already defines 500. A call to the provider ends after 5 seconds, and the request stops waiting after 10 | 401, the default of the library: a person with a good token is told to sign in again at a provider that is down | One event of the library; the fallback is written in "How a failure of the provider is told" |
| D202 | **A public endpoint does not read the token at all** | Read it when it comes: a public page would then wait for the provider | One condition |
| D203 | **The entry of a request in the log says who called**, by the `sub` of the token (an opaque id), never the name, the e-mail or the token (question 11, TM-05) | Nothing; or a separate audit table, which is more than this issue asks | One field of the entry |
| D203 | **The scripts that start the API with no Keycloak use a small test issuer in Node**, with no package | A setting that turns the protection off, refused: it is what could be left on by mistake; or Keycloak in each script | One file |

Two choices need nobody's answer but are worth knowing: the API **refuses to start** with no issuer configured, and there is **no setting that turns the protection off**.

**The rules of ADR 0003.** The owner confirmed the three on 2026-12-29: a new account becomes a driver and never an administrator; a role taken away is worth until the token expires, about five minutes; a token by user and password exists only in the local environment. They are recorded in this pull request as said in "Records". The owner was **not** asked about the 30 seconds. About the test passwords (D186, PA-94) the owner was told that they are random, in `.env`, and asked for no change; only that is recorded, not an approval of the criterion.

## What is built

### The matrix

"401" is the caller with no valid token; "403" is the caller who signed in with another role. "Yes" means that the request reaches the endpoint, which then answers what it answers today.

| Endpoint | No token | Driver | Administrator |
|---|---|---|---|
| `GET /health` | yes | yes | yes |
| `GET /health/ready` | yes | yes | yes |
| `GET /api/rentals/plans` | yes | yes | yes |
| `/swagger` and its document, where `Swagger:Enabled` | yes | yes | yes |
| `GET /health/outbox` | 401 | 403 | yes |
| `GET /api/admin/motorcycles` and `GET /api/admin/motorcycles/{id}` | 401 | 403 | yes |
| `POST /api/admin/motorcycles` | 401 | 403 | yes |
| `PUT /api/admin/motorcycles/{id}/plate` | 401 | 403 | yes |
| `DELETE /api/admin/motorcycles/{id}` | 401 | 403 | yes |
| `GET /api/admin/notifications` | 401 | 403 | yes |
| `GET /api/motorcycles/available` | 401 | yes | yes |
| `POST /api/drivers` | 401 | yes | 403 |
| `POST /api/drivers/{id}/cnh-image` | 401 | yes | 403 |
| `GET /api/drivers/{id}` and `GET /api/drivers/by-identifier/{identifier}` | 401 | yes | yes |
| `POST /api/rentals` | 401 | yes | 403 |
| `POST /api/rentals/{id}/simulate-return` | 401 | yes | 403 |
| `POST /api/rentals/{id}/return` | 401 | yes | 403 |
| `GET /api/rentals/{id}` and `GET /api/rentals/driver/{driverId}` | 401 | yes | yes |
| An address that does not exist, a method the address does not accept, or a type of content the endpoint does not take | 401 | 404, 405 or 415, as today | 404, 405 or 415, as today |

The last row holds for any role, also where the endpoint is of the other one: routing makes the 405 and the 415 with none of the marks of the endpoint, so only the rule "signed in" applies. So an administrator who sends JSON to the photo gets 415 and not 403; nothing runs in either. The rows of the matrix are asked with the type each endpoint takes, which is `multipart/form-data` for the photo.

Why the public ones are public. The health and the readiness are asked by programs with no person behind them (the check of the container, the smoke test, the script of the deploy), and answer one word. The plans are the price list a person reads before creating an account, come from memory and hold no data of anybody.

`GET /api/drivers/{id}` and the reads of rentals stay open to any driver until #29 ties a driver to a person. This issue does not make that safe, and no page may say so: RK-01 stays open.

### The parts

1. **Package** `Microsoft.AspNetCore.Authentication.JwtBearer`, version 10.0.16, the one the other ASP.NET Core packages of the project use.
2. **`Security/AuthenticationSettings`** (API project), read as the other settings of the API: `Authentication:Issuer`, `Authentication:MetadataAddress`, `Authentication:Audience`, `Authentication:RoleClaim`, `Authentication:RequireHttpsMetadata` (default `true`).
   - `appsettings.json` has the audience `moto-rental-api` and the claim `roles`, which are the same everywhere, and no issuer.
   - `appsettings.Development.json` has the issuer `http://localhost:8180/realms/moto-rental`, the document of the provider at `http://127.0.0.1:8180`, and http permitted.
   - The Compose file gives the same issuer, the document at `http://keycloak:8080` and http permitted (D194).
   - The settings are checked in `Program.cs` by one line right after `builder.Build()`, **before** the migrations at start: a check left to the start of the host (`ValidateOnStart`) runs after them, so the database would be changed by an API that then refuses to start. Nothing is checked before `Build()`: the stage `migrations` of the `Dockerfile` builds the API with only a connection string, and has to keep working.
   - `TokenValidationParameters.IssuerValidator` compares the issuer of the token with `Authentication:Issuer`, letter by letter, and with nothing else (D202).
3. **`Security/Policies`**: three named policies (`Administrator`, `Driver`, `DriverOrAdministrator`) and the fallback policy, which asks for a signed-in caller. The marks go on the controllers and actions, on `/health/outbox`, and `AllowAnonymous` on each open one. `MapInboundClaims` is off and `RoleClaimType` is the setting, changed together (ADR 0003).
4. **Order of the pipeline** in `Program.cs`: log, errors, status pages, CORS, limit of requests and limit of size stay where they are; then the document of the API, which today comes after `UseAuthorization()` and has to move before it to stay public; then `UseAuthentication()` and `UseAuthorization()`; then the `Idempotency-Key`. So:
   - 429 and 413 come before 401: who floods the API with bad tokens is stopped by the limit;
   - a 401 carries the CORS headers, and a preflight asks for no token;
   - a 401 or a 403 is never kept under an `Idempotency-Key`.
5. **The body of 401 and 403** comes from `ErrorAnswer.From(int)`, through the status pages that already exist: two new sentences and no writer of its own. The header `WWW-Authenticate: Bearer` goes with no detail of why the token was refused: the library writes the reason there by default, so `IncludeErrorDetails` is turned off.
   - 401: "Sign in to do this. If you had signed in, sign in again: your session may have ended."
   - 403: "Your account is not allowed to do this. Use an account with the right role."
6. **Who called**, in the only entry a request writes (`RequestLoggingMiddleware`): the `sub`, through `LogValue.CleanAndCut`, or `anonymous`. The library adds an entry of its own for a refused token, at Information. With `appsettings.json` it is not written, because `Microsoft` is at Warning there; in Development it is, and stays: it helps who develops and has no token and no personal data.
7. **The document of the API**: the operations that ask for a token show the lock, the role, 401 and 403, all read from the marks of the endpoint in `RefusalDocumentation` and beside it, so nothing is written twice. Two ways to sign in on the page: paste a token, always; and "Authorize" with the sign-in page of the provider (authorization code with PKCE, client `moto-rental-web`), when `Swagger:AuthorizationUrl` and `Swagger:TokenUrl` are set. They are settings because, in Compose, the document the API reads gives internal addresses the browser cannot open.
8. **Compose**: the API gets the settings and does **not** wait for Keycloak to start. It reads the keys at the first token.

### How a failure of the provider is told

The library answers 401 when it cannot read the keys. To answer 500, the event `OnMessageReceived` does this:

1. On an endpoint marked `AllowAnonymous`, it says "no result": the token is not read and the provider is not asked.
2. With no `Authorization: Bearer`, it does nothing: 401 comes at once.
3. With one, it waits for the keys (`ConfigurationManager.GetConfigurationAsync`), 10 seconds at most. When they are in memory it does not wait.
4. When they cannot be read, the exception leaves the event and `ErrorHandlingMiddleware` answers 500 with "An error occurred while processing your request", as for any failure of ours. In Development the answer has the message of the exception instead, as today. The log gets **two** Errors for one such request, one of the library and ours; both are kept, because it is a failure and not a refusal.

**How the 10 seconds are kept.** Two things are needed, because the library obeys a cancellation only while a request waits in line. The reading itself runs without it: two calls (the document, then the keys), each ending at 5 seconds (`BackchannelTimeout`), and each made again once after a 408 or a 503.

- The wait is cut from outside: `GetConfigurationAsync(token).WaitAsync(limit)`.
- The same limit, joined with the end of the request, is given as the `token`, so who is in line leaves the line. Without it, each request already answered would stay there and make its own reading later, one after another.

So at most one reading goes on after its request was answered. It ends by its own limits, and when it succeeds the keys stay in memory for the next request. The two limits are values of `AuthenticationSettings` that only a test changes; they are not settings of the configuration.

`/health/ready` does **not** ask the provider: with the keys in memory the API serves while the provider is down, and taking it out of service would turn a small failure into a complete one.

## Behaviour (BDD)

"Refused with 401" and "with 403" always mean: problem details with the sentence above, nothing written to the database, nothing kept under an `Idempotency-Key`, one entry of ours in the log.

### Who may do what (criterion 1)

```gherkin
Scenario Outline: The matrix
  Given a caller <who>
  When they call <endpoint>
  Then the answer is the one of the matrix
  # every row of the matrix, with no token, with only "driver" and with only "admin"

Scenario: An administrator registers a motorcycle
  Given a person whose token has only the role admin
  When they register a motorcycle with valid data
  Then the answer is 201 and the motorcycle and its event are stored

Scenario: A driver tries to register a motorcycle
  Given a person whose token has only the role driver
  When they register a motorcycle with valid data
  Then the answer is 403
  And there is no motorcycle and no event

Scenario: From the sign-up to the return, with two people
  Given an administrator who registered a motorcycle
  And another person, who has only the role driver
  When that person signs up, sends the licence photo, lists the available motorcycles, rents, simulates the return and returns
  Then each step is answered as it is today

Scenario: The administrator tries to sign up as a driver
  When a person with only the role admin sends a valid sign-up
  Then the answer is 403 and no driver is stored

Scenario: A person with both roles
  When they register a motorcycle and later rent one
  Then both are accepted

Scenario: A signed-in person with no role
  Given a good token with no claim "roles"
  When they list the available motorcycles
  Then the answer is 403

Scenario: Roles only where Keycloak puts them by default
  Given a good token with admin in "realm_access" and not in "roles"
  When they list the motorcycles of the administrator
  Then the answer is 403

Scenario: A sign-up with a company number that exists
  Given a driver already registered with that number
  When another signed-in driver sends it
  Then the answer is 409 with the sentence of today
  And with no token the answer is 401, whether the number exists or not
```

### What stays open (criterion 2)

```gherkin
Scenario Outline: A public address
  When somebody with no token asks for <address>
  Then the answer is 200
  # /health, /health/ready, /api/rentals/plans, and /swagger where it is turned on

Scenario: A public address with a bad token
  When somebody asks for the plans with an expired token
  Then the answer is 200, and the provider is not asked

Scenario: An address that does not exist
  Then with no token the answer is 401
  And signed in it is 404, with the sentence of today

Scenario: The browser asks permission before the request
  When the front end sends a preflight for a protected endpoint
  Then it is answered as today, with no token
  And a 401 of that endpoint carries the CORS headers

Scenario: A new endpoint with no rule
  Given an endpoint that nobody marked
  Then it asks for a signed-in caller
  And the suite fails until it has a row in the matrix
```

### Which token is believed

```gherkin
Scenario Outline: A token that is not good
  Given a token <defect>
  When it is sent to the available motorcycles
  Then the answer is 401, and neither the answer nor its headers say what is wrong with it
  # signed by another key; not signed; another issuer; another audience (an identity token of the front end
  # is this case); no expiry; text that is not a token; two Authorization values; expired 31 seconds ago or more

Scenario: The setting decides who is believed, and not the document of the provider
  Given an API whose Authentication:Issuer is not the issuer the document of the provider names
  When a token of the issuer of the document, well signed, is sent
  Then the answer is 401

Scenario: Only the content of a type the endpoint takes
  Given a person with only the role admin
  When they send JSON to the address of the licence photo
  Then the answer is 415, and with no token it is 401
  And when they send a photo as multipart/form-data the answer is 403

Scenario: The clocks differ a little
  Given a token that expired 20 seconds ago
  Then it is accepted

Scenario: The day of the business does not decide the life of a token
  Given an API whose business clock is years ahead
  Then a token given now is accepted
```

### When time passes or a request is repeated

```gherkin
Scenario: The token ends while the request runs
  Given a rental accepted by the check of the token, waiting in the database
  When the token expires before it ends
  Then the answer is 201 and the rental is stored: the token is checked once, at the start

Scenario: A role is taken away
  Given a token given before the role was removed
  Then until it expires the operation is accepted, and what was done stays
  And with the next token, which does not have the role, the answer is 403

Scenario: The answer was lost, and the token was renewed before the repeat
  Given a rental created with an Idempotency-Key whose answer never arrived
  When the same request is repeated with the same key and a new token of the same person
  Then the kept answer 201 is given again, and there is one rental

Scenario: A refusal is not kept
  Given a rental refused with 401 for an expired token, with an Idempotency-Key
  When it is repeated with the same key and a good token
  Then it runs and answers 201: the refusal was not kept
```

### When the provider fails

| # | Situation | What the client receives | What is stored | Next request |
|---|---|---|---|---|
| F1 | It is down and the API has the keys | A good token: the usual answer | What the request asks | The same, until the API restarts |
| F2 | It is down and the API has no key (it has just started) | With a token: 500. With none: 401 at once. Public: 200 | Nothing | Asks again; when the provider is back, the answer is the usual one, with no restart |
| F3 | It accepts the call and never answers | 500 when the limit of the call ends, about 5 seconds | Nothing | As F2 |
| F4 | F3, with ten requests at once | Each receives 500 within about 10 seconds: the first at 5, the others when their own reading ends or when their 10 seconds, the line included, are over. Public endpoints and requests with no token do not wait | Nothing | As F2. The line is empty: no reading of a request already answered comes later, except the one that was running |
| F5 | It fails half way: the document is read, the keys are not | 500 | Nothing, and no half configuration is kept in memory | As F2 |
| F6 | It answers slowly, in less than the limit | The usual answer, late | What the request asks | At once: the keys are in memory |
| F7 | It changed its keys | The first token of the new key: 401, and it asks for a new reading, which always happens the first time. The next is answered as usual | Nothing in the refused ones | A second forced reading waits 5 minutes from the last attempt, and any token that names an unknown key spends it. So after such a token, a change of keys can refuse good tokens for up to 5 minutes. Accepted for the local stack, where nothing changes the keys; #30 looks at it again |
| F8 | It fails when the API reads the keys again | Tokens of the known keys: the usual answer. Of the new key: 401 | Nothing in the refused ones | The attempt that failed also counts: 401 for the new key until 5 minutes later, then as F7 |
| F9 | The client leaves while waiting for the keys | Nobody receives the answer, and the operation never started | Nothing | In line, it leaves the line. If it was the one reading, the reading goes on, and serves the others |
| F10 | A flood of tokens that are not good | 401, then 429 by the limit of requests, before the token is read | Nothing | As the limit says |
| F11 | The issuer is not configured | The API does not start, and the message names the setting | Nothing, the migrations neither: the check comes before them | – |
| F12 | The issuer configured is not the one of the token | 401 for every token, by our own check (D202). With the library alone these tokens would be accepted when the address of the document is right | Nothing | The same, until the setting is corrected. The smoke test finds it (RK-57) |
| F13 | It answers after the request stopped waiting (the reading was done and its result lost to that request) | 500 | Nothing, and the operation never started | At once, with no new call: the keys the late reading brought are in memory |

500 is an answer that exists (ADR 0007) and says what happened: the system could not do its work. No new status is made up.

### Swagger (criterion 3)

```gherkin
Scenario: Sign in on the page
  Given the local stack, opened at http://localhost:8080/swagger
  When the person chooses Authorize and signs in as the test administrator
  And runs GET /api/admin/motorcycles on the page
  Then the page shows 200

Scenario: Paste a token
  When the token of get-token.sh is pasted instead
  Then the page shows 200

Scenario: What the document says
  Then each protected operation shows the lock, who may call it, 401 and 403
  And the public ones show none of these
```

## Test plan (TDD)

Levels: **U** is a unit test, with no container; **I** is an integration test, the API in memory with PostgreSQL in a container; **S** is the smoke test, with the real Keycloak. In U and I the provider is replaced.

### What the tests need

- **`Support/TestIssuer`**: a provider in memory, given to the library as the handler of its calls (`BackchannelHttpHandler`). It makes an RSA key at each run, so no key is versioned, serves the document and the keys, makes tokens with the claims a test asks for, and counts the calls. A test can tell it to be down, slow, silent, to fail at the second call, or to change its key.
- **The clients of today.** 540 tests and about 29 files ask for a client with no token. One subclass of `WebApplicationFactory<Program>` gives each client a token with both roles in `ConfigureClient`, calling the one of the base class, so those tests do not change. `ApiFixture` creates two factories, the one of the suite and the one of `NewHost`: both become of this class. This hides a wrong role on purpose: the matrix, which uses tokens of one role, is what sees it.
- **The clock.** The suite runs with a fixed clock in 2030 and tokens use the clock of the system. One test proves that the first does not decide the life of a token.

### Order

| # | Test | Level | Proves |
|---|---|---|---|
| 1 | `AuthenticationSettingsTests.The_issuer_is_required_and_the_message_names_the_setting`; the document address comes from the issuer when not given; https is required by default | U | F11 |
| 2 | `StartupTests.The_api_does_not_start_with_no_issuer_and_does_not_touch_the_database`: with the migrations at start on and the name of a database that does not exist, which still does not exist after the failure. That the stage `migrations` works is shown by the build of the image (V3) | I | F11 |
| 3 | `TokenTests.A_good_token_is_accepted` on one endpoint, marked first | I | The way of the token, from end to end |
| 4 | `TokenTests.With_no_token_the_answer_is_401`: problem details, the sentence, `WWW-Authenticate` with no detail | I | 401 |
| 5 | `TokenTests.With_another_role_the_answer_is_403`, and nothing is stored | I | 403 |
| 6 | `AuthorizationMatrixTests.Each_row`: every row, with three callers; the photo as `multipart/form-data`; 404, 405 and 415 for any role. The status of each "yes" is written in the test (200, 400 or 404) and not asked of the API, which would agree with itself if it refused everybody. Red, then the marks, one group of endpoints at a time | I | Criterion 1 |
| 7 | `AuthorizationMatrixTests.Every_endpoint_has_a_row`: it reads `EndpointDataSource`, as `EveryEndpointTests` does. Seen red with an endpoint added on purpose | I | Question 14 |
| 8 | `AuthorizationMatrixTests.An_endpoint_with_no_mark_asks_for_a_signed_in_caller`, with an endpoint only the test has | I | Question 3 |
| 9 | `PublicAddressesTests`: each public address with no token and with a bad one; the provider was asked zero times; unknown address; preflight; CORS headers of a 401 | I | Criterion 2 |
| 10 | `TokenTests.A_token_that_is_not_good_is_refused`: one case for each defect; 20 seconds and 31 seconds after the end; the business clock. `TokenTests.The_issuer_of_the_setting_decides_and_not_the_one_of_the_document` (F12), seen red with the check of the library alone. Two `Authorization` values are asked of the real web server too (`OnTheWebServer()`) | I | D202 |
| 11 | `TokenTests`: no role, role only in `realm_access`, both roles | I | D182 |
| 12 | `TwoPeopleTests.From_the_sign_up_to_the_return` | I | The path of the product with real roles |
| 13 | `ProviderFailureTests`: F1, F2, F5, F6 | I | 500, and recovery with no restart |
| 14 | `ProviderFailureTests.Ten_requests_and_a_silent_provider`: F3 and F4, with short limits, and the values of production asserted apart. The test issuer counts the calls: after the ten answers no more than one reading is still running and none starts. `A_late_answer_of_the_provider_serves_the_next_request`: F13 | I | The wait ends, and nothing is left in line |
| 15 | `ProviderFailureTests`: F7, F8, F9. In that host the interval between forced readings is 1 second, the least the library takes, and a test shows that inside it the new key is still refused | I | Change of keys |
| 16 | `LimitsAndTokensTests`: 429 and 413 before 401 | I | F10 |
| 17 | `IdempotencyTests`: a 401 is not kept; the repeat with a new token gets the kept answer | I | Repeat |
| 18 | `TokenTests.The_token_ends_while_the_request_runs`, with `HeldTransaction`, a token that ends in a few seconds and the tolerance set to zero in that host | I | One check, at the start |
| 19 | `RequestLogEntriesTests`: the `sub`, cleaned and cut; `anonymous`. `RequestLogTests`: with the levels of `appsettings.json`, still one entry, also for a refused token; no name, e-mail or token in it | U, I | TM-05 |
| 20 | `ApiDocumentTests`: lock, role, 401 and 403 on the protected operations only, and compared with the marks of the endpoints; sign-in addresses only when set | I | Criterion 3, the document |
| 21 | `EveryEndpointTests`: its table of statuses gains 401 and 403 | I | One table of statuses |
| 22 | `test-issuer.test.mjs`: the document, the keys and a token that agree; it listens on `127.0.0.1` only | Node | The scripts |
| 23 | `smoke-test.sh`: with no token 401, with the token of the driver 403, with the one of the administrator 201; `/health` and `/health/ready` with no token; the token has a `sub` | S | The real Keycloak, its issuer and its keys |

A test of a rule that comes ready from the library may start green. It is then seen red by a change on purpose (tolerance of 5 minutes, audience not checked, a mark removed, `MapInboundClaims` on), and the output goes to `evidence/`.

Tests 3 to 5 come before the fallback policy, so the whole suite stays green at each commit. The client with a token enters the fixtures before the marks.

## Scripts and tests that break

| What | Runs in the pipeline | What happens to it |
|---|---|---|
| Integration suite | yes | The client of the fixtures carries a token |
| `MotorcycleRental/smoke-test.sh` | yes | Asks for the tokens before the first `POST`; gains test 23 |
| `docs/issues/004-dotnet10/run.sh` and `scenario.mjs` | no, by command | Start the test issuer and send a token. Its expected output changes only in what the issue changes (401, 403, the document); the diff is read line by line and saved |
| `docs/milestone-1/281-pages-match-code/run-guide.sh`, `run-guide.mjs`, `MotorcycleRental/docs/Guia_API.md` | no | The guide gains the step of the token; the script uses the test issuer |
| `perf/outbox-baseline.sh` and `.js` | no | The test issuer; a token of the administrator for the registration and for `/health/outbox` |
| `docs/milestone-1/192-rental-creation-time/measure.mjs` | no | A token: `CLAUDE.md` still names it as the way to count trips |
| `docs/milestone-2/039-redis-cache/measure/` (`up.sh`, `lists.js`, `run-trips.sh`, `trips.mjs`) | no | A token: #312 measures with it again |
| `perf/response-time.js` | no, by hand | Reads the tokens from the environment and stops with a clear message when they are missing. A long run needs a token that lives longer than five minutes: with the test issuer that is a parameter |
| `docs/milestone-1/212-one-conversion/measure.mjs`, `docs/milestone-1/180-business-day/container-check.sh`, `docs/milestone-2/027-local-identity-provider/evidence/checks.sh` | no | **Not changed**: records of closed issues. They run on the commit of their time, and `result.md` says so |
| `MotorcycleRental/client-agent/` and its network in the Compose file | no | See below |
| `docs/milestone-1/056-outbox/migration-check.sh`, `docs/milestone-1/073-idempotency-key/migration-check.sh`, `docs/milestone-1/162-migration-identity/local-transition-test.sh` | no | Not changed: they run the migrations and do not call the API |

The test issuer is one file, `docs/tools/test-issuer.mjs`, beside the other Node tools: the pipeline already runs the `*.test.mjs` tests. It listens on the machine only, makes its key at each start, and is never an image or a service of the Compose file.

**The client agent** lives in a network that reaches only the API and its proxy. It needs a token, so Keycloak joins that network, `run.sh` starts it too, `NO_PROXY` names it, and `charter.md` says how to ask for a token and that it ends in five minutes. The agent then reaches one more service: the row TM-43 and the drawing are corrected in the same pull request. Checked with `curl` inside its container, because running the agent spends the credential of the owner.

### In a guarded path, so not planned here

- `.github/workflows/response-time.yml` runs `perf/response-time.js` by hand and passes no token. It would stop with the message. The published environment is off, so nothing breaks today: PA-100.
- `infra/api.json` gives the API no issuer. An image with this change would **not start** in the cloud until #30 and #308 add the settings. It fails closed, which is what question 18 asks for: PA-100.
- `infra/smoke-test-api.sh` and `.github/workflows/deploy.yml` ask only for `/health`, `/health/ready` and `/swagger`, which stay public: nothing to change.
- `.github/workflows/ci.yml` needs no change: the new tests enter by the suites, the smoke test and the `*.test.mjs` step it already has.

## Check on the local stack

All of it runs in **one separate copy** of the stack, and nothing of the development stack is stopped or removed. The copy is made by `evidence/local-copy.sh`, which starts from `docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh` and differs in one thing: it moves only the ports of the database, of pgAdmin and of the broker. The API stays on 8080 and Keycloak on 8180, because the issuer, the redirects and the CORS origins of the realm are fixed there. The project, the containers, the images, the volumes and the `.env` are of the copy, so V3 runs there too: by itself `smoke-test.sh` uses the names of the development containers. The script stops when 8080 or 8180 is taken, and at the end compares what belongs to others with before.

The page of Swagger is opened at `http://localhost:8080` and not at `127.0.0.1`, which the realm does not accept.

| # | Check | Expected | Evidence |
|---|---|---|---|
| V1 | `dotnet restore MotorcycleRental/MotorcycleRental.sln -p:AuditAsError=true`, after the package | No advisory | `01-restore.txt` |
| V2 | Whole suite, and the red of each change made on purpose | Green; each break red | `02-suite.txt`, `03-deliberate-breaks.txt` |
| V3 | `bash MotorcycleRental/smoke-test.sh` | `SMOKE TEST PASSED` | `04-smoke.txt` |
| V4 | The matrix by `curl`, with the tokens of the two test people | As the matrix; no token printed | `05-matrix.txt` |
| V5 | Keycloak stopped, with keys in memory; then the API restarted; then Keycloak back | F1, F2, and the recovery with no restart | `06-provider-down.txt` |
| V6 | Swagger, in the browser, as the administrator | 200 for a protected endpoint, and the image opened and looked at before it is saved | `07-swagger.png` |
| V7 | The log of V4 | The `sub`; no name, e-mail or token | `08-log.txt` |
| V8 | The scripts of the table above, each once | They end well | `09-scripts.txt` |
| V9 | `check-artifacts.mjs`, `check-references.mjs`, `check-roadmap.mjs`, `check-plan.mjs`, `check-architecture.mjs` (#84), `check-use-cases.mjs` (#85) and `docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs` (#86), run after #28 is in the closed list of `docs/roadmap.html` | 0 problems and 0 differences | `10-pages.txt` |

Before a commit, the evidence is searched for tokens, passwords, and paths of the machine.

## Records, in the same pull request

The branch has `main` at `bdd6d2a`, with #86. Its numbers follow the ones of #86 and, after the merge of #87, which took D199 to D201, PA-98 and PA-99, are: D198, D202 and D203, PA-97 and PA-100, RK-57, T64. The changes of the pages are small.

| Page | Change |
|---|---|
| `docs/milestones.md` | D198, D202 and D203. **D183**: the row says that the owner confirmed on 2026-12-29 that a new account becomes a driver and never an administrator, and that the password grant is only local. The other parts of the row (test people from the realm file) were not asked. **D186**: "told to the owner on 2026-12-29 that the passwords are random in `.env`; the owner asked for no change". Row D104: what D198 changed in `/health/outbox` |
| `docs/milestone-2/roadmap-andamento.md` | **PA-87**: state CONFIRMED by the owner on 2026-12-29 (the delay of about five minutes), and in "Chosen" the tolerance of 30 seconds, taken in #28 and not asked. **PA-94**: the same sentence as D186, still open. The observation of T58 about #27 says "waits for the owner (PA-94)": corrected to the same. Row T64; PA-97 and PA-100; PA-96 says "the 17 issues it lists", and #28 leaves the list; the notes of the reviewers below |
| `docs/functional-test-cases.md` | See "The functional test cases" below |
| `docs/adr/0003-identity-provider.md` | "Decided by": the three rules confirmed by the owner. "The passwords ... (D186, not answered by the owner)": corrected. A dated section says what #28 found: status, tolerance, that the setting of the issuer decides only by our own check, how the wait is cut, and when keys are read again |
| `docs/threat-model.md` | TM-04, TM-05, TM-07 and TM-45 with their new state and test; TB-1 and TB-7; the actors; TM-43; the arrow of the keys, which becomes true; the answers to questions 1 to 4, 8, 10, 11 and 14; the counts; the sentence on question 12 that says D186 was not answered |
| `docs/risk-analysis.md` | RK-01 stays open, for #29. **RK-57**: the API depends on the provider to know its callers: down after a restart, or an issuer configured wrong, stops everybody. The count goes to 41, here, in `CLAUDE.md` and in the threat model |
| `docs/architecture.md`, `docs/system-use-cases.md` | The column "Today" of the endpoints, the statuses 401 and 403, and every "planned (#28)" and "decided in #28", which the checkers refuse once the issue is closed. The requirements stay not met while #29 and #30 are open |
| `docs/requirements-specification.md`, `docs/process.md`, `docs/test-plan.md` | FR-30, FR-31, divergence 7 and the row of RK-01: what is done and what is left. The `path:line` references that moved, here and in `docs/diagnosis.md`, read against the text |
| `README.md`, `MotorcycleRental/docs/Guia_API.md` | How to call the API with a token, the settings, what is public; the claims that the API does not read the token |
| `docs/guide/testing.md`, `CLAUDE.md` | State; the pattern of the marks and of the matrix; the token of the tests; the test issuer; the counts of tests |
| `docs/roadmap.html`, `docs/roadmap.md` | #28 closed |

The plans and results of #26 and #27 say "waiting for the owner". They are records of their day and are not rewritten; the pages above are the ones that say how it is now.

**PA-97**: the sign-up tells who signed in that a company number or a licence is registered. Chosen: it stays; #29 looks at it. **PA-100**: the measurement workflow has no token and the cloud template has no issuer; chosen: left to the migration (#30, #308), because both are guarded and nothing runs there.

### The functional test cases

The rule of `docs/functional-test-cases.md` is that who changes a flow updates its cases, and #28 is the first to do it. The flows of SUC-01 in `docs/system-use-cases.md` change first (what was planned or to be decided in #28 becomes what the API answers), then the cases:

| Case | Flow | New state, and what proves it |
|---|---|---|
| FT-001 | main | Partly checked by `smoke-test.sh`, which now also shows that the API reads the role; the application waits for #32 |
| FT-004 | A3 | Partly automated: the 401 of a token that ended is test 10; the renewal by the application waits for #32 |
| FT-005 | A4 | Automated: F1, test 13 |
| FT-007 | E2 | Automated: tests 4 and 10, on the registration of M1, with nothing stored |
| FT-008 | E3 | Automated: test 5, the same |
| FT-009 | E4 | Partly automated: a token with the role and the next one without it, test 11; that the provider takes the role away is not asked by a .NET test. "Then" says 30 seconds of tolerance |
| FT-010 | E5 | Partly automated: the request to the API is F2, test 13, and "Then" says 500 and nothing stored. That nobody signs in is seen by hand in `checks.sh` of #27, and a renewal is not asked for |
| FT-011 | E6 | Automated: F7, test 15 |

So tests 4, 5, 10, 11, 13 and 15 register M1 of that page, and check what is stored. In the same page:

- **"The sign-in is said once, here"**: since #28 each "given" of sections 4 to 6 has a person signed in with the role of the precondition; that the driver is the one who signed in waits for #29. It also says that the tests of section 8 use a person with both roles, and that `AuthorizationMatrixTests` proves the role of each endpoint.
- **Section 7**: the row "401 and 403, none yet" gets the two sentences, as its row in section 3 of the system use cases; the 500 gains the keys that cannot be read.
- **Section 8**: one row for each new test that proves a case.
- **Section 9**: the row of #28 goes away; FT-004 joins the ones proved in part only because the rest is planned; FT-009 joins FT-006 and FT-010 in the group of the sign-in asked in part.
- **Section 10**: the counts of the states and of the tests, as the script counts them.

### The notes of the reviews of #27 and #86

| # | Note | Where |
|---|---|---|
| 1 | `get-token.sh` does not read `export NAME=`, which `init-env.sh` accepts | **Here**: the smoke test and the client agent now depend on it. One line, seen failing first |
| 2 | `check-realm.sh` does not see `admin` made a composite of `driver` | **Here**: from now on that role decides who is an administrator (TM-45). It refuses a role `driver` that holds others, seen failing with a changed file |
| 4 | The arrow of the keys in the drawing of `threat-model.md` | **Here**: it becomes true |
| 5 | The paragraph of the smoke test in the README says "Executado em 2026-12-22" | **Here**: the paragraph changes with the smoke test |
| 3 | The worker stopped once with the files of `main`, with no output kept; reproduced by the reviewer 3 of 3 with RabbitMQ at 0.5 CPU | Registered in `roadmap-andamento.md`; not an issue of the sign-in |
| 6 | `15-console.jpg` shows the users of the realm `master` and not the test people | Registered in `roadmap-andamento.md` |
| T63 | In `docs/milestone-2/086-functional-test-cases/evidence/03-cases-against-tests.md`: the part of `checks.sh` of #27 that serves FT-006 and FT-010 only prints its result and does not judge it, and the page says "by hand" but not that the output must be read | Registered in `roadmap-andamento.md` |

## Not confirmed

What this plan says about ASP.NET Core 10.0.16 and about IdentityModel 8.19.2, which it brings, was read in the source at those versions during the planning, and not seen running: the tests show it. No advisory was found for them; V1 proves it. What is left:

1. That `IssuerValidator`, once given, is asked **instead of** the comparison with the document of the provider, and not after it (10). If it is not, the same comparison goes in the event that receives the token already checked (`OnTokenValidated`), with the same answer 401.
2. The check of the role by the policies, with `RoleClaimType` changed and `MapInboundClaims` off (11).
3. What the real web server gives the API when the header `Authorization` comes twice (10). A second value that is empty is skipped by the library, so the token is accepted: it is the same token, and nothing is opened.
4. That `dotnet ef` stops at `builder.Build()` and does not reach the check of the settings after it (the build of the image, V3).
5. The page of Swagger with two ways to sign in, and the call of the browser to the token address of Keycloak (V6).
6. The `sub` in the token of `moto-rental-web`. For `moto-rental-cli` it was seen in #27, with no `openid` scope (V6 and V7).
7. That the client agent reaches Keycloak from its network, with the issuer unchanged (V8).
8. How much the smoke test and the suite grow in time: measured and written in `result.md`.
