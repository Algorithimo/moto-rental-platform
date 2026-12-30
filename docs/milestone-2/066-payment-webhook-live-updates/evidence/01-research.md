# Research for ADR 0012, Q1 to Q23 (answers of the researcher; pages read on 2026-12-29, the price lists for North Central US and the Azure parameter pages at the turn to 2026-12-30)

Microsoft Learn, Stripe and the Azure billing, scale and ingress pages were read as full text; the others through a tool that extracts passages, so open the link before copying a quote. "Inference" = concluded by the researcher, no page says it. "Updated" = date shown by the page; none = not shown.

## Answers

Q1 YES. Exact header names; content `msg_id.timestamp.payload`, HMAC-SHA256, base64, prefix `v1,`; "space delimited list" of signatures. https://raw.githubusercontent.com/standard-webhooks/standard-webhooks/main/spec/standard-webhooks.md (version 1.0.0, updated: none)

Q2 PARTLY. Timestamp of the attempt, id the same in every retry: yes. Tolerance: asks for "some allowable tolerance", no number. The 5 minutes come from Stripe (Q4). Body `timestamp` is the time of the fact. Same page.

Q3 YES. RFC 9421, HTTP Message Signatures, Standards Track, February 2024; section 1.4: an application must specify the required covered components. https://www.rfc-editor.org/rfc/rfc9421.html

Q4 YES to all three: default tolerance of five minutes in the libraries; new timestamp and signature at each retry; record ids of processed events. https://docs.stripe.com/webhooks (updated: none; served in Portuguese, quote from the English one)

Q5 PARTLY. Stripe: twice yes, order not guaranteed, repeats up to 3 days in production, a 3xx is a failure (page of Q4). Adyen: twice yes, says to check the timestamp for order, repeats up to 30 days, waits 10 s; says "a successful HTTP status code" with 200 and 202 as examples, does not define the whole 2xx range. https://docs.adyen.com/development-resources/webhooks/handle-webhook-events/ and https://docs.adyen.com/development-resources/webhooks/troubleshoot . GitHub does NOT repeat: "does not automatically redeliver failed webhook deliveries". https://docs.github.com/en/webhooks/using-webhooks/handling-failed-webhook-deliveries . Updated: none on the three.

Q6 PARTLY. `Idempotency-Key` for creating or updating an object, every POST of API v1 accepts it; charges not named. Keys may be removed once at least 24 hours old, and a reused key is then a new request; same key with other parameters is an error. https://docs.stripe.com/api/idempotent_requests (updated: none). Supports not using a key that expires.

Q7 YES to both. PUT idempotent (9.2.2); 401 "MUST send a WWW-Authenticate header field" (15.5.2, 11.6.1). https://www.rfc-editor.org/rfc/rfc9110.html (June 2022)

Q8 YES. `CryptographicOperations.FixedTimeEquals`; returns early only when lengths differ. https://learn.microsoft.com/dotnet/api/system.security.cryptography.cryptographicoperations.fixedtimeequals (updated: none seen; served for .NET 11)

Q9 YES to all. Server in the shared framework, JS client not included: https://learn.microsoft.com/en-us/aspnet/core/tutorials/signalr?view=aspnetcore-10.0 (2026-12-02). `@microsoft/signalr`; reconnection off by default; `withAutomaticReconnect()` tries at 0, 2, 10, 30 s then stops, and does not retry a failed first start: https://learn.microsoft.com/en-us/aspnet/core/signalr/javascript-client?view=aspnetcore-10.0 (2026-12-02)

Q10 YES. `TypedResults.ServerSentEvents`, minimal APIs and controllers. https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-10.0 (updated: none seen)

Q11 NO header (`EventSource` has only `withCredentials`): https://html.spec.whatwg.org/multipage/server-sent-events.html (2026-12-21). 6 connections per browser and domain without HTTP/2; over HTTP/2 negotiated, 100 by default: https://developer.mozilla.org/en-US/docs/Web/API/EventSource (2025-03-13)

Q12 A header is NOT possible; the other two parts YES. Constructor takes `url` and `protocols`: https://websockets.spec.whatwg.org/ (2026-12-21). Client sends the token in the query as `access_token` for WebSocket and SSE: https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0 (2026-09-02). Many servers log the URL, and ASP.NET Core logs it by default, query included, at Information: https://learn.microsoft.com/en-us/aspnet/core/signalr/security?view=aspnetcore-10.0 (2026-09-15). Server reads it in `OnMessageReceived`, limited to the path of the hub: https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0 (2026-12-12)

Q13 YES. Affinity needed with more than one server, except: single process, Azure SignalR Service, or all clients WebSocket only with `SkipNegotiation`. The Redis backplane does not remove the need. https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-10.0 (2026-07-06). `skipNegotiation` cannot be used with Azure SignalR Service (configuration page of Q12).

Q14 Redis YES; official one for PostgreSQL: NONE LISTED (Azure SignalR Service and Redis; non-Microsoft: NCache, Orleans, Rebus, SQL Server). Page of Q13.

Q15 FOUND. Free: 20 concurrent connections and 20,000 messages a day per unit, 1 unit at most. Standard: 1,000 connections per unit, first 1,000,000 messages a day free, up to 100 units, 1.61 USD per unit per day, 1.00 USD per extra million messages. Limits: https://azure.microsoft.com/en-us/pricing/details/signalr-service/ (renders prices dynamically, only "$-" seen). Prices: public price list, North Central US (same in East US): https://prices.azure.com/api/retail/prices?$filter=serviceName eq 'SignalR' and armRegionName eq 'northcentralus' . Arithmetic: 48.30 USD for 30 days. Only messages leaving the service are billed, blocks of 2 KB; each API server opens five connections per hub by default (two hubs = ten): https://learn.microsoft.com/en-us/azure/azure-signalr/signalr-concept-messages-and-connections (2026-02-21). Not found: whether server connections count in the 20 of the free tier.

Q16 YES to all four. Delivered only if and when the transaction commits; undone when aborted; payload "shorter than 8000 bytes" in the default configuration: https://www.postgresql.org/docs/16/sql-notify.html . Only sessions "currently listening" are notified; registrations end with the session: https://www.postgresql.org/docs/16/sql-listen.html . Lost to who does not listen follows from the text; the page does not use the word. Updated: none.

Q17 YES, by the source code; the manual does not say it. `PreCommit_Notify` takes an `AccessExclusiveLock` on one shared object: "Serialize writers by acquiring a special lock that we hold till after commit." https://raw.githubusercontent.com/postgres/postgres/REL_16_STABLE/src/backend/commands/async.c ; same in version 19: https://raw.githubusercontent.com/postgres/postgres/REL_19_STABLE/src/backend/commands/async.c . Manuals of 16 and 19 mention no lock. Inference: only transactions that ran NOTIFY queue, only for the commit step; one waiting there still holds its row locks. No official figure for the cost.

Q18 NOT FOUND. The scale page never mentions WebSocket; concurrency is the requests of the past 15 s divided by 15; from the last replica to 0 after a cool-down of 300 s. https://learn.microsoft.com/en-us/azure/container-apps/scale-app (2026-05-20)

Q19 An idle rate exists, but the API as configured cannot get it: it needs a minimum replica count above zero, and `infra/api.json:129` has `minReplicas: 0`; while a replica is up it is charged at the active rate. It also asks for no HTTP request in progress, under 0.01 vCPU and under 1,000 bytes/s received; the page does not say whether an open WebSocket is a request in progress. Free each month per subscription: 180,000 vCPU-seconds, 360,000 GiB-seconds, 2 million requests. https://learn.microsoft.com/en-us/azure/container-apps/billing (2026-03-25). Prices, North Central US, USD: vCPU-second 0.000024 active, 0.000003 idle; GiB-second 0.000003 in both: https://prices.azure.com/api/retail/prices?$filter=serviceName eq 'Azure Container Apps' and armRegionName eq 'northcentralus' and skuName eq 'Standard' . Arithmetic for `infra/api.json:78-79` (0.25 vCPU, 0.5 GiB) up for 30 days at the active rate, whole free amount available: about 14.04 USD.

Q20 WebSocket accepted: YES. How long it may live: NOT FOUND. The ingress page lists WebSocket support and, separately, "Request time out is 240 seconds", without saying whether it applies to a WebSocket: https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview (2026-12-01). Idle limit only as a setting of premium ingress, 4 minutes by default, 4 to 30: https://learn.microsoft.com/azure/container-apps/ingress-environment-configuration (updated: none seen). SignalR pings every 15 s by default, so an idle limit should not be reached (inference). A limit on total duration would cut every connection at 4 minutes.

Q21 PARTLY. Npgsql `Keepalive` is off by default (0); long idle connections are "especially frequent when waiting for PostgreSQL notifications", and it is offered to find a connection broken by an outage; it does not say outright that the wait never notices without it. https://www.npgsql.org/doc/keepalive.html , https://www.npgsql.org/doc/wait.html , https://www.npgsql.org/doc/connection-string-parameters.html (updated: none). Azure does not end idle connections by default through the server parameter (`idle_session_timeout` 0): https://learn.microsoft.com/azure/postgresql/parameters/parameters-client-connection-defaults-statement-behavior ; no page found about a limit in the network path. Azure drops connections in maintenance and scaling, typically under 60 s: https://learn.microsoft.com/azure/postgresql/troubleshoot/how-to-troubleshoot-common-connection-issues . Built-in PgBouncer: default mode `transaction`, where `LISTEN` is "Never": https://learn.microsoft.com/azure/postgresql/connectivity/concepts-pgbouncer and https://www.pgbouncer.org/features.html ; optional, port 6432, only General Purpose and Memory Optimized; `infra/database.json:50-51` is Burstable, so it does not apply today.

Q22 PARTLY: the others get the message, but the sender may wait. A send to one client over 10 s closes that connection (`TransportSendTimeout`); a client silent for 30 s is considered disconnected (`ClientTimeoutInterval`); up to 64 KB per connection is buffered (configuration page of Q12). By the source, a broadcast starts the write to every connection and then waits for all together: https://raw.githubusercontent.com/dotnet/aspnetcore/release/10.0/src/SignalR/server/Core/src/DefaultHubLifetimeManager.cs . Inference: a loop that awaits each broadcast can be held by one slow client, about 10 s at most.

Q23 YES. `CloseOnAuthenticationExpiration`, false by default; by default a connection outlives its token (configuration and authentication pages of Q12). By the source, checked about once a second: https://raw.githubusercontent.com/dotnet/aspnetcore/release/10.0/src/SignalR/common/Http.Connections/src/Internal/HttpConnectionManager.cs

## Against the plan

1. Q17: line 224 says a bad answer chooses the table of changes; line 385 says write as not known and measure in #69. The fact is known, its cost is not. One rule is needed; the row "its cost for the commits is not known here" changes either way.
2. Q2: the 5 minutes are credited to Stripe or called a choice, not to Standard Webhooks.
3. Q5: GitHub is not an example of a sender that repeats; Stripe and Adyen are.
4. Q19: no idle rate with `minReplicas: 0`; the saving needs a replica always on.
5. Q15: Azure SignalR Service is not a drop-in replacement: it needs negotiation, which D210 turns off, so the client changes too.
6. Q18, Q20: "What it costs" cannot say what an open connection does to scale to zero, nor how long the ingress lets it live. Section 8 keeps both questions.
7. Q22, F25: "others are not held" is true of delivery; #69 has to see that the listening loop does not wait for a slow client.

## Warnings of the pages that the plan does not consider

Live channel
- In Development the token would reach a log file: the framework logs the full URL at Information, `appsettings.Development.json:28` sets `Microsoft` to Information and `Program.cs:33` writes to a file; `appsettings.json:50` has Warning. Read in the settings, not run.
- CORS does not protect WebSocket: validate `Origin` (`WebSocketOptions.AllowedOrigins`); it can be faked and is not authentication. https://learn.microsoft.com/en-us/aspnet/core/fundamentals/websockets?view=aspnetcore-10.0 (2026-08-19)
- The default reconnection gives up after four tries and does not retry a failed first start (F23, F24 need a policy of our own).
- Messages sent while a connection reopens are missed; with a five-minute token that gap comes every five minutes, which supports reading the state on each connection. Renewing the token without reconnecting exists only from .NET 11.
- A sleeping browser tab can close the connection.

LISTEN and NOTIFY (pages of Q16)
- Commit the `LISTEN` first, then read the state; the other way round can miss a change.
- Any role of the database sees the messages, so ids only.
- Equal messages in one transaction arrive once.
- A full queue (8 GB, held back by a listener left inside a long transaction) makes the commit fail: a listener can, in the extreme, break writes; F27 says no request changes its answer.
- The manual suggests a trigger that notifies. Inference: it would also avoid an extra trip in the creation of a rental.

Signed event
- The specification recommends a timeout of 15 to 30 s (plan: 10 s, as Adyen and GitHub) and retries over several days (plan: about 12 minutes, then the hourly request).
- Secret: random, 24 to 64 bytes, base64, prefix `whsec_`; V16 searches for `whsec_`, and `init-env.sh` would make it in that form.
- The id of the event must not contain a full stop.
- Stripe: a tolerance of 0 turns the time check off; the server clock should be synchronised (NTP).

## Still not confirmed
Q18; the life of a WebSocket in Q20; whether server connections count in the free tier of Azure SignalR Service; whether the automatic reconnection of the client starts when the server closes because the token ended (F23 assumes it, #69 has to see it); the time NOTIFY adds to a commit.
