# The two failed runs of the pipeline

Excerpts of the test reports (`integration.trx`) of the two runs that failed. The pipeline deletes the reports on 2027-01-13 and 2027-01-15, so what they say is kept here. Times are UTC. Paths of the runner are left out.

## Run 1: 2026-12-30, case `Silent`

- [Run 52844104588](https://github.com/Algorithimo/moto-rental-platform/actions/runs/52844104588), attempt 1, commit 58943ee, pull request #336. Artifact 18278463486.
- 782 tests, 781 passed, 1 failed. Attempt 2, on the same commit, passed.

| Start | Duration | Outcome | Test |
|---|---|---|---|
| 21:32:52.430 | 00:00:07.7632403 | Passed | `The_broker_that_drops_while_an_event_is_handled_does_not_make_two_at_once_and_the_consumer_goes_on` |
| 21:33:00.194 | 00:00:02.5714168 | Passed | `An_event_whose_answer_was_lost_after_it_was_stored_is_stored_once` |
| 21:33:02.767 | 00:00:08.3829168 | Passed | `An_event_that_cannot_be_set_aside_stays_in_the_queue` |
| 21:33:11.150 | 00:00:01.5140321 | Passed | `With_many_events_waiting_one_is_handled_at_a_time` |
| 21:33:12.664 | 00:00:16.6802292 | Passed | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns(outage: Closed)` |
| 21:33:29.345 | 00:01:01.2635688 | Failed | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns(outage: Silent)` |
| 21:34:30.615 | 00:00:01.4159784 | Passed | `A_worker_stopped_before_an_event_is_finished_loses_nothing(whileItWaits: False)` |
| 21:34:32.031 | 00:00:01.3868396 | Passed | `A_worker_stopped_before_an_event_is_finished_loses_nothing(whileItWaits: True)` |
| 21:34:33.421 | 00:00:04.1879628 | Passed | `An_event_that_cannot_be_read_is_set_aside_after_three_attempts_and_the_next_one_is_stored` |

## Run 2: 2027-01-01, case `Closed`

- [Run 53180453112](https://github.com/Algorithimo/moto-rental-platform/actions/runs/53180453112), attempt 1, commit 9ba2343, pull request #348. Artifact 18417448962.
- 891 tests, 890 passed, 1 failed. Attempt 2, on the same commit, passed.

| Start | Duration | Outcome | Test |
|---|---|---|---|
| 18:30:11.175 | 00:00:07.6249816 | Passed | `The_broker_that_drops_while_an_event_is_handled_does_not_make_two_at_once_and_the_consumer_goes_on` |
| 18:30:18.802 | 00:00:02.5324513 | Passed | `An_event_whose_answer_was_lost_after_it_was_stored_is_stored_once` |
| 18:30:21.335 | 00:00:08.5491280 | Passed | `An_event_that_cannot_be_set_aside_stays_in_the_queue` |
| 18:30:29.885 | 00:00:02.1639381 | Passed | `With_many_events_waiting_one_is_handled_at_a_time` |
| 18:30:32.049 | 00:01:01.8442304 | Failed | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns(outage: Closed)` |
| 18:31:33.901 | 00:00:22.6852891 | Passed | `With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns(outage: Silent)` |
| 18:31:56.588 | 00:00:01.5210975 | Passed | `A_worker_stopped_before_an_event_is_finished_loses_nothing(whileItWaits: False)` |
| 18:31:58.109 | 00:00:01.6237162 | Passed | `A_worker_stopped_before_an_event_is_finished_loses_nothing(whileItWaits: True)` |
| 18:31:59.734 | 00:00:04.4334941 | Passed | `An_event_that_cannot_be_read_is_set_aside_after_three_attempts_and_the_next_one_is_stored` |

## The message, the same in both

```
Not true after 60 s: a fourth failure of the first event, or an event set aside
  at Eventually.TrueAsync                       Support/Eventually.cs:line 12
  at EventQueueTests.With_the_database_out_...  EventQueueTests.cs:line 39
```

## What the reports say

- The wait that expired is the one for the fourth failure of the first event of the outage. No assertion about what is stored was reached.
- The failed test took 1.3 s (`Silent`) and 1.8 s (`Closed`) more than the 60 s of the wait, so the start of the worker and the event before the outage took the ordinary time.
- In each run the other case of the same test passed, in 16.7 s (`Closed`) and 22.7 s (`Silent`).

## What the reports do not say

- How many times each event failed, or in which order.
- What the consumer logged: no line with "stays in the queue" is in either report.
- How many events waited in the queue, or if the consumer was still on it.

So the reports alone do not tell the cause of these two failures.
