# Do the lists of motorcycles need a cache? Measured before #39

Measured on 2026-12-29 at commit `5451d82`, before any work on [#39](https://github.com/Algorithimo/moto-rental-platform/issues/39). Nothing of the application was changed. After reading it, the owner deferred #39 and had [#312](https://github.com/Algorithimo/moto-rental-platform/issues/312) created for the index and the simpler total (D184, in [milestones.md](../../milestones.md)).

## Answer

- With the amounts of today (about 300 motorcycles) both lists are far inside the 100 ms of NFR-16.
- `GET /api/motorcycles/available` leaves the target as the motorcycles grow: near 10,000 with 10 clients that never pause, near 100,000 with one.
- The time is in two statements of the database, not in the API. At 100,000, an index and a simpler total made them about 13 times faster at one client, with no cache.
- `GET /api/rentals/plans` reads no database and answers in 0.1 to 0.2 ms. A cache in Redis would add a trip.

## Server time, 95th percentile, in ms

`Server-Timing` of the answers, the lowest and the highest of three rounds ([evidence](evidence/01-lists-three-rounds.tsv)). A client asks again as soon as it is answered. 40% of the motorcycles have an active rental.

| List | Motorcycles | 1 client | 10 clients | 50 clients |
|---|---|---|---|---|
| Available | 300 | 2.6 to 14.3 | 13.0 to 28.5 | 71.6 to **116.6** |
| Available | 10,000 | 12.8 to 22.3 | 96.2 to **183.3** | **393 to 1362** |
| Available | 30,000 | 38.5 to 53.8 | **182 to 250** | **861 to 2226** |
| Available | 100,000 | 90.7 to **124.7** | **905 to 1203** | **above 3700**, cut |
| All (administrator) | 300 | 1.3 to 1.9 | 3.8 to 11.1 | 12.3 to 16.2 |
| All (administrator) | 10,000 | 1.9 to 3.0 | 6.7 to 8.9 | 34.8 to 43.3 |
| All (administrator) | 30,000 | 2.9 to 3.6 | 13.1 to 17.4 | 69.5 to **151.8** |
| All (administrator) | 100,000 | 7.1 to 9.0 | 40.3 to 49.6 | **149 to 232** |

Bold: above 100 ms. "Cut": each cell lasted 3 s and waited one more for the answers under way, so at 100,000 motorcycles with 50 clients only 6 to 11 answers counted in a round, all under 4 s, and most requests were interrupted. The real percentile is higher and was not measured. The limit of 100 requests a minute for each address was off. With it on, the 92 to 191 requests a second that 10 clients made at 10,000 motorcycles need 55 to 115 addresses, each at its limit.

## Where the time goes

One client, medians in ms, seen by a relay between the API and the database ([evidence](evidence/02-trips.tsv)). "After" holds the mapping, the serialization and the sending.

| Motorcycles | List | Before | Total of the list | Between | Page | After | Whole request |
|---|---|---|---|---|---|---|---|
| 300 | Available | 2.0 | 0.9 | 0.7 | 0.9 | 1.4 | 6.0 |
| 10,000 | Available | 2.1 | 3.7 | 0.8 | 6.4 | 1.6 | 15.4 |
| 100,000 | Available | 2.0 | 37.9 | 0.9 | 67.2 | 1.8 | 110.9 |
| 100,000 | All | 1.8 | 4.1 | 0.7 | 0.5 | 1.4 | 9.0 |

At 100,000 the two statements are 95% of the request: each reads all the motorcycles, and the page sorts what is left by model and plate, an order with no index.

With 14 ms added to each trip, the distance of the published database, 300 motorcycles took 35 ms of server time and 10,000 took 43 ms, one client ([evidence](evidence/03-trips-14ms.tsv)). With the API held to 0.25 CPU, as published, and 300 motorcycles, the 95th percentile was 66 ms with one client and 94 ms with 10, in one round ([evidence](evidence/04-quarter-cpu.tsv)). The two were not measured together.

## What is simpler than a cache

The two statements of the available list, straight in the database at 100,000 motorcycles, 95th percentile in ms, two rounds ([evidence](evidence/05-simpler-queries.tsv)):

| Variant | 1 client | 10 clients | 50 clients |
|---|---|---|---|
| As today | 96.8 to 105.8 | 902 to 1344 | 4006 to 4100 |
| Index on model and plate | 43.8 to 46.8 | 418 to 478 | 1797 to 1883 |
| The index, and the total as motorcycles minus active rentals | 7.4 to 7.9 | 43 to 45 | 233 to 280 |

The difference gives the same total (60,000 in both), because the database keeps one active rental per motorcycle and a rental always has its motorcycle. Only the database was measured in this variant: the API was not changed. With the index alone, which needs no change of code, the API was measured too (the lines `100000i` of the [rounds](evidence/01-lists-three-rounds.tsv)): 46 to 50 ms with one client and 409 to 587 ms with 10.

## Limits of these numbers

- The machine was in use: its processor was between 39% and 100% busy during the rounds, the measurement included ([evidence](evidence/06-machine-load.txt)). No container of another test was seen. The highest 95th percentile of a cell was up to 5.5 times the lowest (300 motorcycles, one client, 2.6 to 14.3 ms) and 3.5 times with 50 clients (10,000 motorcycles), and round 3 ended slower; the order of size is what holds.
- The API and the database had two processors each, and the load two others, all in Docker on one computer. This says nothing of the published API, which is where NFR-16 is judged.
- Only the first page of 20 was measured, with no rentals being written at the same time.
- With the 64 MB of shared memory that Docker gives a container, which is what the Compose file of the project has, PostgreSQL refused parallel queries at 100,000 motorcycles under load and the API answered 500 (422 answers in the first trial, whose output was not kept). The measurement used 1 GB.

## Run it again

From `measure/`, with the image built by `docker build -t bench39-api MotorcycleRental` at the root:

```bash
bash up.sh
LISTS=available,admin CLIENTS=1,10,50 CELL=3 bash run-lists.sh   # one round; a longer CELL for 50 clients at 100,000
LISTS=plans CLIENTS=1,10,50 CELL=3 SIZES=300 bash run-lists.sh
bash run-trips.sh
SIZES="300 10000" DELAY=14 bash run-trips.sh
docker update --cpus 0.25 bench39-api-300
LISTS=available,plans CLIENTS=1,10 CELL=3 SIZES=300 bash run-lists.sh
docker update --cpus 2 bench39-api-300
bash simpler.sh
bash down.sh
docker rmi bench39-api
```
