# Result of #337: the event queue test that sometimes never saw the fourth failure

## The cause

The mistake was in the test, and the consumer does what #211 decided. The test published one event, `before`, waited until its **row** was in the database, and shut the database for the worker. The row is read straight from the database, and the worker gets the answer of its commit through the door, a moment later. When the door shut in between:

1. the worker never knew that it had stored `before`, so it kept the event in the queue, as it should;
2. `before` came back at the head of the queue and failed again and again, with waits that double;
3. the three events of the outage were behind it and were never tried, and the test waited for the fourth failure of one of them.

**Evidence**

| What | Shown by |
|---|---|
| The failure on demand, the same expired wait, in both cases: event 1 (`before`) fails 6 times in 60 s and the others 0 | [02-reproduced.txt](evidence/02-reproduced.txt): with the answer lost by the probe (4a), and with no invented error, each answer of the database held for 300 ms ([patch](evidence/02-door-patch.diff), 4b) |
| The interval exists with nothing slowed down: the row was seen before the worker had finished in 16 and in 4 of 500 events, and in 1 of 40 first events of a worker. It lasts about a tenth of a millisecond. Both counts were taken by asking without a pause; asking each 100 ms, as the test does, gave 0 of 500, so they show that the interval exists and not how often the test met it | [03-interval.txt](evidence/03-interval.txt) |
| The wait is as #211 wrote it: `git blame` gives 70523cd, 2026-12-27, so there was no good commit to `git bisect` from | – |

**What is an inference.** The reports of the two failed runs ([01-failed-runs.md](evidence/01-failed-runs.md)) have no count by event, so they do not say that this is what happened in them (PA-145).

## The other hypotheses

All in [04-other-hypotheses.txt](evidence/04-other-hypotheses.txt).

| # | Hypothesis | State | Evidence |
|---|---|---|---|
| 1 | The events took turns | Discarded | The broker gives the same event back first: in 40 cases that passed the four failures are always of the first event, and in the forced run of the cause always of event 1. Forced, it gives 2, 2 and 2 failures |
| 2 | One attempt took very long | Discarded for the run of 2027-01-01, which was `Closed`: there an attempt takes 0.1 s at most. Not verified for the run of 2026-12-30, `Silent`: an attempt took 3.1 s at most in the 20 cases that passed here | Forced with the limit of a command alone, the case passes in 51 s; with the limit of opening a connection too, one attempt does not end in 60 s |
| 3 | The consumer stopped receiving | Not verified for the two runs. In the forced run of the cause there is 1 consumer | Forced, it gives no failure, 3 events ready and 0 consumers |
| 4 | Short of CPU | Not verified as something that makes the failure more frequent | On one processor the case passed 20 of 20, and the interval was not seen more often |

No failure came by itself: 20 cases free, 20 on one processor, and the whole suite once, all green before the correction.

## What was done

- The wait for the row of `before` became a wait for `Probe.Handled(before)`: an attempt of the worker ended well (D281).
- The answer of `before` is always lost, by one line of the test (D282). Who goes back to waiting for the row sees both cases red every time.
- A wait that expires can tell what was seen: `Eventually.TrueAsync` takes a function, and `WorkerOfItsOwn.Tell` gives the attempts of each event in order with their times, the count by event, the queue, the consumers and the warnings of the consumer.
- No production code changed.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| The cause is written with the evidence that proves it, and each other hypothesis is discarded or not verified | Met; its link to the two runs of the pipeline is an inference (PA-145) | The two sections above |
| The failure was produced on demand before the correction, with the same expired wait | Met | [02-reproduced.txt](evidence/02-reproduced.txt) |
| With the correction, the same conditions pass 20 times in a row | Met | [05-twenty-times.txt](evidence/05-twenty-times.txt): 20 of 20 with the answer lost, and 20 of 20 with the door that holds the answers, each time in both cases |
| The test is red in both cases when an event is set aside after three attempts | Met | [06-deliberate-break.txt](evidence/06-deliberate-break.txt): (3, 1) in place of (4, 0) |
| The message tells how many times each event failed and in which order | Met | `ExpiredWaitTests`, and the messages of 02, 04 and 06 |
| If the cause is in the consumer, a test seen red | Does not apply: the cause is in the test | – |
| The other tests of the class were read for the same cause | Met | The next section |
| The risk register has a dated line | Met | RK-37 and section 6 of the [risk analysis](../../risk-analysis.md) |
| The whole suite is green in the pipeline | Checked on the pull request, before the merge | Here: [07-suite.txt](evidence/07-suite.txt) |

No request of a client can show this change: it is proved by the tests.

## The other tests of the class

The same cause needs an effect seen in the database taken for the end of the work, followed by something that the unfinished work changes. None of them has it.

| Test | Found |
|---|---|
| `With_many_events_waiting_one_is_handled_at_a_time` | After the rows it only reads, and the largest number at once cannot fall |
| `An_event_that_cannot_be_read_is_set_aside_...` | The event set aside left the queue before the next was delivered |
| `An_event_whose_answer_was_lost_after_it_was_stored_is_stored_once` | A call is counted at its start, so the third is counted before its row exists |
| `A_worker_stopped_before_an_event_is_finished_loses_nothing` | The door shuts before the event is published, and the end waits for nothing in hand |
| `The_broker_that_drops_while_an_event_is_handled_...` | No door; the event after is stored whether or not the one before was acknowledged |
| `An_event_that_cannot_be_set_aside_stays_in_the_queue` | No door |

## What differs from the plan

- Step 5: the measure of the plan gave zero, because the publisher returns after a warm worker has finished. Two measures were added, which ask without a pause from before the event arrives.
- Hypothesis 2: the change of the plan (the limit of a command) does not give the failure, because each attempt after the first is stopped by the limit of opening a connection. The case was forced a second time with both limits.
- The message also shows an attempt that did not end ("now, not ended"). Without it hypothesis 2, and a held event, would show nothing.
- The plan expected one processor to make the interval wider. It was not seen.

## Not checked

- A broker that accepts and does not answer, while a wait expires: how late the message would come ("Not confirmed" 3 of the plan).
- The characterization was not run: no production code changed.

## What was learned about the practice

Forcing each cause gave in two minutes what forty repetitions did not give: the repetitions were all green with the defect there. And forcing the causes that were not the one was worth it, because each has its own picture, and the next red can be told apart from its message alone.
