# The state of the process and the request, simulated

SIMULATED on 2026-12-26, NOT the measurement of NFR-16. The image of the API with a quarter of a CPU and 0.5 GiB, the size of the published one, a proxy that adds 14 ms to each trip to the database (`../measure.mjs mode=relay delay=14`), and k6 of `perf/` as the workflow runs it: 30 iterations, a pause of 3.75 s, one warm-up iteration ("first"). Run 1 starts a fresh process; run 2 goes on with the same one. The processor is not the published one and its limit may be enforced in another way, so compare the versions with each other and not with the target.

## The creation of a rental, server time in ms

| Version | Trips | Run 1, fresh process: median | p95 | Run 2, same process: median | p95 |
|---|---|---|---|---|---|
| Before #188 (5db88b7) | 3 | 60.3 | 147.3 | 55.7 | 66.7 |
| `main` with the lock (55d194f) | 7 | 123.9 | 222.5 | 123.0 | 139.0 |
| Change 1: no lock | 3 | 57.6 | 107.9 | 56.9 | 67.2 |
| Change 2: one read | 2 | 38.4 | 98.1 | 36.5 | 41.0 |

## What it says

- **The request:** the median follows the number of trips, and hardly moves between the two runs. With the lock it is above 100 ms however warm the process is.
- **The state of the process:** it is in the 95th percentile. The same version loses 40 to 80 ms of it from the first run to the second. The version measured by #138 made the three trips of the first row: about 67 ms warm and 147 ms fresh, on the two sides of the target, as the published runs were (85.3, and 100.5 and 114.4).
- Two changes take the request from 123 to 37 ms at the median, and leave the state of the process as it was: a fresh process stays near the target at the 95th percentile (98.1 here), and the sign-up, which this issue does not touch, was above it in every first run (107 to 120 ms).
- 30 samples: one run of each. The differences between versions in the 95th percentile of run 1 are of the size of the noise, except the row with 7 trips.

## Every endpoint

```
k6 exit 99
### before #188, 0.25 CPU, 14 ms, run 1
register_motorcycle  n 30  first 3010.9  median 61.1  p95 110.1  max 144.1
sign_up              n 30  first 719.2  median 59.3  p95 120.3  max 172.2
create_rental        n 30  first 1164.7  median 60.3  p95 147.3  max 198.2
simulate_return      n 30  first 200.0  median 18.1  p95 73.5  max 100.6
return_rental        n 30  first 138.7  median 45.3  p95 116.4  max 127.8
k6 exit 0
### before #188, 0.25 CPU, 14 ms, run 2
register_motorcycle  n 30  first 58.2  median 58.5  p95 67.2  max 100.8
sign_up              n 30  first 49.6  median 49.9  p95 65.6  max 100.3
create_rental        n 30  first 65.9  median 55.7  p95 66.7  max 98.3
simulate_return      n 30  first 18.2  median 17.6  p95 18.3  max 18.4
return_rental        n 30  first 44.5  median 44.3  p95 49.1  max 50.5
k6 exit 99
### main 55d194f, 0.25 CPU, 14 ms, run 1
register_motorcycle  n 30  first 2505.6  median 60.0  p95 114.2  max 122.5
sign_up              n 30  first 705.6  median 58.9  p95 118.0  max 151.7
create_rental        n 30  first 1107.4  median 123.9  p95 222.5  max 239.6
simulate_return      n 30  first 197.6  median 18.4  p95 54.2  max 100.3
return_rental        n 30  first 187.2  median 39.3  p95 117.5  max 133.1
k6 exit 99
### main 55d194f, 0.25 CPU, 14 ms, run 2
register_motorcycle  n 30  first 51.3  median 57.9  p95 67.3  max 90.7
sign_up              n 30  first 51.0  median 50.6  p95 66.2  max 129.5
create_rental        n 30  first 117.6  median 123.0  p95 139.0  max 241.5
simulate_return      n 30  first 18.0  median 17.6  p95 25.5  max 74.6
return_rental        n 30  first 35.6  median 44.3  p95 48.5  max 60.0
k6 exit 99
### change 1 (3 trips), 0.25 CPU, 14 ms, run 1
register_motorcycle  n 30  first 2889.4  median 52.6  p95 78.9  max 91.0
sign_up              n 30  first 734.5  median 52.6  p95 107.0  max 124.6
create_rental        n 30  first 1316.2  median 57.6  p95 107.9  max 125.7
simulate_return      n 30  first 285.7  median 18.2  p95 80.5  max 96.7
return_rental        n 30  first 144.7  median 42.6  p95 97.8  max 107.4
k6 exit 0
### change 1 (3 trips), 0.25 CPU, 14 ms, run 2
register_motorcycle  n 30  first 50.7  median 58.9  p95 61.2  max 62.1
sign_up              n 30  first 50.6  median 50.3  p95 59.0  max 100.4
create_rental        n 30  first 53.8  median 56.9  p95 67.2  max 115.6
simulate_return      n 30  first 18.5  median 17.9  p95 19.5  max 80.7
return_rental        n 30  first 37.2  median 44.5  p95 47.1  max 97.8
k6 exit 99
### change 2 (2 trips), 0.25 CPU, 14 ms, run 1
register_motorcycle  n 30  first 2515.2  median 57.8  p95 72.9  max 81.0
sign_up              n 30  first 718.2  median 55.6  p95 112.9  max 127.5
create_rental        n 30  first 1358.3  median 38.4  p95 98.1  max 100.9
simulate_return      n 30  first 203.3  median 18.6  p95 20.6  max 78.3
return_rental        n 30  first 188.3  median 45.7  p95 100.5  max 100.5
k6 exit 0
### change 2 (2 trips), 0.25 CPU, 14 ms, run 2
register_motorcycle  n 30  first 60.1  median 59.1  p95 61.8  max 98.0
sign_up              n 30  first 66.9  median 50.2  p95 65.9  max 98.4
create_rental        n 30  first 39.6  median 36.5  p95 41.0  max 108.1
simulate_return      n 30  first 18.2  median 17.9  p95 18.8  max 88.7
return_rental        n 30  first 36.3  median 44.5  p95 47.3  max 100.5
```
