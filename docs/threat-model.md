# Threat model

What can go wrong with this system when somebody wants it to, where it is treated today, and what is still open. It is read before the plan of each issue of the sign-in (#26 to #30).

## 1. How to read this page

**Checked at:** 2026-12-29, commit b5b5466 (the rows of the local identity provider, with #27, of who calls the API, with #28, of what belongs to each driver, with #29, of the payment simulator, with #67 for who asks it for the charges, with #320, and for who receives its events, with #68, and of the photos, with #24, these four on 2026-12-30; and the front end, with #31, and its sign-in, with #32, on the same day; and the reason of RK-10, with #57, on the same day; and the state of TM-14, with #303, on the same day; and the traces and metrics, with #41, on the same day; and the live channel, with #69, on 2027-01-02), by reading the code, the templates and the pages. Nothing was attacked or run for it, and the published environment is described from its templates, not from a look at it. A statement about today is true of that commit.

**Sources:** the [risk analysis](risk-analysis.md), the [decisions](milestones.md), the [decision records](adr/README.md), the code in `MotorcycleRental/src`, the templates in `infra`, the pipeline in `.github/workflows`, the local stack in `MotorcycleRental/docker-compose.yml` and the issues of [Milestone 2](milestone-2/README.md).

**Method:** at each boundary of trust, six questions are asked (STRIDE): can somebody pretend to be another (spoofing), change what is not theirs (tampering), deny what they did (repudiation), read what is not theirs (information disclosure), stop the service (denial of service), or do more than they may (elevation of privilege)?

**Each threat has one of three states:**

| State | Meaning |
|---|---|
| treated | Something in the repository stops it or bounds it, and the row names the issue and the file or test that keeps it |
| accepted | The owner decided to live with it, and the row names the decision |
| open | Neither. The row names the open issue that has to answer it |

A threat treated in part is two rows.

**The repository is public.** An open weakness is named here only as far as the risk analysis or another page already names it, with its issue, and never how to use it. A list of what was kept out may exist; the owner holds it.

**The published environment is turned off.** On 2026-12-29 the owner turned the Azure environment off until the migration, and since then the deploy is started by hand only (`.github/workflows/deploy.yml`). This page still describes that environment as the templates have it at the commit above, and calls it published. No threat is called treated because the environment is off: it comes back with it.

## 2. What is protected

| Asset | Where it is today | Where it will be |
|---|---|---|
| Personal data of the drivers (name, birth date, company number, licence number) | PostgreSQL | The same; the identity of each driver also in the identity provider (#27), and its id with the driver (#29) |
| Licence photos | Locally, an emulator of Blob Storage in a container of its own (#24); published, a temporary folder in the container of the API | Blob Storage (#308) |
| Rentals, amounts, charges and the confirmation of each payment | PostgreSQL | The same |
| Identities of the platform | Locally, random passwords in a file that is not versioned, those of the identity provider, of its test people and of the payment simulator among them; published, three managed identities and no password | The same, plus the keys and secrets of the published identity provider (#30) |
| Availability | One API, from zero to one replica, and one database | The same, plus the worker (#23) and Redis (#39, #40) |
| Cost | A budget that warns and does not stop anything | The same, looked at again in the migration |

## 3. Who acts

| Actor | May do today | Should be able to do |
|---|---|---|
| Visitor | See the plans, the health and, where it is turned on, the document of the API. Locally, create an account | See what is public, and create an account |
| Driver | Read and change only what is theirs (#29): their record, their photo, their rentals | Read and change only what is theirs: their record, their photo, their rentals |
| Administrator | What the role `admin` may: the motorcycles, the notifications, the state of the outbox and of the charges, and reading drivers and rentals | Register, change and remove motorcycles; read the notifications |
| Owner | Change the repository, its rules and the cloud account | The same |
| Pipeline (GitHub Actions) | When a deploy is started, by hand only since 2026-12-29: build the images, run the migration job, change the resources of its resource group | The same, and nothing outside that group |
| Identity provider | Locally (Keycloak): say who a person is and which role they have. The API believes its signature (#28). Published: does not exist | Say who a person is and which role they have |
| Payment provider | Locally, a simulator (#67): accept or refuse the charge the worker asks for (#320), and send signed events, which mark a rental as paid (#68) | Tell that a payment was confirmed, in a way that can be checked |

## 4. Boundaries of trust

Default: the published environment, turned off since 2026-12-29. Blue: only in the local stack. Green: does not exist yet, with its issue. Dashed yellow: waits for a decision. Except for the identity provider, drawn twice, the components of Milestone 2 are built first in the local stack, and the drawing shows each where it sits when published.

```mermaid
flowchart TB
  subgraph TB1["TB-1 Clients"]
    client["Browser or other client"]
    angular["Angular front end (#31, #32)"]
  end

  subgraph TB7["TB-7 Identity provider"]
    keycloak["Identity provider, local: Keycloak (#27)"]
    idpcloud["Identity provider, published (#30)"]
  end

  subgraph TB8["TB-8 Payment provider"]
    payment["Payment provider simulator (#67)"]
  end

  subgraph TB5["TB-5 GitHub"]
    actions["GitHub Actions"]
  end

  subgraph RG["Resource group in the cloud account"]
    idpipe["Identity: pipeline"]
    idmig["Identity: migrations"]
    idapp["Identity: applications"]
    registry["Container Registry"]
    subgraph CAE["Container Apps environment"]
      api["API"]
      job["Migration job"]
      webhook["Payment webhook, published (#308)"]
      socket["WebSocket channel, published (Milestone 5)"]
      pubworker["Published worker (#23)"]
    end
    subgraph TB2["TB-2 Data"]
      db[("PostgreSQL")]
      redis["Redis (#39, #40)"]
    end
    subgraph TB3P["TB-3 Broker, published"]
      bus["Service Bus (#23)"]
    end
    subgraph TB4["TB-4 Files, published"]
      files["File storage in the container of the API"]
      blob["Blob Storage (#308)"]
    end
    subgraph TB9["TB-9 Logs and monitoring"]
      logs["Log Analytics"]
      traces["Traces and metrics, published (Milestone 5)"]
      view["Monitoring view (#308)"]
    end
  end

  subgraph TB6["TB-6 Local stack"]
    localcopy["Local API and PostgreSQL"]
    worker["Worker"]
    pgadmin["pgAdmin"]
    agent["Client agent"]
    proxy["Proxy of the client agent"]
    subgraph TB4L["TB-4 Files, local"]
      emulator["Emulator of Blob Storage (#24)"]
    end
    subgraph TB3L["TB-3 Broker, local"]
      rabbit["RabbitMQ"]
    end
    subgraph TB9L["TB-9 Monitoring, local"]
      dashboard["Dashboard of traces and metrics (#41)"]
    end
  end

  client -->|"requests, photos"| api
  angular -->|"requests with a token"| api
  angular -->|"sign-in"| keycloak
  api -->|"keys that check a token"| idpcloud
  angular -->|"sign-in"| idpcloud
  localcopy -->|"keys that check a token"| keycloak
  payment -->|"signed confirmation"| webhook
  payment -->|"signed confirmation"| localcopy
  worker -->|"charge requests, with a secret"| payment
  socket -->|"live events"| angular
  localcopy -->|"live events (#69)"| client
  api -->|"rows, events"| db
  api -->|"cached answers"| redis
  api -->|"photo"| files
  api -->|"photo"| blob
  api -->|"log entries"| logs
  api -->|"spans"| traces
  traces --> view
  job -->|"schema changes"| db
  pubworker -->|"events"| bus
  pubworker -->|"rows"| db
  idapp -.->|"used by"| api
  idmig -.->|"used by"| job
  registry -->|"images"| CAE
  actions -->|"short-lived token"| idpipe
  actions -->|"images"| registry
  actions -->|"deploy"| CAE
  localcopy -->|"photos"| emulator
  worker -->|"events"| rabbit
  worker -->|"rows"| localcopy
  localcopy -->|"spans, metrics"| dashboard
  worker -->|"spans, metrics"| dashboard
  pgadmin -->|"queries"| localcopy
  agent -->|"requests"| localcopy
  agent -->|"sign-in"| keycloak
  agent -->|"one allowed host"| proxy

  classDef local fill:#cfe2ff,stroke:#084298
  classDef planned fill:#d1e7dd,stroke:#0f5132
  classDef undecided fill:#fff3cd,stroke:#b8860b,stroke-dasharray:5 4
  class localcopy,worker,pgadmin,agent,proxy,rabbit,emulator,keycloak,payment,angular,dashboard local
  class webhook,socket,pubworker,redis,bus,blob,traces,view planned
  class idpcloud undecided
```

| Boundary | The two sides | What crosses it | What is asked at the crossing today |
|---|---|---|---|
| TB-1 | Anyone who reaches the API, and the API | Requests, personal data, licence photos | A token of the identity provider and, for each endpoint, a role (`MotorcycleRental/src/MotorcycleRental.Api/Security/Policies.cs`); for what belongs to a driver, whether it is of who asks (`MotorcycleRental/src/MotorcycleRental.Application/Common/Caller.cs`). The rate of each address and the size of a request are limited (`MotorcycleRental/src/MotorcycleRental.Api/Limits/RateLimiting.cs`), other sites are not allowed by default (`MotorcycleRental/src/MotorcycleRental.Api/Cors/CorsSettings.cs`) and the content is validated. The page of the front end is served with a `Content-Security-Policy`, `nosniff` and `X-Frame-Options: DENY` (`web/nginx.conf.template`) |
| TB-2 | The platform and its database | Rows, events, schema changes | Published: a token of one of two identities, never a password, and an address of Azure (`infra/database.json`). Locally: a random password (`MotorcycleRental/init-env.sh`) |
| TB-3 | The platform and the broker | Events about motorcycles, with no personal data | Locally: a random password (`MotorcycleRental/docker-compose.yml`). Published: there is no broker (`infra/api.json`) |
| TB-4 | The API and the place of the photos | Licence photos | The name is made by the server and the content has to be of an accepted format (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs`). Locally the container of the photos has no public access, and the storage asks for a key of its own, random (`MotorcycleRental/init-env.sh`). Published: the photos are in the folder of the API, and the name must stay inside it (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/TempStorageService.cs`) |
| TB-5 | GitHub and the cloud account | Images, deploys, migrations | A short-lived token that GitHub signs for the branch `main` only (`infra/github-identity.sh`); a change enters `main` by a pull request with its required checks green (`.github/rulesets/main.json`: seven since #31, "Front end" the seventh, applied right after its merge; "End-to-end test" the eighth since #38, applied on 2027-01-02, PA-159) |
| TB-6 | The local stack and the rest of the network | Requests to the local services, and what the client agent sends out | The ports answer only to the machine itself (`MotorcycleRental/check-ports.sh`); the client agent reaches the API, the identity provider and one allowed host (`MotorcycleRental/client-agent/proxy/allowed-hosts`) |
| TB-7 | The platform and the identity provider | Sign-ins, tokens, keys | Locally: a random password for the console, for each test person and for its database (`MotorcycleRental/init-env.sh`), and the port answers only to the machine itself. The API checks signature, issuer, audience and expiry of a token (`MotorcycleRental/src/MotorcycleRental.Api/Security/TokenAuthentication.cs`), and reads the keys by http inside the network of Compose. The page signs a person in with the code flow and PKCE, and keeps the tokens in its memory (`web/src/app/auth/oidc-provider.ts`, #32); the ID token alone also goes in the address of the sign-out, to the provider (`id_token_hint`). Published: it does not exist yet |
| TB-8 | The platform and the payment provider | Charge requests, confirmations of payment, live events | The simulator asks for one secret to take a charge and for another, at a port apart, to change what it delivers (`MotorcycleRental/src/MotorcycleRental.PaymentSimulator/Simulator.cs`); its ports answer only to the machine itself, and it signs each event. The worker sends the secret of the charges in one header, to the one address of its settings, and follows no redirect (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/HttpPaymentProvider.cs`, #320); the amount comes from the rental, never from a request, and what the provider answers is not stored or written to the log beyond its status. The API believes an event only with the signature of the secret of the two sides, checked over the bytes as they came, and a time at most 5 minutes from now (`MotorcycleRental/src/MotorcycleRental.Application/Payments/WebhookVerifier.cs`, #68); with no secret the address does not exist. The secrets are random (`MotorcycleRental/init-env.sh`). The live channel (`MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates`, #69) opens only as a WebSocket, to the role of its address, for a page of `Cors:AllowedOrigins` or a program that sends no `Origin`, and ends when the token ends. The token goes in the address, because a browser cannot put a header on a WebSocket: it is accepted there at these two addresses only, and is in no line of the log and in nothing sent to the telemetry (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LiveTokenSecrecyTests.cs`); a proxy put in front of the API has to leave the query out of its own log |
| TB-9 | The platform and whoever reads its records | Log entries, traces and metrics | The access to the cloud account; the method and the path of a request are cleaned before they are written (`MotorcycleRental/src/MotorcycleRental.Application/Common/LogValue.cs`). Of a trace or a metric only the names of a list leave, with no path, query, message or stack (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/OnlyAllowedNames.cs`, #41). Locally the dashboard asks for a random token, its page answers only to the machine itself, and what sends to it is not asked who it is: only the containers of its network reach that port, and the client agent is not one of them (`MotorcycleRental/smoke-test.sh`). Published: no telemetry is sent (`infra/api.json`) |

## 5. Threats

### TB-1: client and API

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-01 | TB-1 | Spoofing | Somebody acts as a driver who is another person | treated | RK-01 | #29, D207 and D214: a driver is tied to the `sub` of the token, once, and only that person acts for them. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CrossDriverTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/DriverIdentityTests.cs` |
| TM-02 | TB-1 | Spoofing | Somebody signs up with the document of another person | accepted | RK-01 | PA-106, by the owner on 2026-12-30: nothing the platform has shows whose a document is, and it is looked at again before real people use the platform. One person signs up once (#29), and a document counts once |
| TM-03 | TB-1 | Information disclosure | The personal data and the rentals of a driver are read by somebody else | treated | RK-01 | #29, D214: what belongs to another driver answers as an id that does not exist. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CrossDriverTests.cs` |
| TM-04 | TB-1 | Elevation of privilege | Somebody who is not the administrator does what only the administrator should | treated | RK-01 | #28, D198: closed by default, and a role for each endpoint. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/AuthorizationMatrixTests.cs` |
| TM-05 | TB-1 | Repudiation | An operation is done and nothing tells who did it, because the API does not know | treated | RK-01 | #28, D203: the entry of each request has the id of the person in the provider. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestLogTests.cs` |
| TM-06 | TB-1 | Information disclosure | Two callers that choose the same idempotency key at the same address share one answer | treated | none | #29, D211: the person is in the scope of the key. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/IdempotencyTests.cs` |
| TM-07 | TB-1 | Information disclosure | The state of the outbox (three numbers, no data of anyone) is told to anyone | treated | none | #28, D198: only the administrator reads it. D104 had made it public before there was a sign-in. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/AuthorizationMatrixTests.cs` |
| TM-08 | TB-1 | Spoofing | Another site reads the answers of the API through the browser of a visitor | treated | RK-01 | #159: no origin is allowed by default; the local stack allows one, the page of #31. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CorsTests.cs`, `MotorcycleRental/smoke-test.sh` |
| TM-09 | TB-1 | Denial of service | One client sends too many requests, or bodies that are too large | treated | RK-12 | #161, #209, #232, #256. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestLimitTests.cs` and `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CorsLimitTests.cs` |
| TM-10 | TB-1 | Denial of service | The cost of one request grows with the size of a table | treated | RK-34 | #207, #255. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ListPagesTests.cs` and `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ReadWithoutRentalsTests.cs` |
| TM-11 | TB-1 | Denial of service | One field sent many times makes one request cost much more than its size | treated | none | #212. `MotorcycleRental/tests/MotorcycleRental.UnitTests/Api/RequestBodyFormatterTests.cs` |
| TM-12 | TB-1 | Denial of service | The stored idempotency keys grow without end | treated | none | #268. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/IdempotencyStoreTests.cs` |
| TM-13 | TB-1 | Tampering | The amount of a return is changed by a date of the past or of a far future | treated | RK-32 | #206, #266. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ReturnDateFloorTests.cs` |
| TM-14 | TB-1 | Tampering | A return registered while the motorcycle is still out, with a later date or with the one of today, closes the rental, and days late after that are not charged | accepted | RK-32 | D245, by the owner on 2026-12-30 (#303): the driver confirms their own return and nothing checks that the motorcycle came back; it is looked at again before real people use the platform |
| TM-15 | TB-1 | Spoofing | One document belongs to two drivers because its digits are written in another script | treated | RK-35 | #208. `MotorcycleRental/tests/MotorcycleRental.UnitTests/Domain/DriverDocumentTests.cs` |
| TM-16 | TB-1 | Tampering | Requests that arrive together rent one motorcycle twice, or return one rental twice | treated | RK-06, RK-07 | #64, ADR 0006. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ConcurrencyTests.cs` |
| TM-17 | TB-1 | Denial of service | Many addresses together make the platform work until the bill grows | accepted | RK-12 | ADR 0002: there is no ceiling on the bill, only the alert |
| TM-18 | TB-1 | Information disclosure | An unexpected error shows the inside of the platform | treated | none | #132, ADR 0007. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ErrorStatusTests.cs` |
| TM-58 | TB-1 | Tampering | Another site puts the page of the front end inside its own, or a script that is not of the platform runs in it | treated | none | #31, D234: the page is served with a `Content-Security-Policy` that loads its own files only and forbids a frame, with `nosniff` and `X-Frame-Options: DENY`. `web/nginx.conf.template`, kept by `MotorcycleRental/smoke-test.sh` |

All six categories have a row.

### TB-2: platform and its data

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-19 | TB-2 | Spoofing | A stolen password opens the published database | treated | RK-29 | #18, D76: it has no password. `infra/database.json` and `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/DatabaseAuthenticationTests.cs` |
| TM-20 | TB-2 | Elevation of privilege | The identity of the applications changes the tables or the history of the migrations | treated | RK-29 | #162. `MotorcycleRental/migrator/database-roles.sql` |
| TM-21 | TB-2 | Information disclosure | The database server can be reached from any address of Azure, also of other customers, so the sign-in alone protects the data | accepted | RK-29 | D78, by the owner; looked at again before a beta version |
| TM-22 | TB-2 | Information disclosure | The cache answers with something old, or with what belongs to another person | open | none | #39 |
| TM-23 | TB-2 | Spoofing | Somebody who is not the platform reaches the published cache | open | none | #40 |

Tampering with a command through the text of a request has no row: the commands the code writes itself send each value as a parameter. Repudiation is TM-05; denial of service is TM-09 and TM-10.

### TB-3: platform and broker

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-24 | TB-3 | Tampering | An event is lost between the fact and its notification | treated | RK-05 | #56, #211, ADR 0008. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/OutboxTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/MotorcycleRegistrationTests.cs` and `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/EventQueueTests.cs` |
| TM-25 | TB-3 | Tampering | An event delivered twice is stored twice | treated | RK-17 | #21, D54. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/NotificationConcurrencyTests.cs` |
| TM-26 | TB-3 | Denial of service | A failure that does not pass sets good events aside, and nobody is told | open | RK-05 | #23, #166 |
| TM-27 | TB-3 | Spoofing | Somebody who is not the platform sends or reads events in the published broker | open | none | #23 |

Information disclosure is low here: an event holds data of a motorcycle and of no person. Repudiation and elevation of privilege have nothing of their own: only the worker sends and reads. Since #42 a message has the header `traceparent`. Only who may publish can write it (TM-27), and a false one changes only where the handling is shown: a text that is not a trace is ignored, and nothing of it is written in the log.

### TB-4: API and photos

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-28 | TB-4 | Tampering | A photo is written outside its folder | treated | RK-03 | #158. `MotorcycleRental/tests/MotorcycleRental.UnitTests/Infrastructure/TempStorageServiceTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LicencePhotoUploadTests.cs` |
| TM-29 | TB-4 | Tampering | A file is accepted as a photo by its name alone | treated | RK-03 | #24, D223: the first bytes have to be of the format of the name, and the photo is answered with that type and `nosniff`. `MotorcycleRental/tests/MotorcycleRental.UnitTests/Domain/LicencePhotoFormatsTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LicencePhotoReadingTests.cs` |
| TM-30 | TB-4 | Information disclosure | A photo that was replaced stays stored | treated | RK-03 | #24, D222: it is removed after the new one is saved, and what a removal that failed left goes with the next photo. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LicencePhotoUploadTests.cs` |
| TM-31 | TB-4 | Information disclosure | When photos can be read back, somebody other than the driver and the administrator reads one | treated | RK-01 | #24: the API reads the photo and asks the check of #29 (`Caller.MayRead`) each time; no address of the storage is given to a client. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LicencePhotoReadingTests.cs`, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CrossDriverTests.cs` |
| TM-57 | TB-4 | Tampering | The photos are lost when the published container restarts, because its templates do not choose the storage and the folder is the default | open | RK-03 | #308 (PA-108). At the LCO gate the owner accepted the temporary folder only until the file storage exists |

Spoofing, repudiation and elevation of privilege are the ones of TB-1: a photo arrives only through the API. Denial of service is TM-09.

### TB-5: GitHub and the cloud account

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-32 | TB-5 | Spoofing | A stored key of the cloud is stolen from the pipeline | treated | none | #14: no key is stored. `infra/github-identity.sh` and `.github/workflows/deploy.yml` |
| TM-33 | TB-5 | Elevation of privilege | The pipeline changes any resource of its group, also what guards the database | open | RK-29 | #309. The owner chose the role Contributor on the resource group (D63, D67): it trusts `main` only and has no role outside the group. The answer on the rest waits for the return to the cloud |
| TM-34 | TB-5 | Tampering | A change reaches `main` without the checks | treated | RK-33 | #204. `.github/rulesets/main.json` |
| TM-35 | TB-5 | Tampering | Whoever holds the sign-in of the owner changes the rules, or a pull request changes the checks that judge it | accepted | RK-33 | D176, by the owner: no approval is asked (#204), in a one-person project |
| TM-36 | TB-5 | Information disclosure | A secret enters the public repository | treated | RK-11 | #15, #204. `.github/workflows/gate.yml` and `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/VersionedSettingsTests.cs` |
| TM-37 | TB-5 | Information disclosure | A secret in a form that the scanner does not know enters the repository | accepted | RK-11 | D177, by the owner |
| TM-38 | TB-5 | Tampering | A package with a known vulnerability enters, directly or brought by another | treated | RK-21 | #204, #279. `.github/workflows/ci.yml` and `MotorcycleRental/Directory.Build.props` |
| TM-39 | TB-5 | Tampering | A tool of the build or a base image has a known vulnerability, and no check looks at it | open | RK-21 | #302 |
| TM-40 | TB-5 | Tampering | Somebody who is not the platform reads or replaces an image | treated | none | #16: no anonymous access and no shared user. `infra/platform.json` |
| TM-41 | TB-5 | Denial of service | The API stops, or a deploy fails, and nobody is warned | open | none | #166 |

Repudiation has no row: a change of the code and a deploy keep their author and commit in GitHub.

### TB-6: local stack and the network

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-42 | TB-6 | Information disclosure | Another machine of the network uses the local services, the identity provider among them | treated | RK-41 | #267, #27. `MotorcycleRental/check-ports.sh`, run by `MotorcycleRental/smoke-test.sh` |
| TM-43 | TB-6 | Elevation of privilege | The client agent, which decides by itself what to do, reaches more than the API and the identity provider, where it signs in as the test people | treated | none | #59, #28, D45. `MotorcycleRental/client-agent/proxy/allowed-hosts` |

The other categories have no row: the local stack holds invented data and serves one person.

### TB-7: identity provider (local only; the published one does not exist yet)

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-44 | TB-7 | Spoofing | The people made for tests, or a secret of the local provider, are versioned with a value that works somewhere else | treated | none | #27, D186: the versioned file has no password and no secret, and the ones of the machine are random. `MotorcycleRental/check-realm.sh`, run by `MotorcycleRental/smoke-test.sh` |
| TM-45 | TB-7 | Elevation of privilege | The role of administrator is given to who should not have it, or is read from a place the person can change | treated | RK-01 | #27, #28. Who signs up gets `driver` alone, that role holds no other and no client sees another one (`MotorcycleRental/check-realm.sh`); the API reads the role only in the claim `roles` of a signed token (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/TokenTests.cs`) |
| TM-46 | TB-7 | Spoofing | A sign-in is taken from the browser of a person and used by another | treated | RK-68 | #32, D236: a stolen code is useless without the PKCE proof, and a code that the tab did not ask for is refused; no token is in a storage of the browser, the ID token that goes in the address of the sign-out is refused by the API, and the sign-out ends the session at the provider (`web/src/app/auth/oidc-provider.spec.ts`, `web/src/app/auth/session.spec.ts`); the page runs only its own files (`web/nginx.conf.template`, read by `MotorcycleRental/smoke-test.sh`). What is left is RK-68 |
| TM-47 | TB-7 | Spoofing | The people made for tests, or the settings made for development, reach the published environment | open | none | #30 |

A token that was changed, or signed by somebody else, is refused (#28, `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/TokenTests.cs`). Repudiation is TM-05. Information disclosure and denial of service depend on the published provider, which is not chosen, and are looked at before the plan of #30.

### TB-8: payment provider and live channel

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-48 | TB-8 | Spoofing | A confirmation of payment is forged | treated | RK-14 | #68: an event with no signature, with a wrong one or changed after it was signed is refused, and so is an old one (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/PaymentWebhookTests.cs`, `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/WebhookVerifierTests.cs`). The answer does not say which was wrong |
| TM-49 | TB-8 | Tampering | The same confirmation is processed twice | treated | RK-14 | #68, D254: one statement of the database pays only what is not paid, also with many deliveries at the same moment (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/PaymentWebhookTests.cs`) |
| TM-50 | TB-8 | Elevation of privilege | What the simulator offers for tests can be used by a client | treated | none | #67: the controls are at a port of their own with a secret of their own (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/PaymentSimulatorTests.cs`), and the simulator shares no network with the client agent (`MotorcycleRental/smoke-test.sh`) |
| TM-51 | TB-8 | Information disclosure | A driver receives in the live channel the events of another | treated | none | #69: a payment is sent to the connections of its person, known by the `sub` of the token, and the hubs have no method that a client can call (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LiveUpdatesTests.cs`); each role has its address (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/LiveAccessTests.cs`). What every driver is told of a motorcycle does not say who rented it |

Repudiation: each event leaves its id with the payment, and a secret shared by the two sides proves nothing to a third person ([ADR 0012](adr/0012-payment-events-and-live-updates.md)). Denial of service is TM-09, which covers the address of the events and each opening of the live channel; how many connections one person keeps open has no limit (RK-85). A provider that is down holds only its own line.

### TB-9: logs, traces and monitoring

| # | Boundary | Category | Threat | State | Risk | Where it is treated, accepted or open |
|---|---|---|---|---|---|---|
| TM-52 | TB-9 | Tampering | A value of a request writes a false entry in the log | treated | none | #139. `MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/LogValueTests.cs` |
| TM-53 | TB-9 | Denial of service | One client fills the log | treated | RK-12 | #210, #256. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/RequestLogTests.cs` |
| TM-54 | TB-9 | Repudiation | Many addresses together reach the daily cap of the log, and what happens later that day is not recorded | open | RK-12 | #304 |
| TM-55 | TB-9 | Information disclosure | Personal data goes into the traces | treated | RK-76 | #41, D261: a list of what may leave, and not of what may not. `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/TelemetryPrivacyTests.cs` reads the bytes that leave. Since #42 the list has three names of the messages, filled from our settings, and the name of a span, which no list filters, is written by the code and never read from a message: `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/EventTraceTests.cs`. So is the one of a request for a charge, whose trace has no id of the rental: `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ChargeRequestTests.cs` (#350) |
| TM-56 | TB-9 | Information disclosure | Somebody who should not opens the monitoring view | open | none | #308 (D280). The local view asks for a token and answers on this machine only (TB-9); #43 published none. With it, `server.address`, the `Host` header of the client, is rated again before a view is published, and an automatic search for personal data in the view is made, which none does today (the owner, 2027-01-01) |

Spoofing and elevation of privilege have no row: today the log is read only with the access to the cloud account, or on the machine itself.

## 6. What the sign-in has to guarantee

Questions, not answers. The plan of the issue named answers each one, and says which threats it closes.

**What is known on 2026-12-29:** the local provider is Keycloak, and the role reaches the API in the claim `roles` ([ADR 0003](adr/0003-identity-provider.md), #26). The provider of the published environment is not chosen; it is chosen in #30. By decision of the owner, registering as a driver asks for a sign-in.

**Answered by #27, for the local provider** ([result](milestone-2/027-local-identity-provider/result.md)):

- Question 2, its part of #27: `admin` is given in the realm file, or by hand in the console by who has its password. Who signs up gets `driver` alone. The role reaches the token in `roles`.
- Question 12: the test people and their roles are in the versioned realm file; the passwords, the one of the console and the one of the database of Keycloak are random, in the `.env` of the machine. The clients are public and have no secret, and Keycloak makes its signing keys in its database. That the file of the people has no password was taken in the work, told to the owner on 2026-12-29, who asked for no change (D186).
- Question 13: yes. The port is published on `127.0.0.1` (`MotorcycleRental/check-ports.sh`).

**Answered by #28** ([result](milestone-2/028-api-authorization/result.md)):

- Question 1: the API believes a token only when the signature is of a key of the provider, the issuer is the one of the setting `Authentication:Issuer`, compared by a check of our own, the audience is `moto-rental-api`, and it has not ended (30 seconds of tolerance, D202).
- Question 2, its part of #28: the role is read in `roles` and nowhere else.
- Question 3: closed. A mark that is missing asks for a signed-in caller (D198).
- Question 4: public are the health and the readiness (asked by programs with no person), the plans (the price list) and, where it is turned on, the document of the API. The state of the outbox is for the administrator; the available motorcycles for who signed in, because they show plates; the sign-up for the role `driver`.
- Question 8: the administrator reads drivers and rentals, and does not sign up, rent or return for a driver (D198).
- Question 10, its part of #28: a token already given is worth until it ends, about five minutes, and the owner accepted it (PA-87).
- Question 11: the id of the person in the provider, in the entry of each request, and no name, e-mail or token (D203).
- Question 14: `AuthorizationMatrixTests.Every_endpoint_has_a_row`.

**Answered by #29** ([result](milestone-2/029-driver-identity/result.md)):

- Question 5: the `sub` of the token is written in the driver at the sign-up and never changed, and a unique index keeps one driver for each person (D207). A driver stored before has none, and nobody claims it through the API (PA-103).
- Question 6: nothing shows it. The platform refuses a document already registered and a second sign-up of one person; what is left the owner accepted for now on 2026-12-30 (PA-106).
- Question 7: read and change what is theirs, and nothing of another driver, whose record answers 404 as an id that does not exist (D214). `CrossDriverTests` has a row for each address with an id, and fails when a new one has none.
- Question 8, its part of #29: the administrator reads any driver and any rental, and changes none; who has both roles changes only their own.
- Question 9: the `sub` enters the hash of the scope (D211). An answer stored before is given to nobody.

**Answered by #32** ([result](milestone-2/032-angular-login/result.md)):

- Question 10, how a sign-in ends: with "Sign out", which clears the page and ends the session at the provider, when the provider refuses to renew it (30 minutes with no renewal, or 10 hours), or, since #33, when the token was refused and the provider does not answer the renewal: the page then keeps nothing of the person and says that the session at the provider may still be open (PA-119, decided by the owner on 2026-12-30). The provider gives the same refresh token at each renewal, on the local stack only, looked at again in #30 (PA-118). The page renews a token only when the API answers 401, so nothing keeps alive the session of an absent person. A tab that is reloaded asks the provider again, with nothing typed. When the provider does not answer a sign-out, the page says that the session there may still be open (PA-119).

### Before anything is published again: the local sign-in

| # | Question | Issue | Threats |
|---|---|---|---|
| 1 | Who says who the caller is, and what does the API check in a token before it believes it? | #26, #28 | TM-01, TM-04 |
| 2 | How does a person become administrator, who can give that role, and how does it reach the token? | #26, #27, #28 | TM-04, TM-45 |
| 3 | What happens to an endpoint that nobody marked: is it closed until somebody opens it? | #28 | TM-04 |
| 4 | Which endpoints stay public, and why each: the health, the state of the outbox, the document of the API, the plans, the available motorcycles, the sign-up? | #28 | TM-07 |
| 5 | How is a driver of the platform tied to one identity, once and with no way to change it to another person? | #29 | TM-01 |
| 6 | What shows that the document of a sign-up belongs to who sends it, and if nothing can, what does the platform do about it? | #29 | TM-02 |
| 7 | What may a driver read and change? The check of the owner covers the photo, the creation and the return of a rental, and also reading a driver, reading a rental and the simulation of a return. The resource of another driver answers 404 (D150) | #29 | TM-01, TM-03, TM-31 |
| 8 | What may the administrator do with the data of a driver? | #28, #29 | TM-03, TM-04 |
| 9 | How does the caller join the scope of the idempotency key, also for an answer stored before? | #29 | TM-06 |
| 10 | How long does a sign-in last, how does it end, and what happens to a token already given when a person loses a role? | #26, #28 | TM-45, TM-46 |
| 11 | What is recorded about who did what, without writing personal data or a token in the log? | #28 | TM-05 |
| 12 | Where do the keys, the secrets and the test people of the local provider live, so that no credential is versioned and none of them is valid elsewhere? | #27 | TM-44 |
| 13 | Does the local provider answer only to the machine itself, like the other local services? | #27 | TM-42 |
| 14 | Which test fails when a new endpoint is added with no rule about who may call it? | #28 | TM-01, TM-04 |

### Left for the return to the cloud

| # | Question | Issue | Threats |
|---|---|---|---|
| 15 | Which provider serves the published environment, and which answers above change with it? | #30 | TM-45, TM-47 |
| 16 | Where do its keys and secrets live, who can read them and how are they changed? | #30 | TM-47 |
| 17 | What keeps the test people and the development settings out of it? | #30 | TM-47 |
| 18 | What shows that the environment is not open to anyone, even for a moment, before the sign-in works there? | #30 | TM-01, TM-04 |

## 7. What was left out

**Subjects:** the security of GitHub, of Azure and of the computer of the owner; attacks on people; laws about personal data, because the scenario is fictional and the people are invented. The screens (#32 to #37, #70) are inside the Angular front end of the drawing. The issues #26, #38, #66, #84 to #89 and #282 add no component.

**Threats whose risk is "none".** The register has no row for them, for one of these reasons:

- they were treated by an issue before they had a row, or before the component was used: TM-11, TM-12, TM-18, TM-32, TM-40, TM-43, TM-44, TM-50, TM-52, TM-58;
- they come with a component that does not exist yet, and its issue answers them: TM-22, TM-23, TM-27, TM-47, TM-56;
- they are recorded in a decision or in an issue, and not in the register: TM-06 (ADR 0009, D211), TM-07 (D104, D198), TM-41 (#166).

**Risks of the register with no threat here:**

| Risk | Why |
|---|---|
| RK-02 | A pricing rule changed by mistake: an error of who develops, with no attacker |
| RK-04 | How the API starts in the cloud |
| RK-08 | A return before the start is a rule of the return, already refused |
| RK-09 | The start date of a rental is a rule of the business |
| RK-10 | A rental without a photo is a rule of the business, refused since #57 |
| RK-13 | The version of the runtime; the vulnerable parts are in RK-21 |
| RK-15 | What public text claims |
| RK-16 | The size of the plan |
| RK-18 | A client that repeats its own request; what callers share is TM-06 |
| RK-19 | How the consumer wakes with scale to zero |
| RK-20 | The end of a free allowance |
| RK-22 | A wrong conclusion of who reads the code. It applies to this page too |
| RK-23 | A checker of the pages that answers wrong |
| RK-24 | A date that was not recorded |
| RK-25 | A year that was fixed in the code |
| RK-26 | Two registrations of one plate ended in an error, not in a wrong record |
| RK-27 | The response time |
| RK-28 | Input with a meaning nobody chose: a rule of the business, with no boundary crossed |
| RK-30 | One rule written in two places refused a valid request |
| RK-31 | A race between the administrator and a rental, with nobody gaining by it; the lock of ADR 0011 keeps the rule |
| RK-36 | A mistake that a new request could bring, answered as an error |
| RK-37 | A test that depends on another |
| RK-39 | A simulation that told something false, already corrected |
| RK-53 | How the worker of the local stack starts, with no attacker |
| RK-57 | The API depends on the identity provider to know its callers: a failure, with no attacker |
| RK-60 | A driver left with no person: nobody gains by it |
| RK-63 | A photo and its reference that do not agree: a failure, with no attacker |
| RK-67 | Three settings of the front end that have to agree: a failure, with no attacker |
| RK-72 | A copy of rules and types in the screen that may differ from the API: a failure, with no attacker |
| RK-73 | A charge that waits or was refused, and nobody is told: a failure, with no attacker |
| RK-74 | A page that does not say that its session ended: a failure, with no attacker, and the page keeps no token |
| RK-75 | Good confirmations refused by a secret or a clock that does not agree: a failure, with no attacker |

## 8. When this page is read again

- Before the plan of each of #26, #27, #28, #29 and #30 is written.
- When an issue adds a component or an actor, or moves a boundary. The same pull request changes the drawing and the table.
- Before the published environment changes, is removed or comes back.
- When an open threat is closed: its state changes in the pull request that closes it.
- At the end of each milestone, together with the rating of the risks.

## 9. Traceability

There are 58 threats: 41 treated, 6 accepted and 11 open. 39 come from a risk of the register and 19 have none.

**Threats by boundary:** TB-1 has 19, TB-2 has 5, TB-3 has 4, TB-4 has 5, TB-5 has 10, TB-6 has 2, TB-7 has 4, TB-8 has 4, TB-9 has 5.

**Risks to threats.** 18 of the 50 risks have a threat; the other 32 are in section 7.

| Risk | Category in the register | Threats |
|---|---|---|
| RK-01 | Security | TM-01, TM-02, TM-03, TM-04, TM-05, TM-08, TM-31, TM-45 |
| RK-03 | Security | TM-28, TM-29, TM-30, TM-57 |
| RK-11 | Security | TM-36, TM-37 |
| RK-14 | Security | TM-48, TM-49 |
| RK-21 | Security | TM-38, TM-39 |
| RK-29 | Security | TM-19, TM-20, TM-21, TM-33 |
| RK-34 | Security | TM-10 |
| RK-41 | Security | TM-42 |
| RK-68 | Security | TM-46 |
| RK-76 | Security | TM-55 |
| RK-05 | Product | TM-24, TM-26 |
| RK-06 | Product | TM-16 |
| RK-07 | Product | TM-16 |
| RK-12 | Cost | TM-09, TM-17, TM-53, TM-54 |
| RK-17 | Product | TM-25 |
| RK-32 | Product | TM-13, TM-14 |
| RK-33 | Process | TM-34, TM-35 |
| RK-35 | Product | TM-15 |

The 10 security risks of the register each have at least one threat.

**Open threats to issues:**

| Issue | Threats |
|---|---|
| #23 | TM-26 (with #166), TM-27 |
| #30 | TM-47 |
| #39 | TM-22 |
| #40 | TM-23 |
| #308 | TM-56, TM-57 |
| #166 | TM-41 |
| #302 | TM-39 |
| #304 | TM-54 |
| #309 | TM-33 |

**Accepted threats to decisions:** TM-02 to PA-106; TM-14 to D245; TM-17 to ADR 0002; TM-21 to D78; TM-35 to D176; TM-37 to D177.
