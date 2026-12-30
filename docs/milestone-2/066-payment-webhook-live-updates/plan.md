# Plan of #66: ADR 0012, payment confirmed by a signed event, and live updates

Approach: verification

The deliverable is a decision record. No code of the platform changes, so there are no scenarios and no unit tests. The failures of each mechanism are lines of the verification list, and #67 to #70 and #320 turn them into tests.

## Practice

**Architecture decision record**, as the issue names, in the [template](../../adr/0000-template.md): context, options with the good and bad of each, decision, consequences, cost, sources with the date read. As in [ADR 0003](../../adr/0003-identity-provider.md), one part goes from the simple to the complex, because the record is also study material: each step says which limitation asks for the next.

The research was one round of official pages, for 23 closed questions. **Q1 to Q23 in this plan point to its answers**, in `evidence/01-research.md`. The record cites the page and its date, never the Q. What was not found is written as not found.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Two records, one for the payment and one for the live channel | The issue asks for one, and the channel exists to show the payment. The two halves have their own sections, so a later record can replace one of them |
| A prototype of the channel before the record | It is #69. What the choice leans on is documented behaviour; what is not is under "Not confirmed" |
| A contract file between the platform and the simulator (OpenAPI, or a contract test) | #320 looks at it in its own plan. The record gives the contract in tables, enough to write that test from |
| A scored table with weights | It would dress up a judgement. Nothing was measured here, and the record says so |

## What is already settled

- The platform asks for the charge when it registers the return, and the screen only follows (PA-93, the owner). #320 builds it from the worker, outside the request of the return.
- The provider is a simulator; no real money moves; everything runs locally; no Azure resource is created.
- Left to others: how processed events are stored and where the state is read (#68, the first with the owner); the paths of the new addresses (#67, #68, #69); how the operator sees a waiting charge (#320).

**The number is 0012.** The title of the issue says ADR-0005, which is the record of the architecture principles. 0004 is missing on disk because the title of #44 has it (`docs/adr/README.md`), so it is skipped. The title of the issue stays: `docs/roadmap.html` has the same words.

## Facts of the code the record leans on

Paths under `MotorcycleRental/src/`.

| Fact | Where |
|---|---|
| The return is saved in one commit, and nothing is recorded about its payment | `MotorcycleRental.Application/Services/RentalService.cs`, `ProcessReturnAsync` |
| An event that fails holds all the ones after it, and the round keeps its transaction open while it sends | `MotorcycleRental.Application/Outbox/OutboxDispatcher.cs`, `MotorcycleRental.Infrastructure/Repositories/OutboxRepository.cs` |
| Only one kind of event is known to the outbox | `MotorcycleRental.Application/Outbox/StoredEvents.cs` |
| A rental is returned once, kept by the version of its row; its amounts have two decimals | [ADR 0006](../../adr/0006-concurrency.md); `MotorcycleRental.Infrastructure/Data/Configurations/RentalConfiguration.cs` |
| **The worker, and not the API, stores a notification; the API stores a rental and a return** | `MotorcycleRental.Worker/WorkerHost.cs`, `MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs` |
| Each client address has 100 requests a minute; a JSON body has 64 KB | `MotorcycleRental.Api/appsettings.json`, `MotorcycleRental.Api/Limits/RateLimiting.cs` |
| The sentence of a 401 tells a person to sign in | `MotorcycleRental.Api/Errors/ErrorAnswer.cs` |
| A token is read from the header `Authorization` only, and a public endpoint does not read it | `MotorcycleRental.Api/Security/TokenAuthentication.cs` |
| The entry of a request has the path and not the query, and is written when the request ends | `MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs` |
| The template of the cloud has from 0 to 1 replica of the API, and no worker and no broker | `infra/api.json` |
| The first request after a scale to zero took 27 s (#16) and 23.8 s (#138) | `docs/guide/cloud.md`, RK-27 |

## The record

`docs/adr/0012-payment-events-and-live-updates.md`, title "A payment is confirmed by a signed event, and the screens are told over SignalR". Status: accepted under the owner's standing instruction. "Decided by": who asks for the charge is of the owner (PA-93); the rest is the recommended option (D208 to D210).

It keeps the headings of the template. "Context and problem" has part 1 below, "Decision drivers" part 2, "Decision" parts 4 to 6 as subsections, "Consequences" part 7. Added: "From the simple to the complex" (part 3) and "Questions for the migration" (part 8). "Options considered" lists the four kinds of channel and the ways to learn of a payment (steps 1, 4 and 5 of the first ladder); "Pros and cons of the options" has the good and the bad of each, from the tables below; "Sources" has each page and its date.

**First sentence of the record, in bold:** the payment provider is a simulator, a program of this repository; no real money moves, and no card or bank data exists.

### 1. Context, and the three stories

- **The driver pays and sees the confirmation.** As a driver, when I return the motorcycle I want the amount due to be charged without doing anything else, and to see on the same screen that the payment was confirmed, so that I know I owe nothing. If I close the page, the charge goes on, and I find its state when I come back.
- **The driver sees the availability change.** As a driver choosing a motorcycle, I want one that somebody else has just rented to leave my list, and one that was returned to come back, so that I do not choose what I cannot have.
- **The administrator sees a new notification.** As an administrator with the notifications open, I want a new one to appear by itself, so that I do not have to keep reloading the page.

### 2. Decision drivers

In order: nobody is charged twice, and nobody can mark a rental as paid but the provider; a failure of the provider or of the channel changes no answer of today; it runs on one machine at no cost; the fewest new parts; it works with more than one instance; what is learned from it.

### 3. From the simple to the complex

Terms to define at first use, one plain sentence each: webhook, signature with a shared secret (HMAC), replay, tolerance, idempotent, at least once, polling, server-sent events, WebSocket, SignalR, hub, backplane.

**The payment**

| Step | What it solves | What still fails, and so asks for the next |
|---|---|---|
| 0. As today | The return says the amount | Nothing settles it |
| 1. The API calls the provider inside the return | The charge is asked for | The driver waits for the provider; and with it down, either the return fails or the rental is returned with no charge. The same shape of failure was reproduced with the broker before the outbox ([run](../../milestone-1/056-outbox/evidence/before-no-broker.txt)) |
| 2. The charge is stored with the return, and the worker asks | The answer does not depend on the provider, and no charge is lost | The provider accepts and the answer is lost: asked again, two charges |
| 3. The charge has an identity, the rental | A repeat is the same charge | The platform does not learn when it is paid |
| 4. The platform asks the provider from time to time | It learns. No address to open and no signature | A call for each unpaid charge at each interval, and a delay of up to one. **With one simulated provider this would be enough.** The next step is taken because the story asks for it and because it is what is to be learned |
| 5. The provider tells: a webhook | No delay and no useless call | The address is open: anyone can say "paid" |
| 6. A signature | Only who has the secret can say it | A copy of a good event can be sent again |
| 7. The time is inside the signature, with a tolerance | An old copy is refused | Inside the tolerance a copy passes, and an honest sender also repeats |
| 8. The id of the event is recorded, and "paid" is final | A repeat changes nothing | An event that never arrives |
| 9. The platform asks for the same charge again | The provider sends its event again | A provider that never answers: a person has to look (PA-104) |

**The screens**

| Step | What it solves | What still fails, and so asks for the next |
|---|---|---|
| 0. Reload | – | The person has to think of it |
| 1. The screen reads again every few seconds (polling) | All three stories, with nothing new to run and any number of instances | Every open screen asks all the time. At one read each 5 s a screen spends 12 of the 100 requests a minute of its address, so nine behind one address pass the limit (counted, not measured) |
| 2. Server-sent events | One open answer, from the server to the screen | Groups by role and by person, and reconnection with a new token, are for us to write |
| 3. Plain WebSocket | Both directions, which no story needs | The same as 2, and also the format of the messages and the check that the other side is alive |
| 4. SignalR | Groups, connection by person and a client that reconnects come with it | It knows only the connections of its own process |
| 5. The change is stored with the fact, and every instance reads the new changes each second | A change made in any process reaches every connection | Up to a second of delay, and a message is lost while a screen is disconnected |
| 6. Each connection starts by reading the state | A lost message costs a delay and never a wrong screen | – |

The record writes under the second table: **no measurement asks for more than step 1.** It is taken further by the wish of the story, by the pages written for it (#69, #70) and as study (PA-105). Step 5 is not only for the cloud: the notification is stored by the worker, another process than the API that holds the connections, so it is needed with one instance too.

### 4. D208: the contract of the charge and of the event

**The charge request**, from the worker to the simulator:

```
PUT /charges/{rentalId}
Authorization: Bearer <secret of the charge>
{ "amountInCents": 21000, "currency": "BRL" }
```

| Choice | Chosen | Left, and why |
|---|---|---|
| What identifies a charge | The id of the rental: a rental is returned once, so it has one charge | A new id for each attempt: a lost answer becomes two charges. A key that expires, as in [ADR 0009](../../adr/0009-idempotency-key.md): a provider down for longer than its life would charge twice |
| How it is sent | `PUT` at the address of the charge: a repeat is the same request | `POST` with an `Idempotency-Key`, as Stripe has: one more value to keep, and Stripe may remove a key after 24 hours, when a repeat is a new request (Q6). A real provider that asks for it is served in the adapter, behind the interface of the application |
| Amount | Whole cents, taken from `FinalAmount` | A decimal: each language reads it its own way, and the amount is compared later |
| Who may ask | A secret in the header, another than the one of the events | One secret for both: whoever reads one direction speaks for the other |

| The provider answers | It means | The platform |
|---|---|---|
| 201 | The charge was created | Records that it was accepted |
| 200 | It already exists with the same amount. If it was already confirmed and the event is not on its way, the provider sends the event again, with the same id | The same |
| 422 | It refuses this charge for good | State `Refused`; does not ask again |
| Anything else, no answer, or more than 10 s | It passes, or it is a mistake of ours (a wrong secret, another amount for the same rental: 409) | Asks again, with a wait that doubles from 5 s to 5 minutes, with no end; the attempts and the last error are stored. A 4xx is an Error in the log, the rest a Warning |

Only 422 ends the attempts, so a wrong setting that is corrected needs no hand work on the data. The body of every answer says `"simulated": true`.

**Recommended to #320, not closed here:** one row for each payment, made in the commit of the return, unique by rental, with its own line in the worker, and not a new type in `OutboxMessages`, where a provider that is down would hold the motorcycles. Charges need no order, so one that fails does not hold another. The worker claims a row by moving its next attempt forward, commits, and only then calls: no transaction is open during the call.

**The event**, from the simulator to the API, at an address given by a setting:

```
POST <address of the platform>
webhook-id: <id of the event>
webhook-timestamp: <time of this attempt, in seconds>
webhook-signature: v1,<signature>
{ "type": "payment.confirmed", "timestamp": "2030-06-18T14:00:00Z",
  "data": { "rentalId": "…", "amountInCents": 21000, "currency": "BRL", "simulated": true } }
```

| Choice | Chosen | Left, and why |
|---|---|---|
| Kinds of event | `payment.confirmed` alone. A kind that is not known is acknowledged and ignored, so one can be added later | `payment.refused`: the simulator refuses when asked (422), and #67 plans one event. A real provider that refuses later would need it |
| Signature | HMAC-SHA256 of `id.timestamp.body`, over the bytes received, compared in constant time, in the form of Standard Webhooks (Q1) | A header of our own: the same work with no document to read. HTTP Message Signatures (RFC 9421): more to implement than one shared secret asks for (Q3). A pair of keys: useful when the receiver must not be able to sign; here both programs are ours. The secret sent in a header: does not protect the body or the time |
| Id of the event | One for each event, the same in every attempt: it is the idempotency key of the platform. It has no full stop, which separates the signed parts | – |
| Time | **Of the attempt, signed again each time.** The time of the fact is in the body | The time of the fact: an event would be refused for ever after the platform is down for longer than the tolerance |
| Tolerance | 5 minutes, before and after the clock of the API: a choice, the same as the default of the libraries of Stripe (Q4). Standard Webhooks asks for a tolerance and gives no number (Q2) | Shorter: refuses good events when clocks differ. Longer: a copy is worth more time |
| Changing the secret | The header can carry more than one signature; one secret is configured | Two active secrets: nobody asks for it yet |

**What the platform answers.** One rule: **2xx when the sender is who it says and sending again would change nothing; an error in every other case.** The shapes are the ones of [ADR 0007](../../adr/0007-error-shape-and-status-codes.md), and there is no new status.

| The event | Answer | Stored |
|---|---|---|
| Good, of a rental that waits | 204 | `Paid`, the id of the event, the time |
| The same again, in sequence or at the same moment | 204 to both | Nothing more |
| Another event, of a rental already paid | 204 | Nothing |
| Good signature, and no payment for that rental | 204 | Nothing; a Warning in the log. It is not a race: the payment is stored before its charge is asked for |
| Good signature, another amount than the one due | 204 | Nothing; the rental still waits; an Error in the log |
| Good signature, kind not known | 204 | Nothing |
| Signature wrong or missing; time missing or outside the tolerance | 400, "The event was refused: its signature or its time is not valid" | Nothing; the log says which |
| Good signature, body that cannot be read | 204 (corrected after the review: the 400 broke the rule above) | Nothing; an Error in the log |
| Body over the limit; too many requests | 413; 429 with `Retry-After`, as today | Nothing |
| The platform could not do the work | 500 | Nothing |

Written with their reason: 204 and not 404 for an unknown rental, because the sender repeats on any error; 400 and not 401, because the 401 of this API tells a person to sign in; one sentence for signature and time, so that a stranger does not learn which was wrong.

**How the sender repeats.** Each attempt waits 10 s for the answer. Anything but a 2xx is repeated after 5, 10, 20, 40, 80, 160 and 320 s: 8 attempts in about 12 minutes; it waits longer when `Retry-After` says so. Then it stops and writes it in its log. In the cloud the first attempt would time out against an API scaled to zero (27 s) and a later one would be served. All the numbers of this section are choices and settings; none was measured. Standard Webhooks recommends 15 to 30 s of wait and retries over days; ours are shorter because the hourly request (D209) brings the event back. Stripe and Adyen are the examples of senders that repeat and may deliver twice; GitHub does not repeat by itself (Q5).

**What the simulator offers for tests (TM-50).** Its controls are not part of the contract. They ask for a third secret, are served by an address apart, and the simulator is not in the network of the client agent (`client_agent_sandbox` of the Compose file). Never chosen by the amount or by the rental, because a driver chooses both with a date. The three secrets are random, made by `init-env.sh`, and none is versioned. The one of the events has the form of Standard Webhooks: 24 to 64 random bytes in base64, after the prefix `whsec_`.

### 5. D209: the states, and what happens when no confirmation arrives

| State | Shown as | How it is reached | How it is left |
|---|---|---|---|
| `Waiting` | "waiting for payment" | The return, in the same commit | A good event; a 422 |
| `Paid` | "payment confirmed" | A good event, from `Waiting` or from `Refused` | Never |
| `Refused` | "payment refused" | The provider answered 422 | Only a good event |

- It is a state of the payment and not of `RentalStatus`: the rental is `Completed` and the motorcycle is free whatever happens to the payment. A rental that is active, or returned before #320, has no payment, and the answer says so with an empty field.
- That the charge was accepted is a time in the row and not a state: the driver can do nothing with it, the operator can.
- **No confirmation:** the rental stays `Waiting`, with no end, and time alone never turns it into paid or refused. One hour after the charge was accepted, and each hour after that, the worker sends the same charge request. The provider answers 200 and sends its event again when there is one. So there is **one way to `Paid`**, the signed event; an answer of the provider never marks it, which is what FR-28 asks.
- **Refused for good:** nothing is asked again and the driver sees it. A new charge is out of scope, as are refunds and partial payments.
- The screen decides after how long it says that the confirmation is late (#70).

Left: giving up after some days and calling it refused (a payment that was made would be told as refused); marking as paid by the answer of the charge (a second way in, with no signature); a page for the administrator to mark it by hand (no issue asks for it).

### 6. D210: the live channel, and more than one instance

| Compared | Polling | Server-sent events | Plain WebSocket | SignalR |
|---|---|---|---|---|
| Meets the three stories | Yes, with a delay | Yes | Yes | Yes |
| What we write | A timer | Groups, reconnection with the token, keep-alive | The same and the format of the messages | A hub for each role |
| Token | The header of today | In the address: `EventSource` sends no header of ours (Q11) | In the address (Q12) | In the address, put there by its client (Q12) |
| More than one instance | Nothing to do | Needs step 5 | Needs step 5 | Needs step 5, or a product (Q14, Q15) |
| New package | None | None (Q10) | None | None in the API, one in the front end (Q9) |

**Chosen: SignalR, over WebSocket only.**

- **Two addresses, one for each role**, with the policies that exist (`Policies.Driver`, `Policies.Administrator`). So asking for the events of another role is a request to another address and is answered 403; no token is 401. A client has no method to call: it cannot name a group.
- **What is sent** is small and has no personal data. The screen reads what it needs by the API, with the rules of access of the API.

| Message | To | Carries |
|---|---|---|
| `paymentChanged` | The driver of the rental alone | Id of the rental, state |
| `availabilityChanged` | Every driver connected | Id of the motorcycle, available or not. Never who rented it |
| `notificationAdded` | Every administrator connected | Id of the notification |

- **The state is never only in the channel.** Each time a connection opens, the screen reads the current state after it is open, and not before: the other order can miss a change. Without the channel the platform works as today.
- **The connection ends when its token ends** (`CloseOnAuthenticationExpiration`, off by default, Q23): every five minutes locally. A role that was taken away lasts as long as in the API (PA-87).
- **The client tries again with no end**, also when the first opening fails or the server closed the connection, with a wait that grows to 30 s and a new token each time. The automatic reconnection of SignalR gives up after four tries and does not cover the first opening (Q9), so the policy is ours.
- **The token goes in the address**, because a browser cannot put a header on a WebSocket (Q12). The API accepts it there only at the two addresses, and it is never logged. ASP.NET Core writes the whole address at Information: the settings of production keep `Microsoft` at Warning, and `appsettings.Development.json` does not, so there the token would reach the log file. #69 turns that entry off in every environment, and tests it.
- **The `Origin` is checked**: CORS does not cover a WebSocket. Only the pages of the platform and the origins of `Cors:AllowedOrigins` open one, and an empty list lets no other in. It can be faked outside a browser, so it adds to the token and does not replace it.
- **WebSocket only**, with no negotiation: any instance can take the connection, with no affinity (Q13). The price: a network that blocks WebSocket has no live updates, and the screen shows the state when it is opened.

**Between processes: a table of changes, read every second.** Whoever stores the fact, API or worker, stores a row in the same commit: the kind, the ids of the message and, for a payment, whose it is. Each instance of the API reads the new rows and tells its own connections.

| Option | Good | Bad |
|---|---|---|
| Each instance reads a table of changes every second (chosen) | Nothing new to run or pay; nothing is told before its commit; a change waits in the table while an instance cannot read; no request waits for another because of a notice | Up to a second of delay; a query a second for each instance with somebody connected; a table to keep small |
| `LISTEN` and `NOTIFY` of PostgreSQL | No delay to speak of; the same commit (Q16) | **Commits that notified wait for each other** (Q17, by the source code; the cost is not published), so rentals of different motorcycles would queue. **A full queue makes the commit fail**: extreme (8 GB), but then a notice refuses a rental. What is sent while nobody listens is lost, and a dead connection may go unnoticed without `Keepalive` (Q21) |
| Redis as backplane | A documented way of SignalR (Q14) | A service that the owner deferred (D184); 11.68 dollars a month published ([ADR 0002](../../adr/0002-azure-services-and-cost.md)); and the worker has to reach it too |
| Azure SignalR Service | The connections leave the API | Only in the cloud; 20 connections in its free tier (Q15); it needs the negotiation that is turned off here (Q13), so the client would change too |
| RabbitMQ to every instance | It is in the local stack | The API would hold a connection to the broker, which ADR 0008 took away; there is no broker published |
| Sending a person always to the same instance | – | Solves nothing alone: the change is made in another process |

**Why the table:** a second of delay costs nothing that a story asks for, and a notice may never delay or refuse a rental or a return. It is also the way the outbox already works here. `LISTEN` and `NOTIFY` is worth another look if a delay under a second is ever needed.

How it is read, for #69:

- Rows can be committed out of the order of their numbers. So each round reads by time, from one minute before the last round that worked, by the clock of the database, and skips the ids already told. A hint told twice is harmless.
- It reads only while somebody is connected. A round has a time limit of 5 s, and one that fails is a Warning and the next one tries again.
- The instances that read remove the rows older than an hour; two of them removing the same rows is harmless.
- The row of a rental may not add a trip to its creation (`RentalCreationTripsTests`): it goes in the same command as the rental, for example by a trigger. If it cannot, #69 stops and says so; the list of the test is not changed for it.
- The reading does not wait for a slow screen: a send to all waits for every connection, up to about 10 s (Q22).
- The entry of a live connection in the log is written when it closes, minutes later, and its opening counts in the limit of requests of its address.

### 7. Consequences

- Good: the return answers as today with the provider down; one way to paid; no new service but the simulator; the platform works without the channel.
- Bad: a charge can wait for ever, and nobody is told (PA-104). Bad: the state on the screen can be late. Bad: three secrets more. Bad: both sides have the secret of the events, so an event proves to the platform who sent it and proves nothing to a third person. Bad: more is built than anything measured asks for (PA-105).
- **What it costs.** Locally: no money; one container; one query a second for each instance with somebody connected. In the cloud nothing is created now, and the record gives, each with its official page and date:
  - A replica of the API that is up is charged at the active rate. The lower idle rate asks for a replica always on, and `infra/api.json` has a minimum of 0 (Q19). Up for 30 days: about 14.04 dollars, by arithmetic, with the whole free amount available.
  - Azure SignalR Service: free up to 20 connections and 20,000 messages a day; then 1.61 dollars a day for each unit (Q15).
  - Not found, and said so: whether an open connection keeps the API from scaling to zero (Q18), and how long the ingress lets it live (Q20).
  - A charge is asked for only where a worker runs, which is nowhere in the cloud until #23.
- **The failure table**, F1 to F29 below, with the issue that turns each row into a test.
- **What was left out:** a real provider, refunds, partial payments, a second charge, a second kind of event, two active secrets, messages kept for who was away, notices outside the open page.

### 8. Questions for the migration (Milestone 5)

Whether an open page keeps the API awake, and its cost (Q18, Q19); whether the 240 s limit of a request in the ingress also cuts a WebSocket (Q20), which the client would survive by opening again; the HTTPS address of the webhook and the time of the first attempt against a cold start; where the three secrets live.

## Decisions of this plan

Taken by the recommended option, for the table of `docs/milestones.md`.

| # | Decision |
|---|---|
| D208 | A charge is identified by its rental and asked for with a request that can be repeated; only 422 ends the attempts. The confirmation is one kind of event, `payment.confirmed`, signed with its id and the time of the attempt, with 5 minutes of tolerance. The platform answers 2xx when sending again would change nothing, and an error otherwise |
| D209 | A payment is `Waiting`, `Paid` or `Refused`, apart from the state of the rental. With no confirmation it waits with no end and the platform asks for the same charge each hour, which makes the provider send its event again. Only a signed event marks it as paid |
| D210 | The live channel is SignalR over WebSocket only, with one address for each role; each change is a row stored in the commit of its fact, and every instance reads the new rows each second, so a notice never delays or refuses a request. The messages are hints, and the state is read by the API at each connection |

RK-61 is **not used**. A confirmation that is forged or processed twice is RK-14, a connection that drops is RK-19. A charge that waits for ever is a consequence written here, and #320 decides on a row when the code that can cause it exists.

## Decisions for the owner

None stops the work; the plan follows the recommended option.

- **PA-104. What the business does with a rental that is never paid, or refused.** Recommended: nothing in Milestone 2; the driver sees the state, the operator sees the charge (#320), and the driver can rent again. Others: refuse a new rental while one is unpaid (a new rule, with its own issue); tell an administrator, who today has no screen for it.
- **PA-105. The live channel is more than anything measured asks for.** Recommended: SignalR, because the story, #69 and #70 were written for it and learning it is a goal. Other: polling every few seconds, which meets the three stories with no channel, no table of changes and almost nothing of #69, and could be replaced later. If changed: D210, #69, #70, SUC-18.

## What changes in each file

| File | Change |
|---|---|
| `docs/adr/0012-payment-events-and-live-updates.md` | New: the record |
| `docs/adr/README.md` | Row 0012 |
| `docs/architecture.md` | Section 6, the record; section 10, decision records: 11; version line. The arrows and parts stay planned, and change with #67 to #70 and #320 |
| `docs/system-use-cases.md` | SUC-16 E1: "the rental stays waiting for payment, planned (#68). The platform asks the provider for the same charge again each hour, planned (#320)", with the link. SUC-17: the endpoint line cites the record; E1 and E2 say 400 with the sentence of section 4, E2 also the 5 minutes; E3 says 204; each keeps "planned (#68)". SUC-18, endpoint: SignalR over WebSocket, planned (#69). Section 9: the two rows of #66 leave |
| `docs/functional-test-cases.md` | FT-107, FT-112 to FT-114 say the same as their flows, with the same quoted sentence. State of FT-107: `planned (#68, #320)`. Section 9: the row of #66 leaves, and FT-107 enters the row of #320 |
| `docs/ui-test-cases.md` | UT-102: "decided: #66", stays waiting and asked again each hour. The line that opens the section `payment` |
| `docs/prototype/states.js`, `docs/prototype/README.md` | `payment-late`: the note goes from `open` to `decided` (`#66`), and its row from "Not decided" to "Decided: #66". The line that opens `payment`. The last sentence on open choices loses #66 |
| `docs/threat-model.md` | The sentence after TM-51: repudiation, each event leaves its id with the payment, and a shared secret proves nothing to a third person; denial of service is TM-09, which covers the new address, and a provider that is down holds only its own line. TM-50: the controls ask for a secret and are outside the network of the client agent, planned (#67). TB-8: "Charge requests" enters what crosses. No threat changes state and no count changes |
| `docs/risk-analysis.md` | RK-19: #66 done, the channel is not the home of the state. Version line |
| `docs/business-use-cases.md`, `docs/process.md` | UC-12 "Today", and the sentence on the payment provider: the open issues, without #66 |
| `docs/Estudos/guia-de-estudo.md` | Row 14 of the reading list, in Portuguese |
| `docs/milestones.md` | D208 to D210 |
| `docs/milestone-2/roadmap-andamento.md` | A row for #66, with the next free task number; PA-104 and PA-105 |
| `docs/roadmap.html`, `docs/roadmap.md` | 66 enters `SNAPSHOT.closed`; one line in the timeline |
| `docs/milestone-2/066-payment-webhook-live-updates/` | `evidence/` and `result.md` |

**Not changed, on purpose.** `docs/requirements-specification.md`: FR-28 and FR-29 stay planned, and their list of issues is a trace. `docs/scope.md`, `README.md` and `CLAUDE.md`: nothing they say changes; a pattern enters `CLAUDE.md` with the code. DR-05, the data of a payment, stays planned in the requirements until #320 and #68 store it. Nothing in `MotorcycleRental/` or `infra/`.

**Two flows have no use case yet:** a charge refused for good, and an event with another amount. They need a flow, a functional case and, the first, a state of the prototype and a UI case, with their counts. #320 and #68 write them, because #29 is changing those pages now; the texts below say so.

#29 edits the same pages: `main` is merged into the branch before the last run of the checkers, and the counts are the ones of that moment.

### Texts for the issues

Whoever has access to GitHub adds them; the planner has none.

- **#66:** the link to this plan, right after "Approach".
- **#67:** "By ADR 0012: the charge is `PUT /charges/{rentalId}`; a repeat with the same amount answers 200, with another amount 409, and when the charge was confirmed and its event is not on its way the event is sent again with the same id; a test control makes it refuse for good (422). The controls ask for a secret of their own. The time in the signature is the one of the attempt. The id of an event has no full stop. The secret of the events is `whsec_` and 24 to 64 random bytes in base64, made by `init-env.sh`."
- **#68:** "By ADR 0012: the states, the answers and the 5 minutes; a tolerance of zero is refused at the start and never turns the check off. The change of state stores its row of the table of changes, once #69 has made the table. An event with another amount than the one due changes nothing and needs a flow (SUC-17) and a case."
- **#320:** "By ADR 0012: only 422 ends the attempts; one hour after it was accepted, and each hour after, a charge with no confirmation is asked for again. A charge refused for good needs a flow (SUC-16) and a case."
- **#69:** "By ADR 0012: one address for each role, over WebSocket only; each change is a row stored with its fact, read every second by each instance, with no trip more in the creation of a rental. Tested: two instances; the worker as the origin of a notification; rows committed out of order; a slow screen that does not hold the others; the connection that ends with its token; the token in no log, in Development too; an `Origin` that is not ours refused, with an empty list too."
- **#70:** "By ADR 0012: the page opens the connection again with no end, also after a first failure or a close by the server, with a new token, and reads the state after each opening. A payment can be refused for good; the prototype has no such state. The screen decides when a confirmation is late."

## Order of work

1. Done: the research, 23 questions answered from official pages.
2. Done: this plan was corrected with the answers. The one choice that changed is the way between processes, from `LISTEN` and `NOTIFY` to the table of changes; `result.md` says so.
3. **The writer starts here:** the answers copied to `evidence/01-research.md`; the record; then the other pages; then the registers and `result.md`.
4. The verification list, the review, the pull request with `Closes #66`, the texts for the issues.

## Verification list

In Git Bash from the root of the worktree; outputs in `evidence/`, with no path of the machine. `A=docs/adr/0012-payment-events-and-live-updates.md`.

| # | Proves | Check | Expected |
|---|---|---|---|
| V1 | Criterion 1, stories | `grep -nE 'As (a driver\|an administrator)' $A` | 3 lines, in business words: no address, status or name of a class |
| V2 | Criterion 1, options | Read "Options considered", "Decision" and "Pros and cons of the options" of the record | Each of the four kinds of channel and of the ways between processes has a good and a bad; each choice says what was left |
| V3 | Criterion 1, decision and cost | `grep -nE '^## Decision\|^### Consequences\|What it costs' $A` | One of each; at least one "Bad" |
| V4 | Criterion 2 | `grep -niE 'azure\|container apps\|managed redis\|service bus' $A` | Each line with a claim has a link to an official page and a date, or links the record that has them. Each link opened once, listed in `evidence/02-links-opened.txt` with its answer; the reviewer opens five and finds the sentence |
| V5 | Criterion 3 | `grep -n 'simulator' $A \| head -3` | The first sentence says that the provider is a simulator and no real money moves |
| V6 | Nothing not confirmed is stated as a fact | Each answer of `evidence/01-research.md`, and each line of "Not confirmed", beside the sentence of the record that uses it | A link and a date; "inference" or "by the source code" where the research says so; or written as not confirmed; or absent |
| V7 | Nothing is presented as measured | `grep -niE 'measur\|faster\|scal' $A` | Each figure links its evidence or is called a choice, a count or not measured |
| V8 | It can be followed | For each term of section 3, the line of the first use and of the definition | The same line. Each step says what still fails |
| V9 | The failures are told | F1 to F29 below against the record | All there, each with what is received, what is stored and an issue; no status outside ADR 0007, except 204, 401 and 403 |
| V10 | No page waits for #66 | `grep -rnE 'decided in #66\|planned \(#66\|Not decided: #66' docs --include=*.md --include=*.js --exclude-dir=milestone-2` | No line |
| V11 | The pages agree with the record | The rows of "What changes in each file" read beside sections 4 to 6 | The same status, sentence, time and names |
| V12 | The checkers of the pages | `node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs`; `.../085-system-use-cases/evidence/check-use-cases.mjs`; `.../086-functional-test-cases/evidence/check-test-cases.mjs`; `.../088-ui-test-cases/evidence/check-ui-cases.mjs`; `.../087-screen-prototype/evidence/check-prototype.mjs` | `0 differences` in each; decision records: 11; 118 functional cases, 106 UI cases, 104 states |
| V13 | The checkers of the repository | `node docs/tools/check-artifacts.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `node docs/tools/check-plan.mjs docs/milestone-2/066-payment-webhook-live-updates/plan.md` | 0 problems, 0 broken; BR 22, UC 15, FR 34, FT 118, NFR 16, DR 5, RK 41, SUC 19, UT 106, unless #29 entered first |
| V14 | V10 and V12 can fail | On a copy given by `--page`, put "decided in #66" back in SUC-17 E1 and run the checker of the use cases | `planned issues: #66 is closed`, exit 1 |
| V15 | Nothing is implemented | `git diff --stat origin/main -- MotorcycleRental infra .github` | Empty |
| V16 | Nothing sensitive | `git diff origin/main \| grep '^+' \| grep -E 'whsec_[A-Za-z0-9+/=]\|eyJ[A-Za-z0-9_-]\|Users[\\/]\|Bearer [A-Za-z0-9._-]{16}'`, with every new file already added to git; and the check of secrets of the pull request | No line; green. The pattern asks for a value after the prefix, so the prefix alone can be named. No example value is written: `<secret>` instead |
| V17 | Accents | `iconv -f utf-8 -t utf-8 docs/Estudos/guia-de-estudo.md > /dev/null` | Exit 0 |
| V18 | The whole suite | The six required checks of the pull request | Green; no code changed |

No request can show this change; `result.md` says so.

### The failures the record must tell

"Client" is who made the request of that row.

| # | Mechanism | What happens | What the client receives | What is stored | Issue |
|---|---|---|---|---|---|
| F1 | Charge stored with the return | The commit fails half way | Driver: 500, as today | Neither the return nor the charge | #320 |
| F2 | The same | The return is repeated with its key, or two arrive together | Driver: the first answer; or 409, "Rental is not active" | One return, one charge | #320 |
| F3 | The same | The worker stops before asking | Driver: the return was already answered; the screen says "waiting for payment" | The charge, asked for when the worker is back | #320 |
| F4 | Charge request | The provider is down or refuses the secret | Driver: the return as always, and "waiting for payment" | Attempts, last error, next attempt | #320 |
| F5 | The same | The provider never answers | The worker gives up at 10 s; the driver sees "waiting for payment" | As F4; no transaction was open during the call | #320 |
| F6 | The same | The provider accepted and the answer was lost | The worker asks again and gets 200 | One charge at the provider; accepted here at the second time | #67, #320 |
| F7 | The same | The worker dies between the claim and the call, or two workers run | The next attempt comes at its time; a request sent twice gets 200 | One charge | #320 |
| F8 | The same | One charge keeps failing while others and the events of motorcycles wait | Nobody waits for it: another charge is asked for, the notification arrives | Each its own row | #320 |
| F9 | The same | The provider refuses for good | Worker: 422. Driver: "payment refused" | `Refused`; the rental stays completed, the motorcycle free | #320 |
| F10 | The same | The confirmation arrives before the worker recorded that the charge was accepted | Provider: 204 | `Paid`; the worker writes only its own columns, never the state back, and stops asking | #68, #320 |
| F11 | Signed event | Forged, changed, or signed with another secret | 400 | Nothing | #68 |
| F12 | The same | An old copy, or a clock more than 5 minutes off | 400; an honest sender signs again with the time of the next attempt, and with a wrong clock is refused each time | Nothing; the rental waits, and the log says it was the time | #68 |
| F13 | The same | A copy inside the 5 minutes | 204 | Nothing more | #68 |
| F14 | The same | Two deliveries at the same moment | 204 to both: the one the database refuses reads again and finds it paid. Never 409 or 500 | One change, one id | #68 |
| F15 | The same | The database is down, or fails half way | 500, and the provider sends again | Nothing: the state and the id are in one commit | #68 |
| F16 | The same | The platform takes more than 10 s, or its answer is lost after the commit | Provider: no answer; it sends again and gets 204 | `Paid`, once | #67, #68 |
| F17 | The same | The row is held by another transaction | The event waits; past 10 s the provider leaves and sends again. If the wait ends in an error of the database: 500 | Nothing, or `Paid` once | #68 |
| F18 | The same | The 8 attempts end with the platform out | Nothing more is sent, until the platform asks for the charge again within an hour: then 200, and the event comes again | `Waiting`, then `Paid` | #67, #320 |
| F19 | The same | The provider never confirms | Driver: "waiting for payment", with no end | `Waiting`; asked again each hour; one charge | #320, PA-104 |
| F20 | The same | Many events from the one address of the provider pass the 100 a minute | 429 with `Retry-After`; it waits and sends again | Nothing in the refused ones | #67, #68 |
| F21 | Live channel | No token, a token that ended, or the address of another role | 401, 401, 403; the connection does not open. Nor does it from a page of another `Origin` | Nothing | #69 |
| F22 | The same | The provider of identity is down and the API has no keys | 500 in 10 s at most, as any request with a token | Nothing | #69 |
| F23 | The same | The connection drops, or its token ends | The screen says that it is reconnecting, comes back with a new token and reads the state, which has what it missed | Nothing: a connection stores nothing | #69, #70 |
| F24 | The same | It does not open: the API is down, or a network blocks WebSocket | The screen shows the state of when it was opened, says that live updates stopped, and keeps trying | Nothing | #70 |
| F25 | The same | A client reads slowly or stops reading | It loses its connection after about 10 s and reads the state when it is back; the others get their messages, and the next round does not wait for it (Q22) | Nothing | #69 |
| F26 | Table of changes | The commit is undone; or it is done and the process dies | Undone: the refusal or the 500 of today, and no message. Done: each instance finds the row and tells its screens | Neither the fact nor the row; or both | #69 |
| F27 | The same | A round fails, or takes more than 5 s, because the database is slow or down | Screens get no message; the next round that works starts from the last one that did. No request changes its answer because of a round | Nothing lost: the rows are kept for an hour | #69 |
| F28 | More than one instance | The change is made in one, or in the worker, and the person is connected to another; an instance stops | Every instance reads the row. The connections of the one that stopped open in another and read the state | – | #69 |
| F29 | Table of changes | A row is committed after another that began later | Told in the next round, by the minute read again. If its commit took longer than that minute, the screen learns at its next connection | The row | #69 |

## Not confirmed

The answers of Q1 to Q23 go, whole, to `evidence/01-research.md`, which the writer copies from the file of the researcher. Still not confirmed:

| What | What is done with it |
|---|---|
| Whether an open WebSocket keeps Azure Container Apps from scaling to zero (Q18), and how long its ingress lets one live (Q20) | Written as not found; section 8 keeps both |
| Whether the connections of the servers count in the 20 of the free tier of Azure SignalR Service (Q15) | Written as not found; the service is not chosen |
| Whether the automatic reconnection of the client starts when the server closes because the token ended | The policy of the page does not lean on it; #69 and #70 see it |
| How much time `NOTIFY` adds to a commit (Q17) | Written as not known; the choice does not depend on it |
| Whether the row of a change can go in the same command as the rental with no trip more | `RentalCreationTripsTests` tells it in #69 |
| Whether the check of an `Origin` lets everyone in when its list is empty | #69 tests that it does not |
