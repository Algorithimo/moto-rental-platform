# Result of #211

The claim of the audit was true, and it is fixed: with the database out for longer than three attempts, a good event went to
a queue that nothing reads. It now stays in the queue and its notification is stored once when the database returns.

## The acceptance criteria

| Criterion | Proof |
|---|---|
| Seen failing before the change | `evidence/01-red.txt`: of four events, (stored, set aside) was (1, 3) with the database refusing and (2, 2) with it silent |
| Stored once after the outage, dead-letter queue empty | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns`, two cases |
| An event that cannot be read is set aside, the ones after it are handled | `An_event_that_cannot_be_read_is_set_aside_after_three_attempts_and_the_next_one_is_stored` |
| Never more than the chosen number (one) | `With_many_events_waiting_one_is_handled_at_a_time`, `The_broker_that_drops_while_an_event_is_handled_does_not_make_two_at_once_and_the_consumer_goes_on` |
| A stopped worker loses nothing | `A_worker_stopped_before_an_event_is_finished_loses_nothing`, two cases |
| The log tells that an event waits | The first test: a warning with the id of the event and "stays in the queue" |
| Smoke test | `evidence/06-smoke-test.txt`, from the pipeline |
| RK-05 and the diagram | [Risk analysis](../../risk-analysis.md) 1.14, [process model](../../process.md) P1 |

## What the tests found

- An event set aside carried the bytes of another message: the client of the broker uses the memory of a delivery again
  after the first `await` of the handler. The plan expected that test green; it was red (`evidence/02-red-of-the-broker-tests.txt`).
- An event that the dead-letter queue did not receive was acknowledged and lost, as the issue suspected.
- A worker that stopped while it handled an event let an exception leave the handler of `Received`, which ends the process.
- The connection to the broker that drops during a handling made two handlings at the same moment, also with a limit of one
  event in the broker. That is what the semaphore is for.

## The numbers

- Suite: 14 unit and 9 integration cases more. All green on the `main` of the start (473 and 404 to 487 and 413) and again
  after #207 entered (475 and 430 to 489 and 439), in `evidence/04-suite.txt`. The new class takes about 65 s,
  most of it real waits of the consumer.
- Characterization: identical to `main` (`evidence/05-characterization.txt`).
- Baseline of the outbox (`evidence/07-outbox-baseline.md`): at 2 and 20 events a second the notification keeps pace with the
  sending, as before (medians of 540 and 539 ms). The burst gave 767 ms against 227 and 246 recorded; run in turns with
  `main` it went from 427 to 659 ms on `main` and from 191 to 520 ms on the branch, so the difference is not of this change.
  The recorded baseline was not replaced.

## What differs from the plan

- The deliberate breaks are in `evidence/03-deliberate-breaks.txt`: the number 02 was taken by the red runs. Test 5 was red by
  itself and has no break. Test 8 was red by exceptions outside its assertions, so it also has a break about the lost event.
- The pattern is in `docs/guide/cloud.md`, where #23 will read it, and how to test the consumer in `docs/guide/testing.md`:
  `CLAUDE.md` was divided into guides after the plan. `CLAUDE.md` has only the new counts.
- The smoke test ran in the pipeline only, and the characterization and the baseline on containers of their own: the
  development containers use the same names and ports, and hold data.
- The warning says why the event stays: a failure that can pass, or a dead-letter queue that did not take it.

## Left open

- A failure that is neither of the event nor passing: PA-56 of [the progress page](../../roadmap-andamento.md).
- After the merge: the API answers at the public URL after the deploy of ad7a956 (run 52230370097, success; the reads and the return in `../207-list-pages/evidence/08-public-url.txt` and `../206-return-date-floor/evidence/07-public-url.txt`). The change is of the worker, which is not published until #23, so it was not checked there.
- What the plan lists under "Left out" stays as it was.
