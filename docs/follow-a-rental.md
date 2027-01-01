# Follow one rental, or one motorcycle, in the monitoring view

A how-to for who runs the local stack: you have just done an operation and want to see what the platform did with it. The metrics are at the end. Why the traces are as they are: [ADR 0008](adr/0008-transactional-outbox.md) (the trace that goes with an event) and, for what may leave in a trace, [principle 2 of ADR 0005](adr/0005-architecture-principles.md).

You need the stack of `MotorcycleRental/docker-compose.yml` up (`bash init-env.sh` and `docker compose up -d --build --wait`, in `MotorcycleRental/`) and a bash of version 4 or newer (on Windows, the one of Git).

## Steps

1. **Take the id.** It is `data.id` in the answer that created the rental or the motorcycle.

2. **Ask for its traces**, right after the operation, from the root of the repository:

   ```bash
   bash MotorcycleRental/follow.sh <id>
   ```

   The script reads the logs of `api` and `worker`, where the id and the identifier of the trace are in the same line, and prints one block for each trace, in the order of time, with its address. The times are in UTC. This is what it printed for a rental that was created, returned, charged and paid (some lines cut here, and the port written as the one of the Compose file; the whole output, of a disposable copy, is in the [evidence of #350](milestone-2/350-clean-trace-and-charge-trace/evidence/stack.txt)):

   ```text
   Trace 1: http://localhost:18888/traces/detail/7949b730...
     21:15:26.867  api    | Rental created: 3d2ef549-...
   Trace 2: http://localhost:18888/traces/detail/2fbe251a...
     21:15:27.002  api    | Rental returned: 3d2ef549-...
   Trace 3: http://localhost:18888/traces/detail/8d54fe47...
     21:15:30.144  worker | The provider accepted the charge of rental 3d2ef549-...: answered 201
   Trace 4: http://localhost:18888/traces/detail/4ed45cea...
     21:15:32.119  api    | The rental 3d2ef549-... was paid, by the event evt_3d2ef549...
   ```

3. **Sign in to the dashboard** at http://localhost:18888, with the token `TELEMETRY_DASHBOARD_TOKEN` of `MotorcycleRental/.env`.

4. **Open the address** of the trace you want. It shows the request, the commands it ran on the database and the time of each. The trace of a return, on the local stack:

   ![The trace of the return of a rental, in the dashboard: the request and its two commands of the database](milestone-2/043-follow-a-rental/evidence/c2-return-trace.png)

If you have the header `X-Request-ID` of an answer, you need no script: it is the identifier of the trace, at `http://localhost:18888/traces/detail/<X-Request-ID>`.

## What you will find

**A rental is not one trace. It is several**, one for each thing that happened, possibly far apart in time:

| What happened | Trace | How to find it |
|---|---|---|
| The rental was created | The request `POST api/rentals` | `follow.sh <rental id>` |
| It was returned | The request `POST api/rentals/{id}/return` | `follow.sh <rental id>` |
| The worker asked the provider for the charge | `moto-rental-worker: ask for charge`, in a trace of its own, one for each request | `follow.sh <rental id>` |
| The provider confirmed the payment | The request `POST api/webhooks/payments` | `follow.sh <rental id>` |
| Somebody read the rental | One for each read | `follow.sh <rental id>` |

**A charge that was not accepted** is asked for again, and each request is a trace of its own with its line: accepted, refused for good, not accepted in this attempt (no answer and no connection included) or an answer that could not be recorded. The trace has the call to the provider and the commands of the database under `ask for charge`.

**A motorcycle is one trace up to its notification**: the request, the insert, the sending through RabbitMQ and the consumption in the worker, in the same block. Its rentals are not listed with it: `follow.sh` of each rental shows those. An attempt to send that failed is not in the trace: while the broker is out, the trace has the registration and no sending, and the block of `follow.sh` has the warning of each attempt. When the broker got a message and its confirmation was lost, the handling of that delivery is shown apart from the sendings, at the first level of the same trace.

**A confirmation that was refused** (another secret, a wrong clock) is not listed: its line names the event and not the rental. Look with `docker compose logs api | grep "was refused"`. How many charges wait for a confirmation is in `GET /health/charges` (`unconfirmed`).

## Limits

- The logs are of the containers: when `docker compose up` makes them again, what they had is lost, and `follow.sh` no longer finds the operation.
- The dashboard keeps what it received only while it runs. After it stops, the address is there and the trace is not.
- No id of a record is in a trace: only a list of names leaves (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/OnlyAllowedNames.cs`), so the dashboard cannot be searched by id.
- This is the local stack only. Nothing is sent from the published environment, which is off. Before a view is published, who may open it (TM-56 of the [threat model](threat-model.md)) and the `Host` header that enters a trace as `server.address` are to be decided (#308), and an automatic search for personal data in the view is to be made (the owner, 2027-01-01; none is made today).

## Metrics (reference)

In "Metrics" of the dashboard, choose the process. These are the basic ones, with the names the dashboard shows; it lists others, of the same sources, and only what a process has recorded.

| Name | Process | What it answers |
|---|---|---|
| `http.server.request.duration` | API | How many requests are answered, and how long they take |
| `http.server.active_requests` | API | How many requests are being answered now |
| `kestrel.active_connections` | API | How many connections are open to the API |
| `kestrel.queued_connections` | API | How many connections wait to be served |
| `db.client.operation.duration` | API and worker | How long the commands of the database take |
| `db.client.connection.count`, `db.client.connection.max` | API and worker | How much of the pool of connections is in use, and its limit |
| `http.client.request.duration` | API and worker | How long the calls to others take; in the worker, the ones to the payment provider |
| `dotnet.process.cpu.time` | API and worker | How much processor the process has used |
| `dotnet.process.memory.working_set` | API and worker | How much memory it holds |
| `dotnet.thread_pool.queue.length` | API and worker | Whether work waits for a thread |
| `dotnet.exceptions` | API and worker | How many exceptions were thrown, the handled ones included |

No metric tells how late the events and the charges are. That is asked of the API, by an administrator: `GET /health/outbox` and `GET /health/charges`. There is no alert.
