# What the lock costs, measured locally

LOCAL numbers: API (Release) and PostgreSQL on one machine, no broker, no limit of requests, a new database for each run. NOT the measurement of NFR-16, which is about the published API.

## Trips to the database

Counted by a proxy between the API and PostgreSQL that counts each time the client speaks after the server has spoken. One request, twice, the same numbers.

| Operation | `main` (e113c3a) | With the lock | With the lock and without savepoints (tried, not kept) |
|---|---|---|---|
| Create a rental | 3 | 7 | 5 |
| Change a plate | 3 | 7 | 5 |
| Delete a motorcycle | 2 | 6 | 4 |

The four more are the lock (sent together with the limit of the wait and the start of the transaction), the commit, and two that the object mapper adds to a save inside a transaction: it creates a savepoint and releases it. Nothing here uses the savepoint, because a save that fails ends the transaction. `AutoSavepointsEnabled = false` in `WithLockedAsync` takes the two out; it was left for the owner, since this issue measures and does not tune.

## Server time of the creation of a rental

k6 script of `perf/`, 100 iterations, the two versions in turn:

| Run | Median (ms) | p95 (ms) |
|---|---|---|
| `main`, 1 | 4.8 | 7.1 |
| With the lock, 1 | 7.3 | 8.6 |
| `main`, 2 | 4.8 | 6.6 |
| With the lock, 2 | 6.6 | 8.5 |

About 2 ms more, with the database on the same machine. In the published environment each trip costs the network between the application and the database, so the difference there is four of those trips; it was not measured.

The output of each run:

### base-1

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 100 | 15.4 | 17.0 | 100 | met |
| Sign up a driver | 100 | 5.8 | 7.1 | 100 | met |
| Create a rental | 100 | 7.1 | 8.3 | 100 | met |
| Simulate the return | 100 | 2.8 | 3.8 | 100 | met |
| Return | 100 | 5.3 | 6.5 | 100 | met |

k6 exit 0

### after-1

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 100 | 15.9 | 17.8 | 100 | met |
| Sign up a driver | 100 | 6.1 | 7.3 | 100 | met |
| Create a rental | 100 | 8.6 | 9.7 | 100 | met |
| Simulate the return | 100 | 3.1 | 4.3 | 100 | met |
| Return | 100 | 6.1 | 7.7 | 100 | met |

k6 exit 0

### base-2

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 100 | 15.4 | 17.0 | 100 | met |
| Sign up a driver | 100 | 5.8 | 6.9 | 100 | met |
| Create a rental | 100 | 6.6 | 7.7 | 100 | met |
| Simulate the return | 100 | 2.9 | 3.9 | 100 | met |
| Return | 100 | 5.3 | 6.3 | 100 | met |

k6 exit 0

### after-2

| Endpoint | Samples | p95 server (ms) | p95 client (ms) | Target (ms) | Result |
|---|---|---|---|---|---|
| Register a motorcycle | 100 | 15.4 | 17.2 | 100 | met |
| Sign up a driver | 100 | 6.1 | 7.2 | 100 | met |
| Create a rental | 100 | 8.5 | 9.4 | 100 | met |
| Simulate the return | 100 | 3.3 | 4.3 | 100 | met |
| Return | 100 | 5.3 | 6.3 | 100 | met |

k6 exit 0

