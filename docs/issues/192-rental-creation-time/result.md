# Issue #192: result

## Where the time went

Outside the database the creation of a rental costs about 5 ms; there was no repeated read and no N+1. The time is the number of trips to the database: the API is in North Central US and the database in Central US, and the provider publishes a median of 14 ms for each trip between them. The request made 3 trips when #138 measured it and 7 after #188 added the lock of the motorcycle (`evidence/01-where-the-time-goes-main.txt`).

## What was done

- The creation of a rental takes no lock of its own (7 to 3 trips). BR-05 is kept by what already kept it: the insert of a rental takes a key-share lock on the motorcycle through its foreign key, which conflicts with the `FOR UPDATE` of the change of plate and of the delete. The limit of 3 seconds of its waits stays.
- The driver and the motorcycle are read in one command, with their active rentals only (3 to 2 trips).
- `RentalCreationTripsTests` fixes the exact list of trips of one creation of a rental, with and without an idempotency key, and fails when one is added.
- ADR 0011 gained a dated section; the accepted text is untouched.

## The measurement at the published API

Runs of `response-time.yml` on `main`, 2026-12-27 (UTC), 30 samples per endpoint, one virtual user. Server time, 95th percentile, in milliseconds; the whole reports are in `evidence/10` to `12`, and the runs of #138 in its folder.

| Endpoint | Before: 7 trips, after a start from zero | After: 2 trips, minutes after the deploy | After: 2 trips, the same process three minutes later |
|---|---|---|---|
| Register a motorcycle | 94.9 | 95.9 | 46.7 |
| Sign up a driver | 71.5 | 84.9 | 47.2 |
| Create a rental | **174.3** | **85.7** | **42.4** |
| Simulate the return | 39.0 | 34.3 | 18.4 |
| Return | 94.1 | 109.4 | 44.5 |

- The creation of a rental: 100.5 and 114.4 ms in #138 (3 trips), 174.3 ms with the lock of #188 (7 trips), 85.7 ms and 42.4 ms now (2 trips). It met the target in both runs after the change.
- **The target of NFR-16 is met by every endpoint once the process has been up for some minutes** (the third column: the job passed), **and not always in the first minutes after a start**: in the run that followed the deploy the return answered 109.4 ms. No code of the return was changed here; the same was seen in #138 for other endpoints. A quarter of a CPU takes minutes, not one warm-up iteration, to answer at its pace.
- Cold start, apart: 46.4 s in the run before the change (23.8 s in #138).
- Three runs of 30 samples; the numbers are what each run produced.

## Proof

| Criterion | Proof |
|---|---|
| Where the time of the creation of a rental goes is recorded, with numbers from a run | `evidence/01-where-the-time-goes-main.txt`, `02`; the reviewer counted the trips of `main` himself: 7, and 9 with a key |
| Each change has the measurement before and after it; no answer changes | `evidence/03-each-change-local.txt`, `04-k6-local.txt` (local, labelled); at the published API `evidence/10` against `11` and `12`; 25 cases of answers compared with `main` by the reviewer, identical; characterization identical |
| A run of `response-time.yml` on `main` is recorded after the changes | `evidence/11-main-after-deploy.md`, `12-main-after-warm.md` |
| NFR-16 and RK-27 state the result | `docs/requirements-specification.md`, `docs/risk-analysis.md` |

Whole suite, run by the orchestrator: 412 unit and 303 integration pass (baseline 412 and 298). With `FOR NO KEY UPDATE` in place of `FOR UPDATE`, five tests of the race failed. No migration.

## Review

Approved at the first reading. The reviewer walked the interleavings of BR-05, tried to make the limit of the wait leak through a pool of one connection (it did not), and checked the published latency at its source.

## Differences from the plan

- One outcome under a race changed and is declared: a change of plate that arrives after the rental read the motorcycle and before it is stored is now done first, and the rental after it (a valid order); with #188 it waited and was refused. The case where the rental is already stored is still refused.
- The pull request with the changes could not close the issue: the measurement runs on `main` only.

## What was learned

- #188 was merged with its cost measured locally (2 ms) and the question left for later; at the published API it cost 60 ms and more, for about two hours. A local time hid it, the count of trips showed it. The count is now a test, and "Known hurdles" says to measure a change of the data path at the published API before leaving it there.
- The first measurement of #138 blamed nothing; this one could name the cause because it counted before it timed.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-42 (the lock removed from the creation of a rental: to confirm), PA-44 (the first minutes after a start; API and database in two regions; savepoints nothing uses), PA-38 (warm-up and samples in the reading of D20).
