# Plan of #26: ADR-0003, identity provider

Approach: verification

The deliverable is a decision record. No code of the platform changes, so there are no scenarios and no unit tests.

## Practice

**Architecture decision record**, as the issue names, in the [template](../../adr/0000-template.md) of the repository: context, options with the good and bad of each, decision, consequences, sources with the date they were read. Two additions:

- a short part that goes from the simple to the complex, because the record is also study material;
- one small check by running Keycloak, for the one claim that later issues build on: how the role appears in the token.

The research has a limit: four candidates, one round of official pages. What is not found is written as not found.

## Alternatives considered

| Alternative | Why not |
|---|---|
| A prototype of the whole sign-in, and the record after it | That is #27 and #28. Here one throwaway container answers the only question that reading leaves in doubt |
| A record that also chooses the published provider | The owner left it to the migration (#30). Prices and limits read today would be old by then |
| A scored table with weights | The local provider is already chosen; a score would dress up a decision that is made. A table of facts is enough |
| The study part in a page of its own under `docs/Estudos/` | The comparison could not be followed without the other page open. The study guide gets one row that points to the record |
| The record alone, with no check | The place of the role in the token depends on settings, and #28 is written against it |

## What the owner decided

On 2026-12-29, not reopened here:

1. Keycloak is the local provider now.
2. The provider of the published environment is chosen in the migration (Milestone 5, #30), not in this record.
3. Everything runs locally and at no cost; nothing is created or turned on in Azure.
4. Only a person who signed in registers as a driver, once, and for themself.

### The first acceptance criterion is met in part

The criterion asks for the provider "for local and for cloud use". The local half is met. The other half is not, by decision 2.

| Where | What it says |
|---|---|
| ADR, section "Decision" | "Local: Keycloak. Published environment: not chosen. By decision of the owner on 2026-12-29 it is chosen in #30, with a record of its own; the questions it has to answer are at the end of this record." |
| `result.md` | A table with the two criteria. First: "met in part, by the choice of the owner: local named, published left to #30 (PA-86)". Second: "met", with the evidence |
| Progress page | PA-86, open until #30 |
| #30 | The text under "Texts for the issues" below, because today it says "chosen in ADR-0003" |

#30 writes a new record, because choosing the published provider is another decision, with options of its own. ADR 0003 then gets a dated line at its end that links to it.

## Decisions of this plan

Taken by the recommended option, to be confirmed by the owner. They enter the table of `docs/milestones.md`.

| # | Decision | Why, and what was not chosen |
|---|---|---|
| D181 | Chosen by the owner on 2026-12-29: the four points above (#26, #29, #30) | One row, marked as his |
| D182 | A role reaches the API in one claim at the top level of the access token, a list with the values `admin` and `driver`. Its name is `roles`, and the API reads that name from a setting. In Keycloak they are roles of the realm, copied there by a mapper, and each client may see only those two. The token names the API as its audience: `moto-rental-api` | The API reads one flat claim and does not know which provider wrote it. The name is a setting because Auth0 drops a claim called `roles` and asks for a name of its own. The two roles are listed for each client because, by default, Keycloak also writes its internal roles in the list; the API ignores any other value in any case. Not chosen: the default place of Keycloak, nested inside `realm_access`, which would put a detail of one provider in the API; roles by client, which help when one provider serves several APIs |
| D183 | Who creates an account gets the role `driver` by itself; nobody gets `admin` by signing up. The two people of the demonstration come from the realm file read at start, each with the role written there. **Locally**, an access token lasts five minutes, and one client, for the documented command, uses the password grant | Five minutes is a choice for Keycloak only: Microsoft Entra accepts no less than ten, so #30 sets the published value. The password grant is a deviation from RFC 9700, which says it must not be used: #27 needs a token with no browser, and the client exists only on the machine. Not chosen: the API giving the role through the administration of Keycloak, which would put a powerful secret in the API; no role for drivers, which leaves "wrong role" with no meaning in #28. The role `driver` says "may use the side of the driver"; the driver record is a second step (#29) |

Open points:

- **PA-86.** The published provider is not named. Chosen: #30 compares and decides. Other option: decide now. If changed: a new record and the text of #30.
- **PA-87.** A role that was taken away still works until the token ends: five minutes locally, plus the tolerance of the clock. The default tolerance of .NET is five minutes more, which doubles it; recommended to #28: 30 seconds. Chosen: accept that delay. Other option: ask the provider at each request, one more trip each time, against the target of 100 ms (NFR-16). If changed: the validation of #28.

RK-52 is **not used**: RK-01 covers the missing sign-in, and "what works with the local provider may not work with the published one" is a consequence of the record and a question of #30.

## The record

`docs/adr/0003-identity-provider.md`, title "The local identity provider is Keycloak, and the role reaches the API in the claim `roles`". Status: accepted. "Decided by" says which part is of the owner (D181) and which was taken under the standing instruction (D182, D183). It has the sections of the template, in this order, with the ones marked "added".

### 1. Context and problem

Two roles, an API that asks nobody who they are (RK-01), FR-30 and FR-31, no cost, no cloud account.

### 2. From the simple to the complex (added)

Each step is one row: what it is, what it solves, **what still fails**, which is the reason for the next. Each term is defined where it first appears.

| Step | What still fails |
|---|---|
| 0. No sign-in, as today | Anyone is the administrator |
| 1. One secret shared by the administrators | Nobody knows which person acted, and it cannot tell one driver from another |
| 2. A table of users with passwords in the platform | The platform keeps passwords, recovery, lockout and sessions, which is easy to get wrong and is not its business |
| 3. A signed token: the API checks a signature and does not read a password at each request | Somebody still has to check the password and sign |
| 4. An identity provider: a separate program that does that, and the API only trusts its signature | Each provider could speak its own language |
| 5. OpenID Connect, the common language, on top of OAuth 2.0 | A token taken from a browser can be used by who took it: short life, and the code flow with PKCE (#32) |

Terms to define at first use, in one plain sentence each: authentication, authorisation, identity provider, token, access token, ID token, refresh token, JWT, claim, signature and public key, OAuth 2.0, OpenID Connect, issuer (`iss`), subject (`sub`), audience (`aud`), role, realm, client, scope, protocol mapper, authorization code flow, PKCE, self-service sign-up, monthly active user, tenant.

A small sequence drawing (Mermaid) follows the table: person, front end or Swagger, Keycloak, API.

### 3. Decision drivers

In order: works on a clean clone with no account and no cost; two roles in the token; a person can create an account alone; the API is not tied to the provider; memory and start time on the machine of a developer; what is learned from it.

### 4. Options considered

| Option | Why it is there |
|---|---|
| A. Keycloak in a container | The self-hosted option the issue asks for |
| B. Microsoft Entra External ID | The Microsoft offering for customer identities the issue asks for |
| C. Auth0 | A hosted provider that is not of the cloud of the project |
| D. Our own provider, with ASP.NET Core Identity and OpenIddict | The road of step 2 done well, inside .NET |

One sentence each for what is left out: Azure AD B2C (closed to new customers since 2025-05-01), Microsoft Entra ID for employees, Duende IdentityServer (the same kind of option as D, with a commercial licence for production; it is free for personal projects, so the price is not the reason), `dotnet user-jwts` (it makes test tokens and is no provider), other self-hosted servers (the limit of the research).

One table with the four, a source link and date for each cell that states a fact of a product:

| Compared | Why it matters |
|---|---|
| Cost and licence | NFR-02 |
| Works with no internet and no account | The clean clone of #27 |
| Sign-up by the person alone | Step 3 of the happy path |
| Where the role is defined, and in which claim it arrives | D182 |
| Whether a new person can get a role with no hand work | D183 |
| Settings kept in a versioned file | #27, and Terraform in Milestone 5 (D180) |
| What it asks of the machine, or of who keeps it running | The cost that is not money |

The table names no winner for the published environment, and says that prices and limits are of the day they were read.

### 5. Decision

Keycloak for local use, tied to the drivers; the published one not chosen; D182 and D183. Then "How the role reaches the API token", in four numbered steps: the role is given to the person in Keycloak; the mapper writes it in `roles`; Keycloak signs; the API checks and reads `roles`. With the example of the token from the check (the content only, never the signed token).

What the realm file needs for that, found in the research and passed on to #27:

- the role mapper writes a list (`multivalued`), or only the first role arrives;
- each client has `fullScopeAllowed` off, and the `scopeMappings` of the realm name `admin` and `driver` for it, so that `roles` holds nothing else;
- the audience is a custom value in its mapper: naming a client that does not exist adds nothing and says nothing;
- no `clientScopes` list in the file: with one, Keycloak does not create its own scopes, and `sub` may disappear. The mappers go inside each client;
- `driver` is inside the default roles of the realm, for who signs up. A person written in the file does **not** receive the default roles: each one has `realmRoles`, and also e-mail, first and last name, without which the password grant is refused;
- a role name typed wrong is created, not refused;
- a password that comes from a variable enters the file as it is, so it has letters and digits only;
- "Full Scope Allowed" is deprecated since Keycloak 26.8.0: the version is pinned, and its notes are read before it is raised.

The clients:

| Client | For | Limits |
|---|---|---|
| `moto-rental-web` | The front end and Swagger: authorization code with PKCE | No secret, because a browser cannot keep one |
| `moto-rental-cli` | The documented command of #27, which gets a token with no browser | Local only. It uses the password grant, in which the program receives the password of the person; RFC 9700 (January 2025) says it must not be used. The record says that this is a deviation and why (D183), and that it never exists in a published provider (TM-47) |

### 6. The questions of the threat model

| Question of section 6 | Answered by the ADR | Left for |
|---|---|---|
| 1. Who says who the caller is, and what is checked | Keycloak says. The API must check signature, issuer, audience and expiry | #28 writes and proves the check |
| 2. How a person becomes administrator, who gives the role, how it reaches the token | From the realm file, or by hand by who administers Keycloak. No endpoint of the platform gives a role. The role is read from the roles of the realm, never from a field the person can edit | #27 makes the accounts; #28 enforces |
| 10. How long a sign-in lasts, how it ends, what happens when a role is lost | Locally, a token of five minutes, and the sessions as Keycloak has them by default (30 minutes idle, 10 hours at most); signing out ends the session in Keycloak and not a token already given; a lost role stops at the next token (PA-87) | #28 sets the tolerance of the clock; #32 decides where the browser keeps the tokens (TM-46) |
| 4. Which endpoints stay public | Only one part, by the owner: registering as a driver is not public | #28 lists the rest |
| 5. One driver, one identity | Only the principle: a person is the pair issuer and subject, never the e-mail, which nothing proves locally | #29 |
| 3, 11, 14 | – | #28 |
| 6, 7, 9 | – | #29 |
| 8 | – | #28, #29 |
| 12, 13 | – | #27 |
| 15 to 18 | – | #30 |

Question 12 and the criterion of #27 disagree: one asks for no versioned credential, the other for test credentials in the versioned file. The ADR fixes only that both accounts come from the realm file and that `admin` is given there. It recommends to #27 that the file names the people and that `init-env.sh` makes their passwords, as for the other local services; #27 decides.

### 7. Consequences, with what happens when it fails

At least one "bad" for each of: one more container to start and keep updated; accounts in a second place besides the drivers; a role that outlives its removal; a published provider that may differ. And this table, which the next issues turn into tests. The answers are the ones of [ADR 0007](../../adr/0007-error-shape-and-status-codes.md); 401 and 403 are new, asked by #28, and are written by `ErrorAnswer` like the others.

| What the design leans on | What happens | What the client receives | What is stored | Issue |
|---|---|---|---|---|
| Keycloak answers | It is down, and the API already has its keys | Requests with a valid token work as usual. Nobody can sign in or renew: the page of Keycloak does not open | What the request asks | #28 |
| Keycloak answers | It is down, or slow without end, and the API has no key yet | A request with a token: 401 by the default of .NET, or 500 if #28 writes it (see below). With no token: 401, at once. A public endpoint works; when the request carries a token it may wait too | Nothing | #28 |
| Keys kept in memory | Keycloak changed its keys | 401 until the API has read the new ones, which it does in the background. Usually the repeated request is accepted. It is not guaranteed: after one forced reading the next may take five minutes, and until then a good token is refused | Nothing in the refused ones | #28 |
| Five minutes of life | The token ends between two requests | 401; the front end renews and repeats | Nothing | #28, #32 |
| Five minutes of life | The token ends while a request is running | The answer of the request: the token is checked once, at the start | What the request asks | #28 |
| Role in the token | The role was taken away a moment ago | The operation is accepted until the token ends, then 403 | What was done before the end | #28, PA-87 |
| Account first, driver after | The person creates the account and stops | They sign in, and to rent is refused with 409: register as a driver first | The account only | #29 |
| Account first, driver after | The registration is repeated, or its answer was lost | 409: this person is already a driver | One driver | #29 |
| Account first, driver after | The two requests arrive together | One 201 and one 409, kept by the database (ADR 0006) | One driver | #29 |
| Realm file read at start | It fails half way | Wanted, and to be seen in #27: the provider does not become healthy, and `docker compose up --wait` fails with a message | No usable realm | #27 |
| Realm file read at start | The realm already exists | It is not read again: a change of the file reaches only a new stack | The accounts of before | #27 |
| Accounts in Keycloak, drivers in PostgreSQL | One store is erased and the other stays | The person creates a new account, with another subject, and their document is refused with 409 as already registered | The old driver, with no owner | #27 |

The last row becomes a requirement for #27: the accounts live exactly as long as the drivers, so one command erases both. By default Keycloak keeps them in a file inside the container, which goes away with it; it accepts the PostgreSQL 16 that Compose already has.

**The status when the keys cannot be read is chosen by #28.** The record states the two options and recommends the first:

| Option | Good | Bad |
|---|---|---|
| 500 (recommended) | It is what ADR 0007 already says when "the system could not do the work". The token was not judged, so nobody is told that it is bad, and the failure is an Error in the log | Code of our own and a test, because the library gives 401 |
| 401, the default | No code | A person who is signed in is told to sign in again, at a provider that is down, and the log shows a refusal and not a failure |

If the test of #28 shows that the two cases cannot be told apart in a simple way, 401 stays and `result.md` of #28 says so.

**How long that request waits** is also for #28. The default is one minute for each call to the provider, there are two calls, and requests that arrive together wait in line. Recommended: a limit of 5 seconds for each call, and a test with several requests at once.

**A change of keys** is accepted as it is for the local stack, where nothing in the plan changes them. The record says that good tokens may be refused for up to about five minutes; #30 looks at it again for the published provider.

Also written as consequences, for #27 and #28:

- The browser and the API reach Keycloak by different addresses in Compose, and the issuer in the token has to be one value that both accept. Keycloak has settings for it (`KC_HOSTNAME`, `KC_HOSTNAME_BACKCHANNEL_DYNAMIC`).
- The library refuses a provider at an `http://` address unless told otherwise. That permission is a setting of the local stack only, off by default.
- To read `roles` in .NET, two settings change together (`MapInboundClaims` off and `RoleClaimType`); one alone breaks it.

### 8. What the published provider has to answer (#30)

1. Which candidates exist then, Keycloak published included, with prices and limits read again.
2. The cost of a month with the free allowance and after it, and whether it can stop when nobody uses it.
3. Whether it writes a flat list with `admin` and `driver`, and under which name. Read on 2026-12-29: Entra writes `roles`; Auth0 drops that name and needs another.
4. Whether a new person gets `driver` with no hand work; if not, who gives it and with which secret. Read on 2026-12-29: for Entra only the admin center and Microsoft Graph were found.
5. What `iss`, `aud` and `sub` look like, and that no `sub` of the local provider is expected there. In Entra `sub` changes with the application, and `oid` does not.
6. Token life, sign-out and lost role. The five minutes of here may not be possible: Entra accepts ten at least.
7. Whether Terraform can create it (D180), and what is left by hand.
8. Where its secrets live, and how the demonstration people get a password that is not versioned.
9. That `moto-rental-cli`, the local people and the development settings do not exist there.
10. What changes in the API: it should be the address of the issuer, the audience and the name of the claim of the roles, by configuration, and no code.

### 9. Sources

Each link with the date it was read. A claim about a product with no source does not go in.

## The check with Keycloak

**What it proves.** The second criterion: with the settings the ADR describes, the role arrives in `roles`.

**Why it is not #27.** Nothing enters `docker-compose.yml`, `init-env.sh` or the smoke test, and there is no documented command for users. It is one container with no volume, removed at the end. #27 still has to show the clean clone, the start order, the passwords and the documented command.

**How light it is.** One container of `quay.io/keycloak/keycloak:26.8.4`, limited to 1 CPU and 1 GB (the guide asks for 750 MB at least), for a few minutes, and one image to download. No build, no suite, no API.

**When and beside what.** The performance measurement has ended, so it may run now. Another session is running a security test with containers, so this one has names of its own: container `adr26-keycloak`, network `adr26-net`, port `127.0.0.1:18026`. The script stops with a message if one of them is taken, and removes only what it created, by name: no `prune`, no `docker compose`.

`evidence/token-check/` holds a script and a small realm file with no password: the script makes the passwords up at each run and does not print them. It saves only the decoded content of a token, never the signed text, which the scanner of the gate would refuse.

| # | Step | Expected |
|---|---|---|
| K1 | Token of the administrator, a person of the file | `roles` is a list at the top level with `admin` and nothing else; `aud` has `moto-rental-api` (whether `account` is there too is written down); `iss` and `sub` are there; `exp` less `iat` is 300 |
| K2 | A person creates an account in the registration form, then gets a token | `roles` has `driver` and nothing else |
| K3 | That person changes their own profile and tries to add a field named `roles` | The field is ignored or refused; the next token has the same roles |
| K4 | The role is taken from a person; the token is renewed | The new token has no such role; the content of the old one still has it until `exp` |
| K5 | Seen failing, twice: the same realm with no role mapper; then with the mapper and `fullScopeAllowed` on, looked at with the person of K2, because a person of the file has no internal role to show | First, no `roles` at the top level, and the roles inside `realm_access`. Then `roles` with the internal roles of Keycloak beside `driver` |
| K6 | Clean up | No container and no network of the check left, also when a step fails; the containers of others are the same before and after |

If `admin` does not reach `roles` by settings, the work stops and D182 is looked at again. If it does and other values stay beside it, D182 holds: the record says which ones, and that the API ignores them. If only K2 or K4 differs, the ADR says what was seen and D183 or PA-87 follows it.

## What changes in each file

| File | Change |
|---|---|
| `docs/adr/0003-identity-provider.md` | New: the record |
| `docs/adr/README.md` | Row 0003 in the table; the last sentence keeps only 0004 (#44) |
| `docs/threat-model.md` | Section 6, "What is known": the link to the record, the published provider left to #30, and that registering as a driver asks for a sign-in. Section 3, visitor: "see what is public, and create an account". TM-45 stays **open**, now with #27 and #28 and the ADR named, and moves from the row of #26 to theirs in section 9, because an open threat names an open issue. The counts of threats do not change. In the drawing, `(#26, #27)` becomes `(#27)`; the published provider stays yellow |
| `docs/architecture-target.md` | In Portuguese, small: the two `IdP` nodes and the paragraph "A decidir" say Keycloak locally (ADR 0003) and the published one to be chosen in #30. The yellow stays: the drawing is of the published environment |
| `docs/Estudos/guia-de-estudo.md` | One row at the end of the reading list of section 2 (number 13, so that the numbers cited in the text stay) |
| `docs/milestones.md` | D181 to D183 at the end of the table of decisions |
| `docs/milestone-2/roadmap-andamento.md` | Row T59; PA-86 and PA-87 |
| `docs/roadmap.html` | 26 enters `SNAPSHOT.closed`. The list and the count of 140 do not change |
| `docs/roadmap.md` | One line in the timeline. The table of phases does not change |
| `docs/milestone-2/026-identity-provider/` | `evidence/` and `result.md` |

**Not changed, on purpose.** `README.md` and `CLAUDE.md` say there is no authentication, which stays true. `docs/risk-analysis.md`: RK-01 keeps its rating, because nothing asks who calls yet. `docs/requirements-specification.md` and UC-13 stay "Planned". UC-06 changes with #29, which changes the behaviour. A pattern about the claim enters `CLAUDE.md` with #28, when code follows it.

Another session works at the same time: each shared page gets only the lines above, and `main` is merged into the branch before the last run of the checkers.

### Texts for the issues

Whoever has access to GitHub does this; the planner has none.

- **#26:** the link to this plan, right after "Approach".
- **#29**, at the end of "What to do": "Only a person who signed in registers as a driver, once and for themself (decided by the owner on 2026-12-29, D181)."
- **#30**, the first item of "What to do" becomes: "Choose the published provider, by the questions at the end of ADR 0003, in a decision record of its own; then create the tenant or instance and register the API and front-end applications." In the second item, "described in the ADR" becomes "described in that record". One acceptance criterion more: "The record names the published provider, with links and consultation date (moved from #26 by the owner on 2026-12-29)." The change of scope is the one he decided.

## Order of work

1. The research is done (2026-12-29, 34 questions). Its answers go to `evidence/01-research.md`: question, answer, link, date, and "inferred" where no page says it. It was read through a tool that summarises, so each link is opened before the record cites it (V5).
2. The check with Keycloak, which may run now.
3. The record, from the two above. What was not confirmed is written as not confirmed, or left out.
4. The other pages, the records and `result.md`.
5. The verification list, the pull request with `Closes #26`, the review, the texts for the issues, the merge.

## Verification list

Run in Git Bash from the root of the worktree; outputs in `evidence/`, with no path of the machine. `A=docs/adr/0003-identity-provider.md`.

| # | Proves | Check | Expected |
|---|---|---|---|
| V1 | Criterion 1, local half | `grep -n 'Keycloak' $A` | The section "Decision" names it for local use, with a link and a date in "Sources" |
| V2 | Criterion 1, the half that moved | Read "Decision" and section 8 of the record | It says the published one is not chosen, by whom, when, and points to #30; no sentence recommends one |
| V3 | Criterion 2 | Read "How the role reaches the API token" beside the output of K1 | The same claim, values, audience and life in both |
| V4 | The role is really there | The script of the check, K1 to K6 | As in its table; K5 is seen different from K1 |
| V5 | Every fact has a source | For each cell of the comparison, a link; `grep -c '2026-12-' $A`; each link opened once | No fact of a product with no link and date; no broken link. The reviewer opens five chosen by him and compares |
| V6 | Nothing not confirmed is stated | Each row of "Not confirmed", and each answer marked "inferred" in the research, beside the sentence of the record that uses it | Each one proven by the check, written as not confirmed or as read in the source code and not seen running, or absent |
| V7 | It can be followed | For each term of the list, the line of its first use and the line of its definition; then the reviewer reads the part "From the simple to the complex" alone | The same line for each term; each step says what still fails |
| V8 | The threat model | The 18 questions looked for in the record | Each has an answer or an issue; none is left out |
| V9 | The failures are told | The table of "Consequences" | Each row says what the client receives and what is stored, with an issue; no status outside ADR 0007, except 401 and 403 of #28 |
| V10 | No open threat names a closed issue | `awk` over the rows `TM-` of `docs/threat-model.md` with state open, printing column 8 | No row has #26 alone; 56 threats, 23 treated, 4 accepted, 29 open |
| V11 | No page says it is undecided | `grep -rnEi 'provedor de identidade\|identity provider\|ADR 0003' docs/*.md docs/adr docs/guide docs/Estudos docs/milestone-2/*.md` | Each line agrees with the record or is a dated record |
| V12 | The checkers | `node docs/tools/check-artifacts.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/026-identity-provider/plan.md` | 0 problems and 0 broken; BR 22, UC 15, FR 34, NFR 16, DR 5, RK 39 |
| V13 | Nothing sensitive | `git diff main -- docs` searched for `eyJ` (how a signed token starts), `password`, `Users` | Only text about passwords; no value, token or path of the machine |
| V14 | Accents and size of the change | `iconv -f utf-8 -t utf-8` on the pages in Portuguese; `git diff --stat` | Valid; shared pages with a few lines each |
| V15 | The drawings | The record and the two changed pages opened on GitHub, on the branch | They render, and no label is cut |
| V16 | The whole suite | The six required checks of the pull request | Green. The suite is not run on the machine, where another session is testing; no code changed, so 598 and 540 stay |

No request can show this change; `result.md` says so.

## Not confirmed

What the research of 2026-12-29 left open, with who proves it. The other answers are in `evidence/01-research.md`.

| What | How it stands | Proven by |
|---|---|---|
| The exact content of `roles`, with and without `fullScopeAllowed` | Read in the source of Keycloak | K1, K2, K5 |
| That `sub` is in the token when the file has no `clientScopes`, and whether `account` is also in `aud` | Inferred from the source | K1 |
| That a person signs up with no mail server, and gets `driver` from the default roles written in the file | Inferred; the form of the default role in the file was not seen working | K2 |
| That a renewed token comes without a role that was taken away | Inferred from the source | K4 |
| What a wrong realm file, or a missing `${NAME}` in it, does to the start of Keycloak | The first is likely to stop it; the second was not found | #27 |
| That the browser and the API can use two addresses of Keycloak with one issuer | Read in the guide, not run | #27, #28 |
| That a token already given works after signing out | Inferred | #28 |
| 401 when the keys cannot be read; how long the request waits; whether a public endpoint waits when the request carries a token | Read in the source of the library, not seen running | #28 |
| How long a good token is refused after a change of keys | Inferred from the source | #28 |
| Entra External ID: the price of a user after the 50,000 free ones | The page of prices did not show the number | #30 |
| Entra External ID: an emulator, or another way to use it with no internet | None found in one search; the record says "not found", never "does not exist" | #30 |
| Entra External ID: whether an extension may write `roles` for who signs up alone | Not found | #30 |
| Auth0: whether the free plan allows roles of users | Two pages disagree | #30 |
| Terraform: whether the provider `azuread` covers External ID | Not found | #30 |
