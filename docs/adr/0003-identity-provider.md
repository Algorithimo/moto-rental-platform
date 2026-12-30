# 0003. The local identity provider is Keycloak, and the role reaches the API in the claim `roles`

- Status: accepted
- Date: 2026-12-29
- Decided by: the repository owner for Keycloak locally, the published provider left to the migration, everything local and at no cost, and a sign-in before a driver is registered (D181); the name and place of the role and the way the two demonstration people get theirs were taken under the standing instruction (D182, D183, in [milestones.md](../milestones.md)). On 2026-12-29 the owner confirmed three rules: a new account becomes a driver and never an administrator; a role taken away is worth until the token ends, about five minutes (PA-87); a token by user and password exists only in the local environment
- Issue: #26

## Context and problem

The platform has two kinds of user, the administrator and the driver, and the API (the part of the platform that answers requests) asks nobody who they are (risk RK-01). The requirements FR-30 and FR-31 ask for a sign-in with a different reach for each. It has to work on one machine, at no cost and with no cloud account. Which program says who a person is, and how does the API learn what the person may do?

## From the simple to the complex

Two words first. **Authentication** is checking that a person is who they say. **Authorisation** is deciding what that person may do. A **role** is the name of a kind of user (`admin`, `driver`) that authorisation looks at.

Each step below solves part of the problem, and what still fails is the reason for the next one.

| Step | What it is, and what it solves | What still fails |
|---|---|---|
| 0. No sign-in, as today | Every request is served. Nothing to set up | Anyone is the administrator |
| 1. One secret shared by the administrators | The API serves an administrator operation only with the secret. Strangers are kept out | Nobody knows which person acted, and it cannot tell one driver from another |
| 2. A table of users with passwords in the platform | Each person has a name and a password, so the platform knows who acted | The platform keeps passwords, recovery, lockout (blocking an account after too many wrong passwords) and sessions (remembering who is signed in), which is easy to get wrong and is not its business |
| 3. A signed token | A **token** is a text that the caller sends with each request and that says who they are. The usual format is the **JWT** (JSON Web Token), and each statement inside it is a **claim**. Whoever makes the token adds a **signature** with a secret key, and anyone who has the matching **public key** can check that nothing was changed. The API checks the signature and does not read a password at each request | Somebody still has to check the password and sign |
| 4. An identity provider | An **identity provider** is a separate program that keeps the accounts, checks the password and signs the tokens. The API only trusts its signature | Each provider could speak its own language |
| 5. OpenID Connect on top of OAuth 2.0 | **OAuth 2.0** is the standard by which a program gets a token to call an API. **OpenID Connect** is the standard on top of it that also says who signed in. Any library reads any provider that follows them | As since step 3, a token can be taken: whoever takes one from a browser can use it. The answer is a short life and a protection of the sign-in itself, described below; where the browser keeps tokens is #32 |

The words of the rest of this record:

- An **access token** is the token sent to the API. An **ID token** tells the program that asked who signed in, and is not for the API. A **refresh token** gets a new access token without typing the password again.
- Three claims say where a token comes from and for whom: the **issuer** (`iss`) is the address of the provider that signed it, the **subject** (`sub`) is the fixed identifier of the person at that provider, and the **audience** (`aud`) is who the token is for.
- In Keycloak a **realm** is one closed set of accounts, roles and settings. A **client** is a program registered in it that may ask for tokens. A **scope** is a named group of claims that a token may carry, and a **protocol mapper** is the rule that writes one piece of information into a claim.
- The **authorization code flow** is how a program in a browser gets tokens without seeing the password: the person types it on the page of the provider, which sends the program back a code of one use, and the program swaps the code for tokens. **PKCE** (Proof Key for Code Exchange) makes the program prove that it is the one that started the flow, so a stolen code is useless.
- **Self-service sign-up** is a person creating their own account, with nobody's help. A **monthly active user** is a person who signed in at least once in a month, the unit hosted providers charge by. A **tenant** is the private space of one customer inside a hosted provider.

```mermaid
sequenceDiagram
  actor P as Person
  participant F as Front end or Swagger
  participant K as Keycloak
  participant A as API
  P->>F: opens the application
  F->>K: asks for a sign-in, with the PKCE challenge
  K->>P: page to sign in or create an account
  P->>K: types the password on the page of Keycloak
  K->>F: code of one use
  F->>K: code and PKCE proof
  K->>F: access token, ID token, refresh token
  F->>A: request with the access token
  A->>K: asks for the public keys (first time, then kept)
  A->>F: answer, or 401 (not signed in) or 403 (not allowed)
```

## Decision drivers

In order:

1. Works on a clean clone with no account and no cost.
2. Two roles in the token.
3. A person can create an account alone.
4. The API is not tied to the provider.
5. Memory and start time on the machine of a developer.
6. What is learned from it.

## Options considered

1. **A. Keycloak in a container**, the self-hosted option.
2. **B. Microsoft Entra External ID**, the offering of Microsoft for customer identities.
3. **C. Auth0**, a hosted provider that is not of the cloud of the project.
4. **D. Our own provider**, with ASP.NET Core Identity and OpenIddict: the road of step 2 done well, inside .NET.

Left out: Azure AD B2C, [closed to new customers since 2025-05-01](https://learn.microsoft.com/en-us/azure/active-directory-b2c/faq); Microsoft Entra ID for employees, the [tenant for the people of a company](https://learn.microsoft.com/en-us/entra/external-id/tenant-configurations) and not for customers; [Duende IdentityServer](https://duendesoftware.com/pricing), the same kind of option as D with a commercial licence for production (it is free for personal projects, so the price is not the reason); [`dotnet user-jwts`](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/jwt-authn), which makes test tokens and is no provider; other self-hosted servers, which the research did not look at.

| Compared | A. Keycloak | B. Entra External ID | C. Auth0 | D. Our own |
|---|---|---|---|---|
| Cost and licence (NFR-02) | [Apache 2.0](https://raw.githubusercontent.com/keycloak/keycloak/26.8.4/LICENSE.txt), [free to download](https://www.keycloak.org/downloads) | [First 50,000 monthly active users free](https://learn.microsoft.com/en-us/entra/external-id/customers/faq-customers), and [an Azure subscription for billing](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing). Price after that: not confirmed | [Free up to 25,000 monthly active users](https://auth0.com/pricing), and that plan lists role management as not included (whether this blocks roles of users is not confirmed) | [OpenIddict is Apache 2.0](https://www.nuget.org/packages/OpenIddict.AspNetCore). Paid in time to write and keep |
| No internet and no account (#27) | Yes: [a container](https://www.keycloak.org/server/containers), run so in the check | A tenant [in the cloud](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-create-external-tenant-portal). No emulator found | [Public or private cloud, both run by the vendor](https://auth0.com/docs/deploy-monitor/deployment-options). No self-hosted one listed | Yes: it is our own code |
| Sign-up by the person alone | [Yes](https://www.keycloak.org/docs/latest/server_admin/index.html#con-user-registration_server_administration_guide), seen in the check | [Yes](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-supported-features-customers) | [Yes, with a sign-up page](https://auth0.com/docs/customize/login-pages/universal-login/customize-signup-and-login-prompts) | To be written: OpenIddict [leaves signing people in to us](https://documentation.openiddict.com/introduction) |
| Where the role is defined, and in which claim | Role of the realm; a [mapper](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/UserRealmRoleMappingMapper.java) writes it in the claim we name, seen in the check | App role; [claim `roles`](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-use-app-roles-customers) | An [Action](https://auth0.com/docs/manage-users/access-control/sample-use-cases-actions-with-authorization) (code of ours run by Auth0) writes it; the name `roles` is [restricted](https://auth0.com/docs/secure/tokens/json-web-tokens/create-custom-claims), so another name | Our code |
| A new person gets a role with no hand work | Yes: a default role of the realm, seen in the check | No way found. The [documented ways](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-use-app-roles-customers) are the admin center and Microsoft Graph | No ready setting found. An Action can write the claim | Our code |
| Settings in a versioned file (#27, D180) | [Realm file read at start](https://www.keycloak.org/server/importExport); [Terraform provider](https://registry.terraform.io/v1/providers/keycloak/keycloak) | [Terraform provider](https://registry.terraform.io/v1/providers/hashicorp/azuread); whether it covers External ID is not confirmed | [Terraform provider](https://registry.terraform.io/v1/providers/auth0/auth0) | In our code |
| What it asks of the machine, or of who keeps it | [750 MB of memory at least](https://www.keycloak.org/server/containers); in the check, an image of 751 MB and about a minute to start with one CPU | [Run by Microsoft, in a tenant](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-create-external-tenant-portal) | [Run by Auth0](https://auth0.com/docs/deploy-monitor/deployment-options) | A program of ours to secure and update |

Prices and limits are of 2026-12-29 and will change. The table names no winner for the published environment.

## Decision

**Local: Keycloak, version 26.8.4. Published environment: not chosen.** By decision of the owner on 2026-12-29 it is chosen in #30, with a record of its own; the questions it has to answer are at the end of this record. Keycloak is taken for local use because it is the only option here that is a finished provider and runs with no account (drivers 1 to 3).

- **D182.** A role reaches the API in one claim at the top level of the access token, a list with the values `admin` and `driver`. Its name is `roles`, and the API reads that name from a setting. In Keycloak they are roles of the realm, copied there by a mapper, and each client may see only those two. The token names the API as its audience: `moto-rental-api`. The API reads one flat claim and does not know which provider wrote it (driver 4). The name is a setting because Auth0 restricts `roles`. Not chosen: the default place of Keycloak, nested inside `realm_access`, which would put a detail of one provider in the API; roles by client, which help when one provider serves several APIs.
- **D183.** Who creates an account gets the role `driver` by itself; nobody gets `admin` by signing up. The two people of the demonstration come from the realm file read at start, each with the role written there. Locally an access token lasts five minutes, and one client, for the documented command, uses the password grant (below). Five minutes is a choice for Keycloak only: Microsoft Entra [accepts no less than ten](https://learn.microsoft.com/en-us/entra/identity-platform/configurable-token-lifetimes), so #30 sets the published value. Not chosen: the API giving the role through the administration of Keycloak, which would put a powerful secret in the API; no role for drivers, which leaves "wrong role" with no meaning in #28. The role `driver` says "may use the side of the driver"; the driver record is a second step (#29).

### How the role reaches the API token

1. The role is given to the person in Keycloak: written in the realm file, or by default at sign-up.
2. The protocol mapper of the client writes the roles of the realm in the claim `roles`, as a list.
3. Keycloak signs the token.
4. The API checks the token and reads `roles`. Written by #28.

The content of the token of the demonstration administrator in the [check](../milestone-2/026-identity-provider/evidence/02-token-check.txt), with the claims that matter here (the signed text is not kept anywhere):

```json
{
  "iss": "http://127.0.0.1:18026/realms/moto-rental",
  "aud": "moto-rental-api",
  "sub": "8b39aade-298d-4f75-841f-58c506aea545",
  "azp": "moto-rental-cli",
  "iat": 1798581373,
  "exp": 1798581673,
  "realm_access": { "roles": [ "admin" ] },
  "roles": [ "admin" ]
}
```

`exp` less `iat` is 300 seconds, and `account` is not in `aud`. The nested `realm_access` is still there, because Keycloak writes it by itself; the API ignores it. A person who signed up in the registration form got `roles` with `driver` alone, and a `roles` field added by hand to the profile form was not stored.

### What the realm file needs

The file used is [moto-rental-realm.json](../milestone-2/026-identity-provider/evidence/token-check/moto-rental-realm.json); #27 starts from it. "Seen" was observed in the check; "read in the source" was not seen running. The three rows about a person written in the file were seen in a second, small realm ([probe-realm.json](../milestone-2/026-identity-provider/evidence/token-check/probe-realm.json), step K7).

| What | How it is known |
|---|---|
| The role mapper writes a list (`multivalued`), or only the first role arrives | read in [the source](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/OIDCAttributeMapperHelper.java) |
| Each client has `fullScopeAllowed` off, and `scopeMappings` of the realm names `admin` and `driver` for it. With it on, `roles` also held `default-roles-moto-rental`, `offline_access` and `uma_authorization`, and `account` entered `aud` | seen |
| The audience is a custom value in its mapper: naming a client that does not exist [adds nothing and says nothing](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/AudienceProtocolMapper.java) | read in the source |
| No `clientScopes` list in the file: with one, Keycloak [does not create its own scopes](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/services/managers/RealmManager.java#L703-L705), among them the [scope that carries `sub`](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/OIDCLoginProtocolFactory.java#L625), so `sub` may disappear. The mappers go inside each client. With no list, `sub` is there | seen without the list; with one, read in the source |
| `driver` goes inside the default role: a realm role named `default-roles-<realm>` written among the roles with `driver` as its composite, and `defaultRole` pointing at it by name. Written with the composites inside `defaultRole`, the file was accepted and [a new person got no role](../milestone-2/026-identity-provider/evidence/03-first-form-of-default-role.txt) | seen |
| Naming there a role that Keycloak creates by itself (`uma_authorization`) [stops the start](../milestone-2/026-identity-provider/evidence/04-wrong-realm-file.txt) with a message | seen |
| A person written in the file [does not receive the default roles](https://github.com/keycloak/keycloak/blob/26.8.4/model/storage-private/src/main/java/org/keycloak/storage/datastore/DefaultExportImportManager.java#L1037-L1066), so each one has `realmRoles` | seen |
| Each person in the file also has e-mail, first name and last name, which [Keycloak requires by default](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/resources/org/keycloak/userprofile/config/keycloak-default-user-profile.json): without them the password grant answers "Account is not fully set up" | seen |
| A role name typed wrong in `realmRoles` is [created, not refused](https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/utils/RepresentationToModel.java#L934-L947), and reaches the token where the client may see it | seen |
| A password that comes from a variable enters the file [as it is](https://www.keycloak.org/server/importExport), so it has letters and digits only | caution from how the replacement works, not tried otherwise |
| The switch `fullScopeAllowed` is [deprecated since Keycloak 26.8.0](https://raw.githubusercontent.com/keycloak/keycloak/26.8.4/docs/documentation/upgrading/topics/changes/changes-26_8_0.adoc): the version is pinned, and its notes are read before it is raised | notes of the version |

The clients:

| Client | For | Limits |
|---|---|---|
| `moto-rental-web` | The front end and Swagger: authorization code with PKCE | No secret, because a browser cannot keep one |
| `moto-rental-cli` | The documented command of #27, which gets a token with no browser | Local only. It uses the **password grant**, in which the program itself receives the password of the person. [RFC 9700](https://www.rfc-editor.org/rfc/rfc9700.html) (January 2025) says it must not be used. This is a deviation, taken because #27 needs a token with no browser (D183), on a client that exists only on the machine and never in a published provider (TM-47) |

## The questions of the threat model

The 18 questions of [section 6](../threat-model.md#6-what-the-sign-in-has-to-guarantee).

| Question | Answered here | Left for |
|---|---|---|
| 1. Who says who the caller is, and what is checked | Keycloak says. The API must check signature, issuer, audience and expiry | #28 writes and proves the check |
| 2. How a person becomes administrator, who gives the role, how it reaches the token | From the realm file, or by hand by who administers Keycloak. No endpoint of the platform gives a role. The role is read from the roles of the realm, never from a field the person can edit | #27 makes the accounts; #28 enforces |
| 3. An endpoint that nobody marked | – | #28 |
| 4. Which endpoints stay public | Only one part, by the owner: registering as a driver is not public | #28 lists the rest |
| 5. One driver, one identity | Only the principle: a person is the pair issuer and subject, [never the e-mail](https://openid.net/specs/openid-connect-core-1_0.html), which nothing proves locally | #29 |
| 6. Whose is the document of a sign-up | – | #29 |
| 7. What a driver may read and change | – | #29 |
| 8. What the administrator may do with the data of a driver | – | #28, #29 |
| 9. The caller in the scope of the idempotency key | – | #29 |
| 10. How long a sign-in lasts, how it ends, a lost role | Locally, a token of five minutes, and the sessions as Keycloak has them by default ([30 minutes idle, 10 hours at most](https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/Constants.java)). Signing out ends the session in Keycloak and is not expected to end a token already given, because the API reads the token by itself and asks nothing (inferred, not seen running). A lost role stops at the next token: seen (PA-87) | #28 sets the tolerance of the clock; #32 decides where the browser keeps the tokens (TM-46) |
| 11. What is recorded about who did what | – | #28 |
| 12. Where keys, secrets and test people live | Only that both demonstration accounts come from the realm file and that `admin` is given there | #27 |
| 13. The provider answers only to the machine | – | #27 |
| 14. The test that fails for an unprotected endpoint | – | #28 |
| 15. Which provider is published | The questions below | #30 |
| 16. Its keys and secrets | – | #30 |
| 17. Keeping test people and development settings out | – | #30 |
| 18. Never open, even for a moment | – | #30 |

Question 12 and a criterion of #27 disagree: one asks for no versioned credential, the other for test credentials in the versioned file. The recommendation to #27 is that the file names the people and that `init-env.sh` makes their passwords, as for the other local services; #27 decides.

## Consequences

- Good: the platform keeps no password, and the API reads a token the same way from any provider that follows the standards.
- Good: the whole sign-in runs on one machine, at no cost and with no account.
- Bad: one more container to start and keep updated.
- Bad: accounts live in a second place besides the drivers.
- Bad: a role outlives its removal, until the token ends.
- Bad: the published provider may differ, and what works here may not work there.
- Cost: no money. About a minute more to start the local stack and 750 MB of memory.

What happens when a part fails. The answers are those of [ADR 0007](0007-error-shape-and-status-codes.md); 401 and 403 are new, asked by #28, and are written by `ErrorAnswer` like the others. What the rows say about the .NET library was read in its source and not seen running: #28 turns them into tests.

| What the design leans on | What happens | What the client receives | What is stored | Issue |
|---|---|---|---|---|
| Keycloak answers | It is down, and the API already has its keys | Requests with a valid token work as usual. Nobody can sign in or renew: the page of Keycloak does not open | What the request asks | #28 |
| Keycloak answers | It is down, or slow without end, and the API has no key yet | A request with a token: 401 by the default of .NET, or 500 if #28 writes it (see below). With no token: 401, at once. A public endpoint works; when the request carries a token it may wait too | Nothing | #28 |
| Keys kept in memory | Keycloak changed its keys | 401 until the API has read the new ones, which it does in the background. Usually the repeated request is accepted. It is not guaranteed: after one forced reading the next may take [five minutes](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/BaseConfigurationManager.cs), and until then a good token is refused | Nothing in the refused ones | #28 |
| Five minutes of life | The token ends between two requests | 401; the front end renews and repeats | Nothing | #28, #32 |
| Five minutes of life | The token ends while a request is running | The answer of the request: the token is checked once, at the start | What the request asks | #28 |
| Role in the token | The role was taken away a moment ago | The operation is accepted until the token ends, then 403 | What was done before the end | #28, PA-87 |
| Account first, driver after | The person creates the account and stops | They sign in, and to rent is refused with 409: register as a driver first | The account only | #29 |
| Account first, driver after | The registration is repeated, or its answer was lost | 409: this person is already a driver | One driver | #29 |
| Account first, driver after | The two requests arrive together | One 201 and one 409, kept by the database ([ADR 0006](0006-concurrency.md)) | One driver | #29 |
| Realm file read at start | It fails half way | Wanted: the provider does not become healthy, and `docker compose up --wait` fails with a message. Seen for one mistake: Keycloak did not start | No usable realm | #27 |
| Realm file read at start | The realm already exists | It is [not read again](https://www.keycloak.org/server/importExport): a change of the file reaches only a new stack | The accounts of before | #27 |
| Accounts in Keycloak, drivers in PostgreSQL | One store is erased and the other stays | The person creates a new account, with another subject, and their document is refused with 409 as already registered | The old driver, with no owner | #27 |

The last row is a requirement for #27: the accounts live exactly as long as the drivers, so one command erases both. By default Keycloak keeps them in [a file inside the container](https://www.keycloak.org/server/db), which goes away with it; it accepts the PostgreSQL 16 that Compose already has.

**The status when the keys cannot be read is chosen by #28.** The first option is recommended.

| Option | Good | Bad |
|---|---|---|
| 500 (recommended) | It is what ADR 0007 already says when "the system could not do the work". The token was not judged, so nobody is told that it is bad, and the failure is an Error in the log | Code of our own and a test, because the library [gives 401](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerHandler.cs) |
| 401, the default | No code | A person who is signed in is told to sign in again, at a provider that is down, and the log shows a refusal and not a failure |

If the test of #28 shows that the two cases cannot be told apart in a simple way, 401 stays and `result.md` of #28 says so.

**How long that request waits** is also for #28. The default is [one minute for each call](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerOptions.cs) to the provider, there are two calls, and requests that arrive together [wait in line](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Protocols/Configuration/ConfigurationManager.cs). Recommended: a limit of 5 seconds for each call, and a test with several requests at once.

**A change of keys** is accepted as it is for the local stack, where nothing in the plan changes them. Good tokens may be refused for up to about five minutes; #30 looks at it again for the published provider.

Also for #27 and #28:

- The browser and the API reach Keycloak by different addresses in Compose, and the issuer in the token has to be one value that both accept. Keycloak [has settings for it](https://www.keycloak.org/server/hostname) (`KC_HOSTNAME`, `KC_HOSTNAME_BACKCHANNEL_DYNAMIC`), not tried here.
- The library [refuses a provider at an `http://` address](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerPostConfigureOptions.cs) unless told otherwise. That permission is a setting of the local stack only, off by default.
- To read `roles` in .NET, two settings change together: [`MapInboundClaims`](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/claims?view=aspnetcore-10.0) off and `RoleClaimType`; one alone is expected to break it.
- The library tolerates [five minutes](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/TokenValidationParameters.cs) of difference between clocks by default, so a token of five minutes would work for about ten. Recommended to #28: 30 seconds (PA-87).

## What the published provider has to answer (#30)

1. Which candidates exist then, Keycloak published included, with prices and limits read again.
2. The cost of a month with the free allowance and after it, and whether it can stop when nobody uses it.
3. Whether it writes a flat list with `admin` and `driver`, and under which name. Read on 2026-12-29: Entra writes `roles`; Auth0 restricts that name and needs another.
4. Whether a new person gets `driver` with no hand work; if not, who gives it and with which secret. Read on 2026-12-29: for Entra only the admin center and Microsoft Graph were found, and it is not known whether a [custom authentication extension](https://learn.microsoft.com/en-us/entra/identity-platform/custom-extension-overview) may write `roles`.
5. What `iss`, `aud` and `sub` look like, and that no `sub` of the local provider is expected there. In Entra [`sub` changes with the application, and `oid` does not](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference).
6. Token life, sign-out and lost role. The five minutes of here may not be possible: Entra accepts ten at least.
7. Whether Terraform can create it (D180), and what is left by hand.
8. Where its secrets live, and how the demonstration people get a password that is not versioned.
9. That `moto-rental-cli`, the local people and the development settings do not exist there.
10. What changes in the API: it should be the address of the issuer, the audience and the name of the claim of the roles, by configuration, and no code.

## Pros and cons of the options

### A. Keycloak in a container

- Good: a finished provider with registration pages, on the machine, at no cost; its settings are a file in the repository; it follows the standards, so what is learned holds elsewhere.
- Bad: a heavy container, its own settings to learn, and a version to watch. Publishing it would mean running it ourselves.

### B. Microsoft Entra External ID

- Good: run by Microsoft, in the cloud of the project, with a claim called `roles`.
- Bad: needs a tenant in the cloud, so a clean clone does not work; no way found to give a role at sign-up with no hand work.

### C. Auth0

- Good: run by the vendor, with sign-up pages.
- Bad: needs an account; the free plan lists no role management; the claim cannot be called `roles`.

### D. Our own provider

- Good: everything in .NET, and every detail is seen.
- Bad: it is the road of step 2 again: passwords, recovery and lockout become our code to get right.

## Addition of 2026-12-29: what #27 settled

Keycloak is in `MotorcycleRental/docker-compose.yml`. The passwords of the test people are made by `init-env.sh` and are not versioned (D186, told to the owner on 2026-12-29, who asked for no change); the accounts live in the PostgreSQL of the stack, so one command erases them with the drivers (D193); the issuer is one for everybody, with `KC_HOSTNAME` and `KC_HOSTNAME_BACKCHANNEL_DYNAMIC` seen working (D194). What each failure answers was seen, and is in the [result of #27](../milestone-2/027-local-identity-provider/result.md).

## What #28 found (2026-12-29)

The API reads the token since #28 ([result](../milestone-2/028-api-authorization/result.md)). What was left to it above is now decided (D198, D202 and D203), and what was read in the source of the library was seen in tests:

- **Status when the keys cannot be read: 500**, the recommended option. The event of the library that comes before the token is read asks for the keys, and its exception leaves the event; with 401 the person would be told to sign in again at a provider that is down.
- **How long a request waits:** 5 seconds for each call to the provider and 10 for the request, the line included. The library obeys a cancellation only while a request is in line, so the wait is also cut from outside; without the limit in line, the test of ten requests against a silent provider counted 11 calls and not 3, because each request that had left still made its own. The first requests after a start with the provider silent still wait those 10 seconds.
- **The issuer.** The library alone also accepts the issuer that the document of the provider names, so the setting refused nobody. A check of our own (`IssuerValidator`) takes the place of that comparison, and it was seen to replace it and not to be added to it.
- **The tolerance between clocks is 30 seconds.** The owner was not asked about the number.
- **A public endpoint does not read the token**, so it does not wait for the provider either, also when the request carries one.
- **When keys are read again:** a token with an unknown key asks for a new reading, which happens the first time; the next forced one waits five minutes, counted also from an attempt that failed.
- **`MapInboundClaims` and `RoleClaimType`** do go together: changing either alone refuses every role.

## What #29 settled (2026-12-30)

The questions 5 to 9 that were left to it above, answered in the [result](../milestone-2/029-driver-identity/result.md):

- **One driver, one identity (D207).** The `sub` of the token is stored with the driver, written once at the sign-up, and a unique index keeps one driver for each person, also when two requests arrive together. The issuer is not stored, because the API believes only one. If #30 brings another provider, its `sub` values are others and the drivers of before are left with no person (RK-60).
- **A driver sees and changes only what is theirs, and the administrator reads any (D214).** What belongs to another answers 404, as an id that does not exist. Who has both roles still changes only their own.
- **A person who is not a driver** finds none at `/api/drivers/me` (404, D213) and is refused a rental with 409.
- **The caller is in the scope of the idempotency key (D211)**, said in [ADR 0009](0009-idempotency-key.md).
- **Whose is the document of a sign-up** is not answered: nothing the platform has can tell. It was left to the owner, who answered on 2026-12-30 (PA-106).

## What #32 settled (2026-12-30)

The front end signs people in ([result](../milestone-2/032-angular-login/result.md)):

- **Where the tokens are (D236).** In the memory of the page, and in no storage of the browser. One of them leaves it: the ID token goes in the address of the sign-out, to the provider (`id_token_hint`), as the protocol recommends. The API refuses it, because its audience is the page. `sessionStorage` keeps what the code flow needs while the person is at the provider, and a mark that this tab was signed in. A tab that is reloaded goes to the provider with `prompt=none` and comes back signed in, to the same address, with nothing typed.
- **How a sign-in goes on and ends (D237).** The token is renewed only when the API answers 401, with the refresh token, once for all the requests that wait. It ends with "Sign out", which clears the page first and then ends the session at the provider, or when the provider refuses the renewal.
- **When the provider is down (D238).** The page asks for its document before it sends the person there, and says that the sign-in is unavailable; a token that is still valid goes on working.
- **The document of Keycloak is given to a page of any origin**; the token endpoint is not, and refuses with 403 an origin that the client does not have. Seen running: a check that asks only for the document proves nothing about the origin.

What #30 has to look at again: a provider at another site, whose cookie a browser may not send in a hidden frame (none is used here); the name of the client, `moto-rental-web`, which is in the code; whether the refresh token changes at each renewal (PA-118); and a server of ours that keeps the tokens in a cookie no script reads, stronger than the memory of the page (RK-68).

## Sources

All read on 2026-12-29. The questions and answers behind them are in the [research](../milestone-2/026-identity-provider/evidence/01-research.md), and the [list of links opened](../milestone-2/026-identity-provider/evidence/05-links-opened.txt) has the answer of each.

| Source | Read |
|---|---|
| Keycloak: [downloads](https://www.keycloak.org/downloads), [licence](https://raw.githubusercontent.com/keycloak/keycloak/26.8.4/LICENSE.txt), [containers](https://www.keycloak.org/server/containers), [import and export](https://www.keycloak.org/server/importExport), [database](https://www.keycloak.org/server/db), [hostname](https://www.keycloak.org/server/hostname), [administration guide](https://www.keycloak.org/docs/latest/server_admin/index.html), [notes of 26.8.0](https://raw.githubusercontent.com/keycloak/keycloak/26.8.4/docs/documentation/upgrading/topics/changes/changes-26_8_0.adoc) and the source files of version 26.8.4 linked above, among them the import of a realm file and the default user profile | 2026-12-29 |
| Microsoft: [Azure AD B2C questions](https://learn.microsoft.com/en-us/azure/active-directory-b2c/faq), [External ID pricing](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing), [External ID questions](https://learn.microsoft.com/en-us/entra/external-id/customers/faq-customers), [tenant configurations](https://learn.microsoft.com/en-us/entra/external-id/tenant-configurations), [tenant](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-create-external-tenant-portal), [features](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-supported-features-customers), [app roles](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-use-app-roles-customers), [token lifetimes](https://learn.microsoft.com/en-us/entra/identity-platform/configurable-token-lifetimes), [access token claims](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference), [custom extensions](https://learn.microsoft.com/en-us/entra/identity-platform/custom-extension-overview), [claims in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/claims?view=aspnetcore-10.0), [`dotnet user-jwts`](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/jwt-authn) | 2026-12-29 |
| Auth0: [pricing](https://auth0.com/pricing), [deployment options](https://auth0.com/docs/deploy-monitor/deployment-options), [sign-up pages](https://auth0.com/docs/customize/login-pages/universal-login/customize-signup-and-login-prompts), [roles by Actions](https://auth0.com/docs/manage-users/access-control/sample-use-cases-actions-with-authorization), [custom claims](https://auth0.com/docs/secure/tokens/json-web-tokens/create-custom-claims) | 2026-12-29 |
| [OpenIddict package](https://www.nuget.org/packages/OpenIddict.AspNetCore) and [introduction](https://documentation.openiddict.com/introduction), [Duende pricing](https://duendesoftware.com/pricing) | 2026-12-29 |
| Terraform registry: [keycloak](https://registry.terraform.io/v1/providers/keycloak/keycloak), [azuread](https://registry.terraform.io/v1/providers/hashicorp/azuread), [auth0](https://registry.terraform.io/v1/providers/auth0/auth0) | 2026-12-29 |
| .NET library source: [handler](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerHandler.cs), [options](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerOptions.cs), [settings after](https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerPostConfigureOptions.cs), [validation](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/TokenValidationParameters.cs), [keys](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/BaseConfigurationManager.cs), [reading the keys](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Protocols/Configuration/ConfigurationManager.cs) | 2026-12-29 |
| Standards: [RFC 9700](https://www.rfc-editor.org/rfc/rfc9700.html), [OpenID Connect Core](https://openid.net/specs/openid-connect-core-1_0.html) | 2026-12-29 |
