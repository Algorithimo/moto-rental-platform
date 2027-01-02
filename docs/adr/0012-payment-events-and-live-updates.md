# 0012. A payment is confirmed by a signed event, and the screens are told over SignalR

**The payment provider is a simulator, a program of this repository: no real money moves, and no card or bank data exists.**

- Status: accepted under the owner's standing instruction
- Date: 2026-12-30
- Decided by: the repository owner for who asks for the charge (the platform, when it registers the return: PA-93, 2026-12-29); the rest is the recommended option, taken without waiting (D208 to D210 in [milestones.md](../milestones.md))
- Issue: #66

The simulator is built (#67); how it keeps the charges and what a restart changes is D218 in [milestones.md](../milestones.md). The request of the charge is built (#320, 2026-12-30), as recommended below: one row for each payment, a line of its own in the worker, and D251 to D253 in the same page. The event is received (#68, 2026-12-30): the signature and the time are checked over the bytes, the payment is paid by one conditional statement, and the rental tells its payment; the choices are D254 to D256. The live channel of the API is built (#69, 2027-01-02): its rows are written by triggers of the database, the ids remembered between rounds are the ones of the rows, and the choices are D304 to D308. The decision did not change. The screens that listen to it are step 2 of #70.

## Context and problem

A return ends with an amount due, and nothing settles it. The provider has to charge it and say that it was paid, and three screens should change without being reloaded. How does the platform ask for a charge, how does it believe that the charge was paid, and how does it tell the person who is looking?

Three stories:

- **The driver pays and sees the confirmation.** As a driver, when I return the motorcycle I want the amount due to be charged without doing anything else, and to see on the same screen that the payment was confirmed, so that I know I owe nothing. If I close the page, the charge goes on, and I find its state when I come back.
- **The driver sees the availability change.** As a driver choosing a motorcycle, I want one that somebody else has just rented to leave my list, and one that was returned to come back, so that I do not choose what I cannot have.
- **The administrator sees a new notification.** As an administrator with the notifications open, I want a new one to appear by itself, so that I do not have to keep reloading the page.

## Decision drivers

In order:

1. Nobody is charged twice, and nobody but the provider can mark a rental as paid.
2. A failure of the provider, or of the way the screens are told, changes no answer of today.
3. It runs on one machine at no cost.
4. The fewest new parts.
5. It works with more than one instance of the API (more than one copy of it running).
6. What is learned from it.

## From the simple to the complex

Each step solves part of the problem, and what still fails is the reason for the next one.

### The payment

| Step | What it is, and what it solves | What still fails, and so asks for the next |
|---|---|---|
| 0. As today | The return says the amount | Nothing settles it |
| 1. The API calls the provider inside the return | The charge is asked for | The driver waits for the provider; and with it down, either the return fails or the motorcycle is returned with no charge. The same shape of failure was reproduced with the message broker before the outbox ([run](../milestone-1/056-outbox/evidence/before-no-broker.txt)) |
| 2. The charge is stored with the return, and the worker asks | The answer does not depend on the provider, and no charge is lost. The worker asks **at least once**: it repeats until it hears the answer, so the same request may arrive twice | The provider accepts and the answer is lost: asked again, two charges |
| 3. The charge has an identity, the rental | The request is **idempotent**: sending it again has the same effect as sending it once, so a repeat is the same charge | The platform does not learn when it is paid |
| 4. **Polling**: asking again and again at an interval. The platform asks the provider from time to time | It learns. No address to open and no signature | A call for each unpaid charge at each interval, and a delay of up to one. **With one simulated provider this would be enough.** The next step is taken because the story asks for it and because it is what is to be learned |
| 5. A **webhook**: the provider calls an address of the platform to tell it that something happened | No delay and no useless call | The address is open: anyone can say "paid" |
| 6. An **HMAC signature**: a code computed from the message with a secret that only the two sides have, and that the receiver computes again to compare | Only who has the secret can say it | A copy of a good event can be sent again, which is called a replay |
| 7. The time of sending is inside the signature, with a **tolerance**: how far that time may be from the clock of the receiver | An old copy is refused | Inside the tolerance a copy passes, and an honest sender also repeats |
| 8. The id of the event is recorded, and "paid" is final | A repeat changes nothing | An event that never arrives |
| 9. The platform asks for the same charge again | The provider sends its event again | A provider that never answers: a person has to look (PA-104) |

### The screens

| Step | What it is, and what it solves | What still fails, and so asks for the next |
|---|---|---|
| 0. Reload | The screen shows what was true when it was opened | The person has to think of it |
| 1. The screen reads again every few seconds (polling) | All three stories, with nothing new to run and any number of instances | Every open screen asks all the time. At one read each 5 s a screen spends 12 of the 100 requests a minute of its address, so nine behind one address pass the limit (counted, not measured) |
| 2. **Server-sent events**: one request whose answer stays open, and the server writes each news into it | The server speaks when there is something to say | Groups by role and by person, and reconnection with a new token (the proof of who signed in, [ADR 0003](0003-identity-provider.md)), are for us to write |
| 3. A plain **WebSocket**: a connection that stays open and carries messages both ways | Both directions, which no story needs | The same as 2, and also the format of the messages and the check that the other side is alive |
| 4. **SignalR**: the library of ASP.NET Core for live messages. A **hub** is the class of it that clients connect to | Groups, connection by person and a client that reconnects come with it | It knows only the connections of its own process |
| 5. The change is stored with the fact, and every instance reads the new changes each second | A change made in any process reaches every connection. SignalR has its own answer for this, the **backplane**: a service between the instances that passes each message to all of them | Up to a second of delay, and a message is lost while a screen is disconnected |
| 6. Each connection starts by reading the state | A lost message costs a delay and never a wrong screen | – |

**No measurement asks for more than step 1.** It is taken further by the wish of the story, by the pages written for it (#69, #70) and as study (PA-105). Step 5 is not only for the cloud: the notification is stored by the worker, another process than the API that holds the connections, so it is needed with one instance too.

## Options considered

For the screens:

1. Polling
2. Server-sent events
3. Plain WebSocket
4. SignalR

For the platform to learn of a payment:

1. Call the provider inside the return (step 1 of the payment)
2. Ask the provider from time to time (step 4)
3. The provider tells, by a webhook (step 5 on)

## Decision

The platform asks for a charge that can be repeated, believes a signed event, and tells the screens over **SignalR, on WebSocket only**. The three parts follow. Every time, limit and interval below is a choice and a setting; none was measured.

### The contract of the charge and of the event (D208)

**The charge request**, from the worker to the simulator:

```
PUT /charges/{rentalId}
Authorization: Bearer <secret of the charge>
{ "amountInCents": 21000, "currency": "BRL" }
```

| Choice | Chosen | Left, and why |
|---|---|---|
| What identifies a charge | The id of the rental: a rental is returned once, so it has one charge | A new id for each attempt: a lost answer becomes two charges. A key that expires, as in [ADR 0009](0009-idempotency-key.md): a provider down for longer than its life would charge twice |
| How it is sent | `PUT` at the address of the charge: a repeat is the same request ([RFC 9110](https://www.rfc-editor.org/rfc/rfc9110.html)) | `POST` with an `Idempotency-Key`, as Stripe has: one more value to keep, and Stripe [may remove a key](https://docs.stripe.com/api/idempotent_requests) after 24 hours, when a repeat is a new request. A real provider that asks for it is served in the adapter, behind the interface of the application |
| Amount | Whole cents, taken from `FinalAmount` | A decimal: each language reads it its own way, and the amount is compared later |
| Who may ask | A secret in the header, another than the one of the events | One secret for both: whoever reads one direction speaks for the other |

| The provider answers | It means | The platform |
|---|---|---|
| 201 | The charge was created | Records that it was accepted |
| 200 | It already exists with the same amount. If it was already confirmed and the event is not on its way, the provider sends the event again, with the same id | The same |
| 422 | It refuses this charge for good | State `Refused`; does not ask again |
| Anything else, no answer, or more than 10 s | It passes, or it is a mistake of ours (a wrong secret, another amount for the same rental: 409) | Asks again, with a wait that doubles from 5 s to 5 minutes, with no end; the attempts and the last error are stored. A 4xx is an Error in the log, the rest a Warning |

Only 422 ends the attempts, so a wrong setting that is corrected needs no hand work on the data. The body of every answer says `"simulated": true`.

**Recommended to #320, not closed here:** one row for each payment, made in the commit of the return, unique by rental, with its own line in the worker, and not a new type in the table of the outbox, where a provider that is down would hold the events of the motorcycles ([ADR 0008](0008-transactional-outbox.md)). Charges need no order, so one that fails does not hold another. The worker claims a row by moving its next attempt forward, commits, and only then calls: no transaction is open during the call.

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
| Signature | HMAC-SHA256 of `id.timestamp.body`, over the bytes received, [compared in constant time](https://learn.microsoft.com/dotnet/api/system.security.cryptography.cryptographicoperations.fixedtimeequals), in the form of [Standard Webhooks](https://raw.githubusercontent.com/standard-webhooks/standard-webhooks/main/spec/standard-webhooks.md), a public description of how to sign these calls | A header of our own: the same work with no document to read. HTTP Message Signatures ([RFC 9421](https://www.rfc-editor.org/rfc/rfc9421.html)): each application has to say which parts are signed, more than one shared secret asks for. A pair of keys: useful when the receiver must not be able to sign; here both programs are ours. The secret sent in a header: does not protect the body or the time |
| Id of the event | One for each event, the same in every attempt: it is the idempotency key of the platform. It has no full stop, which separates the signed parts | – |
| Time | **Of the attempt, signed again each time**, as [Stripe does](https://docs.stripe.com/webhooks). The time of the fact is in the body | The time of the fact: an event would be refused for ever after the platform is down for longer than the tolerance |
| Tolerance | 5 minutes, before and after the clock of the API: a choice, the same as the [default of the libraries of Stripe](https://docs.stripe.com/webhooks). Standard Webhooks asks for a tolerance and gives no number | Shorter: refuses good events when clocks differ. Longer: a copy is worth more time |
| Changing the secret | The header can carry more than one signature; one secret is configured | Two active secrets: nobody asks for it yet |

**What the platform answers.** One rule: **2xx when the sender is who it says and sending again would change nothing; an error in every other case.** The shapes are the ones of [ADR 0007](0007-error-shape-and-status-codes.md).

| The event | Answer | Stored |
|---|---|---|
| Good, of a rental that waits | 204 | `Paid`, the id of the event, the time |
| Good, of a charge that was `Refused` | 204 | `Paid`, the id of the event, the time |
| The same again, in sequence or at the same moment | 204 to both | Nothing more |
| Another event, of a rental already paid | 204 | Nothing |
| Good signature, and no payment for that rental | 204 | Nothing; a Warning in the log. It is not a race: the payment is stored before its charge is asked for |
| Good signature, another amount than the one due | 204 | Nothing; the rental still waits; an Error in the log |
| Good signature, kind not known | 204 | Nothing |
| Signature wrong or missing; time missing or outside the tolerance | 400, "The event was refused: its signature or its time is not valid" | Nothing; the log says which |
| Good signature, body that cannot be read | 204 | Nothing; an Error in the log |
| Body over the limit; too many requests | 413; 429 with `Retry-After`, as today | Nothing |
| The platform could not do the work | 500 | Nothing |

Why these: 204 and not 404 for an unknown rental, because the sender repeats on any error; 400 and not 401, because the 401 of this API tells a person to sign in; one sentence for signature and time, so that a stranger does not learn which was wrong.

**How the sender repeats.** Each attempt waits 10 s for the answer. Anything but a 2xx is repeated after 5, 10, 20, 40, 80, 160 and 320 s: 8 attempts in about 12 minutes; it waits longer when `Retry-After` says so. Then it stops and writes it in its log. In the cloud the first attempt would time out against an API that had scaled to zero (27 s for the first request after it, seen in #16, [cloud guide](../guide/cloud.md)) and a later one would be served. [Standard Webhooks](https://raw.githubusercontent.com/standard-webhooks/standard-webhooks/main/spec/standard-webhooks.md) recommends 15 to 30 s of wait and retries over several days; ours are shorter because the hourly request (D209, below) brings the event back. Senders that repeat and may deliver twice are [Stripe](https://docs.stripe.com/webhooks) and [Adyen](https://docs.adyen.com/development-resources/webhooks/handle-webhook-events/); GitHub [does not repeat by itself](https://docs.github.com/en/webhooks/using-webhooks/handling-failed-webhook-deliveries).

**What the simulator offers for tests** (threat TM-50 of the [threat model](../threat-model.md)). Its controls are not part of the contract. They ask for a third secret, are served by an address apart, and the simulator is not in the network of the client agent (`client_agent_sandbox` of the Compose file). Never chosen by the amount or by the rental, because a driver chooses both with a date. The three secrets are random, made by `init-env.sh`, and none is versioned. The one of the events has the form of Standard Webhooks: 24 to 64 random bytes in base64, after the prefix `whsec_`.

### The states, and when no confirmation arrives (D209)

| State | Shown as | How it is reached | How it is left |
|---|---|---|---|
| `Waiting` | "waiting for payment" | The return, in the same commit | A good event; a 422 |
| `Paid` | "payment confirmed" | A good event, from `Waiting` or from `Refused` | Never |
| `Refused` | "payment refused" | The provider answered 422 | Only a good event |

- It is a state of the payment and not of the rental: the rental is `Completed` and the motorcycle is free whatever happens to the payment. A rental that is active, or returned before #320, has no payment, and the answer says so with an empty field.
- That the charge was accepted is a time in the row and not a state: the driver can do nothing with it, the operator can.
- **No confirmation:** the rental stays `Waiting`, with no end, and time alone never turns it into paid or refused. One hour after the charge was accepted, and each hour after that, the worker sends the same charge request. The provider answers 200 and sends its event again when there is one. So there is **one way to `Paid`**, the signed event; an answer of the provider never marks it, which is what FR-28 of the [requirements](../requirements-specification.md) asks.
- **Refused for good:** nothing is asked again and the driver sees it. A new charge is out of scope, as are refunds and partial payments.
- The screen decides after how long it says that the confirmation is late (#70).

Left: giving up after some days and calling it refused (a payment that was made would be told as refused); marking as paid by the answer of the charge (a second way in, with no signature); a page for the administrator to mark it by hand (no issue asks for it).

### The live channel, and more than one instance (D210)

| Compared | Polling | Server-sent events | Plain WebSocket | SignalR |
|---|---|---|---|---|
| Meets the three stories | Yes, with a delay | Yes | Yes | Yes |
| What we write | A timer | Groups, reconnection with the token, keep-alive | The same and the format of the messages | A hub for each role |
| Token | The header of today | In the address: [`EventSource`](https://html.spec.whatwg.org/multipage/server-sent-events.html), the object of the browser for server-sent events, sends no header of ours | In the address: the [constructor of the browser](https://websockets.spec.whatwg.org/) takes no header | In the address, [put there by its client](https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0) |
| More than one instance | Nothing to do | Needs step 5 | Needs step 5 | Needs step 5, a backplane or a product |
| New package | None | None: [in ASP.NET Core 10](https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-10.0) | None | None in the API, [one in the front end](https://learn.microsoft.com/en-us/aspnet/core/signalr/javascript-client?view=aspnetcore-10.0) |

**Chosen: SignalR, over WebSocket only.**

- **Two addresses, one for each role**, with the policies that exist (`Policies.Driver`, `Policies.Administrator`). So asking for the events of another role is a request to another address and is answered 403; no token is 401. A client has no method to call: it cannot name a group.
- **What is sent** is small and has no personal data. The screen reads what it needs by the API, with the rules of access of the API.

| Message | To | Carries |
|---|---|---|
| `paymentChanged` | The driver of the rental alone | Id of the rental, state |
| `availabilityChanged` | Every driver connected | Id of the motorcycle, available or not. Never who rented it |
| `notificationAdded` | Every administrator connected | Id of the notification |

- **The state is never only in the channel.** Each time a connection opens, the screen reads the current state after it is open, and not before: the other order can miss a change. Without the channel the platform works as today.
- **The connection ends when its token ends** (`CloseOnAuthenticationExpiration`, [off by default](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0)): every five minutes locally. A role that was taken away lasts as long as in the API (PA-87).
- **The client tries again with no end**, also when the first opening fails or the server closed the connection, with a wait that grows to 30 s and a new token each time. The automatic reconnection of SignalR [gives up after four tries and does not cover the first opening](https://learn.microsoft.com/en-us/aspnet/core/signalr/javascript-client?view=aspnetcore-10.0), so the policy is ours.
- **The token goes in the address**, because [a browser cannot put a header on a WebSocket](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0). The API accepts it there only at the two addresses, and it is never logged. ASP.NET Core [writes the whole address at the level Information](https://learn.microsoft.com/en-us/aspnet/core/signalr/security?view=aspnetcore-10.0): `appsettings.json` keeps `Microsoft` at Warning, and `appsettings.Development.json` does not, so there the token would reach the log file (read in the settings, not run). #69 turns that entry off in every environment, and tests it.
- **The `Origin` is checked**, the header where the browser says which site is asking: [CORS does not cover a WebSocket](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/websockets?view=aspnetcore-10.0). Only the pages of the platform and the origins of `Cors:AllowedOrigins` open one, and an empty list lets no other in: #69 tests it, because the option of ASP.NET Core for WebSockets lets every origin in by default. It can be faked outside a browser, so it adds to the token and does not replace it.
- **WebSocket only**, with no negotiation (the first request by which client and server agree on how to connect): any instance can take the connection, [with no affinity](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0) (the need to send a client always to the same instance). The price: a network that blocks WebSocket has no live updates, and the screen shows the state when it is opened.

**Between processes: a table of changes, read every second.** Whoever stores the fact, API or worker, stores a row in the same commit: the kind, the ids of the message and, for a payment, whose it is. Each instance of the API reads the new rows and tells its own connections.

**This is an exception to D91** ([milestones](../milestones.md)), which the owner confirmed: the API scales to zero and holds no work in the background ([ADR 0008](0008-transactional-outbox.md), [ADR 0009](0009-idempotency-key.md)). It fits here because a live connection exists only in the process of the API; the reading runs only while somebody is connected; if the API sleeps nothing is lost, because a screen reads the state when it connects; and no request waits for what it does. Where the worker originates the news, every option asks for something in the API that listens (the table, `LISTEN`, Redis, RabbitMQ), except polling and Azure SignalR Service. Choosing the channel accepts the exception too (PA-105).

| Option | Good | Bad |
|---|---|---|
| Each instance reads a table of changes every second (chosen) | Nothing new to run or pay; nothing is told before its commit; a change waits in the table while an instance cannot read; no request waits for another because of a notice | Up to a second of delay; a query a second for each instance with somebody connected; a table to keep small |
| `LISTEN` and `NOTIFY`, the messages of PostgreSQL between its sessions | No delay to speak of; [delivered only if the transaction commits](https://www.postgresql.org/docs/16/sql-notify.html) | **Commits that notified wait for each other** (seen in the [source code](https://raw.githubusercontent.com/postgres/postgres/REL_16_STABLE/src/backend/commands/async.c), not in the manual; the cost is not known), so, by inference, rentals of different motorcycles would queue. [A full queue makes the commit fail](https://www.postgresql.org/docs/16/sql-notify.html): extreme (8 GB), but then a notice refuses a rental. [Only who is listening is told](https://www.postgresql.org/docs/16/sql-listen.html), and a broken connection that waits is found by the [`Keepalive` of Npgsql](https://www.npgsql.org/doc/keepalive.html), off by default |
| Redis as backplane | [A documented way of SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0), the one that page recommends for an app on its own infrastructure (read 2026-12-30) | A service that the owner deferred (D184); 11.68 dollars a month published ([ADR 0002](0002-azure-services-and-cost.md)); and the worker has to reach it too |
| Azure SignalR Service | The connections leave the API, and it is [what Microsoft recommends for SignalR apps hosted on Azure](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0) (read 2026-12-30) | Azure SignalR Service runs in the cloud, and everything here runs locally: the [local emulator](https://learn.microsoft.com/azure/azure-signalr/signalr-howto-emulator) of Microsoft (read 2026-12-30) serves only serverless apps, and here the hubs are in the API; its free tier has [20 connections](https://azure.microsoft.com/en-us/pricing/details/signalr-service/) (read 2026-12-30); and it [cannot skip the negotiation](https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0) (read 2026-12-30), so the client would change too |
| RabbitMQ to every instance | It is in the local stack | The API would hold a connection to the broker, which [ADR 0008](0008-transactional-outbox.md) took away; there is no broker published |
| Sending a person always to the same instance | Nothing new to run | Solves nothing alone: the change is made in another process |

**Why the table:** a second of delay costs nothing that a story asks for, and a notice may never delay or refuse a rental or a return. The row stored with its fact is the idea of the outbox; the outbox, though, is read by the worker, because of D91. `LISTEN` and `NOTIFY` is worth another look if a delay under a second is ever needed.

How it is read, for #69:

- Rows can be committed out of the order of their numbers. So each round reads by time, by the clock of the database, from one minute before the last round that worked, and skips the ids already told. The first round of an instance, and the first after nobody was connected, start one minute before now: a screen that connected has already read the state. A hint told twice is harmless.
- It reads only while somebody is connected. A round has a time limit of 5 s, and one that fails is a Warning and the next one tries again.
- The instances that read remove the rows older than an hour, in a command apart from the reading; two of them removing the same rows is harmless.
- An accepted limit: with nobody connected nobody cleans. The table grows by one row for each change, and the next round removes the old ones.
- The row of a rental may not add a trip to the database to its creation (`RentalCreationTripsTests`): it goes in the same command as the rental, for example by a trigger. If it cannot, #69 stops and says so; the list of the test is not changed for it.
- The reading does not wait for a slow screen: by the [source of SignalR](https://raw.githubusercontent.com/dotnet/aspnetcore/release/10.0/src/SignalR/server/Core/src/DefaultHubLifetimeManager.cs), a send to all waits for every connection, and by inference up to about 10 s, the [time limit of one send](https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0).
- The entry of a live connection in the log is written when it closes, minutes later, and its opening counts in the limit of requests of its address.

### Consequences

- Good: the return answers as today with the provider down; one way to paid; no new service but the simulator; the platform works without the channel.
- Bad: a charge can wait for ever, and nobody is told (PA-104).
- Bad: the state on the screen can be late.
- Bad: three secrets more.
- Bad: both sides have the secret of the events, so an event proves to the platform who sent it and proves nothing to a third person.
- Bad: more is built than anything measured asks for (PA-105).
- Bad: the API does work in the background while somebody is connected, an exception to D91 (PA-105).
- What it costs. Locally: no money; one container; one query a second for each instance with somebody connected. In the cloud nothing is created now:
  - A replica of the API on Azure Container Apps that is up is [charged at the active rate](https://learn.microsoft.com/en-us/azure/container-apps/billing) (read 2026-12-30). The lower idle rate asks for a [minimum of replicas above zero](https://learn.microsoft.com/en-us/azure/container-apps/billing) (read 2026-12-30), and `infra/api.json` has a minimum of 0. Up for 30 days: about 14.04 dollars, by arithmetic and not from a bill, with 0.25 vCPU and 0.5 GiB, the whole free amount available and the [Azure Container Apps price list](https://prices.azure.com/api/retail/prices?$filter=serviceName%20eq%20%27Azure%20Container%20Apps%27%20and%20armRegionName%20eq%20%27northcentralus%27%20and%20skuName%20eq%20%27Standard%27) (read 2026-12-30).
  - Azure SignalR Service: the free tier takes [20 connections and 20,000 messages a day](https://azure.microsoft.com/en-us/pricing/details/signalr-service/) (read 2026-12-30); the standard one is [1.61 dollars a day for each unit](https://prices.azure.com/api/retail/prices?$filter=serviceName%20eq%20%27SignalR%27%20and%20armRegionName%20eq%20%27northcentralus%27) (price list, read 2026-12-30), 48.30 for 30 days. Not found: whether the [connections of the servers](https://learn.microsoft.com/en-us/azure/azure-signalr/signalr-concept-messages-and-connections) of Azure SignalR Service (read 2026-12-30) count in the 20.
  - Not found: whether an open connection keeps Azure Container Apps from [scaling to zero](https://learn.microsoft.com/en-us/azure/container-apps/scale-app) (read 2026-12-30), and how long the [Azure Container Apps ingress](https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview) lets it live (read 2026-12-30).
  - A charge is asked for only where a worker runs, which is nowhere in the cloud until #23.

### The failures

"Client" is who made the request of that row. The issue of each row turns it into a test.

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
| F19 | The same | The provider never confirms | Driver: "waiting for payment", with no end | `Waiting`; asked again each hour; one charge (PA-104) | #320 |
| F20 | The same | Many events from the one address of the provider pass the 100 a minute | 429 with `Retry-After`; it waits and sends again | Nothing in the refused ones | #67, #68 |
| F21 | Live channel | No token, a token that ended, or the address of another role | 401, 401, 403; the connection does not open. Nor does it from a page of another `Origin` | Nothing | #69 |
| F22 | The same | The identity provider is down and the API has no keys | 500 in 10 s at most, as any request with a token | Nothing | #69 |
| F23 | The same | The connection drops, or its token ends | The screen says that it is reconnecting, comes back with a new token and reads the state, which has what it missed | Nothing: a connection stores nothing | #69, #70 |
| F24 | The same | It does not open: the API is down, or a network blocks WebSocket | The screen shows the state of when it was opened, says that live updates stopped, and keeps trying | Nothing | #70 |
| F25 | The same | A client reads slowly or stops reading | It loses its connection after about 10 s and reads the state when it is back; the others get their messages, and the next round does not wait for it | Nothing | #69 |
| F26 | Table of changes | The commit is undone; or it is done and the process dies | Undone: the refusal or the 500 of today, and no message. Done: each instance finds the row and tells its screens | Neither the fact nor the row; or both | #69 |
| F27 | The same | A round fails, or takes more than 5 s, because the database is slow or down | Screens get no message; the next round that works starts from the last one that did (a minute before now, if nobody stayed connected). No request changes its answer because of a round | Nothing lost: the rows are kept for an hour at least | #69 |
| F28 | More than one instance | The change is made in one, or in the worker, and the person is connected to another; an instance stops | Every instance reads the row. The connections of the one that stopped open in another and read the state | – | #69 |
| F29 | Table of changes | A row is committed after another that began later | Told in the next round, by the minute read again. If its commit took longer than that minute, the screen learns at its next connection | The row | #69 |

### What was left out

A real provider, refunds, partial payments, a second charge, a second kind of event, two active secrets, messages kept for who was away, and notices outside the open page.

## Pros and cons of the options

### The screens

#### Polling

- Good: nothing new to run, no token in an address, any number of instances.
- Bad: every open screen asks all the time, and spends the limit of requests of its address; the news is as late as the interval.

#### Server-sent events

- Good: the server speaks when there is something to say; no new package.
- Bad: the token goes in the address; groups, reconnection and the reading between processes are ours to write.

#### Plain WebSocket

- Good: both directions, with no library.
- Bad: no story needs both; all of server-sent events is ours, and the format of the messages too.

#### SignalR

- Good: groups, connection by person and a client that reconnects.
- Bad: one more package in the front end; the reconnection for ever is still ours; alone, it knows only its own process.

### To learn of a payment

#### Call the provider inside the return

- Good: nothing in the background.
- Bad: the return depends on the provider.

#### Ask the provider from time to time

- Good: no address open, no signature.
- Bad: calls that find nothing, and a delay.

#### The provider tells, by a webhook

- Good: no delay and no useless call; it is what the story asks.
- Bad: an open address, which needs the signature, the tolerance and the record of ids.

## Questions for the migration (Milestone 5)

- Does an open page keep the API awake, and what does that cost?
- Does the limit of 240 s for a request in the [Azure Container Apps ingress](https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview) (read 2026-12-30) also cut a WebSocket? The client would survive it by opening again.
- Is Azure SignalR Service worth its change of the client, against the reading of the table of changes in the API? The [page of Microsoft](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0) recommends the service (read 2026-12-30).
- The HTTPS address of the webhook, and the time of the first attempt against a cold start.
- Where the three secrets live.

## Sources

Researched on 2026-12-29; the links were opened again on 2026-12-30.

- Webhooks: [Standard Webhooks](https://raw.githubusercontent.com/standard-webhooks/standard-webhooks/main/spec/standard-webhooks.md); [Stripe, webhooks](https://docs.stripe.com/webhooks) and [idempotent requests](https://docs.stripe.com/api/idempotent_requests); [Adyen, handle events](https://docs.adyen.com/development-resources/webhooks/handle-webhook-events/) and [retries](https://docs.adyen.com/development-resources/webhooks/troubleshoot); [GitHub, failed deliveries](https://docs.github.com/en/webhooks/using-webhooks/handling-failed-webhook-deliveries).
- Standards: [RFC 9110](https://www.rfc-editor.org/rfc/rfc9110.html) (HTTP), [RFC 9421](https://www.rfc-editor.org/rfc/rfc9421.html) (signatures), [server-sent events](https://html.spec.whatwg.org/multipage/server-sent-events.html), [WebSockets](https://websockets.spec.whatwg.org/).
- .NET: [constant-time comparison](https://learn.microsoft.com/dotnet/api/system.security.cryptography.cryptographicoperations.fixedtimeequals); [new in ASP.NET Core 10](https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-10.0); SignalR: [JavaScript client](https://learn.microsoft.com/en-us/aspnet/core/signalr/javascript-client?view=aspnetcore-10.0), [configuration](https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0), [security](https://learn.microsoft.com/en-us/aspnet/core/signalr/security?view=aspnetcore-10.0), [authentication](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0), [scale](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0), [source](https://raw.githubusercontent.com/dotnet/aspnetcore/release/10.0/src/SignalR/server/Core/src/DefaultHubLifetimeManager.cs); [WebSockets in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/websockets?view=aspnetcore-10.0).
- PostgreSQL and Npgsql: [`NOTIFY`](https://www.postgresql.org/docs/16/sql-notify.html), [`LISTEN`](https://www.postgresql.org/docs/16/sql-listen.html), [source of the notifications](https://raw.githubusercontent.com/postgres/postgres/REL_16_STABLE/src/backend/commands/async.c), [`Keepalive`](https://www.npgsql.org/doc/keepalive.html).
- Azure, read on 2026-12-30: [Azure Container Apps billing](https://learn.microsoft.com/en-us/azure/container-apps/billing), [Azure Container Apps scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app), [Azure Container Apps ingress](https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview); [Azure SignalR Service pricing](https://azure.microsoft.com/en-us/pricing/details/signalr-service/) and [messages and connections](https://learn.microsoft.com/en-us/azure/azure-signalr/signalr-concept-messages-and-connections), [local emulator](https://learn.microsoft.com/azure/azure-signalr/signalr-howto-emulator); the public price lists of [Azure Container Apps](https://prices.azure.com/api/retail/prices?$filter=serviceName%20eq%20%27Azure%20Container%20Apps%27%20and%20armRegionName%20eq%20%27northcentralus%27%20and%20skuName%20eq%20%27Standard%27) and [Azure SignalR Service](https://prices.azure.com/api/retail/prices?$filter=serviceName%20eq%20%27SignalR%27%20and%20armRegionName%20eq%20%27northcentralus%27).

## Changed on 2026-12-30: the screens ask first, then are told, and go on asking

The text above is left as it was accepted. The decision stands: the channel is SignalR over WebSocket. What the owner decided on 2026-12-30 changes the order of the work and what is left when a notice is lost (PA-105 in the [progress page](../milestone-2/roadmap-andamento.md), and the notes of #69 and #70).

**Two steps, both in #70, each one measured.**

1. The screen asks. While it is open, the screen of the payment, the list of motorcycles and the list of notifications read the state again every 5 s, by requests to the API. For the motorcycles and the notifications that is the API of today; the state of a payment can be read only after #320 and #68. This step does not need #69. It is measured.
2. The server tells. The application connects to the channel of #69 and reads the state when a notice arrives and each time a connection opens. The question of step 1 stays as a **reserve**, every 60 s. It is measured in the same way. #69 makes the channel possible to turn off by a setting, so that #70 can measure without it.

Each measurement is the time from the change being stored to the screen showing it (at least 30 changes, median and slowest) and the requests a minute of one open screen, on the local Compose stack. Nothing was measured yet. The 5 s and the 60 s are choices and settings of who wrote the plan, not of the owner, and neither was measured.

**What the reserve changes in the failures.** A lost notice costs one question: the screen learns at the next one, at most 60 s later, once the API and the database answer. This is so for a row committed too late to be read (F29, which said "at its next connection"), a channel that does not open (F24, where the screen showed the state of when it was opened), a client that loses its connection for reading slowly (F25) and a round of reading that fails (F27).

**What it costs.** By count, not measured: at 5 s an open screen spends 12 of the 100 requests a minute of its address, and at 60 s it spends 1.

**The exception to D91 is accepted** by the owner: each instance of the API reads the table of changes in the background, only while somebody is connected.

**A rental never paid (PA-104) is decided:** in Milestone 2 the driver who has one can rent again, with no block.

**A limit of the comparison above.** It looked at server-sent events through `EventSource` alone, which sends no header of ours. A page can also read the answer with `fetch` [as it arrives](https://developer.mozilla.org/en-US/docs/Web/API/Fetch_API/Using_Fetch) and set the headers of the request, and `Authorization` is [not one that a page is forbidden to set](https://developer.mozilla.org/en-US/docs/Glossary/Forbidden_request_header) (both pages of MDN read 2026-12-30). So the token in the address is a cost of `EventSource`, not of server-sent events. It does not change the choice: groups, connection by person and a client that reconnects still come with SignalR and would be ours to write, together with the reading of the stream.
