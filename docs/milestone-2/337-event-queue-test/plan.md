# Issue #337: plan

Approach: tdd

BDD is skipped: what changes is a test and its support, and no client of the API perceives it. The label fits.

## What the code says, and the hypothesis that the issue does not list

The test (`EventQueueTests.With_the_database_out_for_longer_than_three_attempts_each_event_is_stored_once_after_it_returns`) publishes one event, `before`, waits until its **row** is in the database, and shuts the door. The row is read straight from the database, while the worker gets the answer of its commit through the door (`Support/DatabaseDoor.cs`). The row can therefore be seen before the worker knows that it stored it.

**Hypothesis 5, the main one.** When the door shuts in that interval:

1. The answer of the commit is dropped (`Closed`) or swallowed (`Silent`). The handling of `before` fails with an error that can pass (`TransientFailures`), so the consumer gives `before` back to the queue, as #211 decided.
2. `before` is at the head of the queue, one event is handled at a time, and the database is out: `before` fails again and again, with waits of 1, 2, 4, 8, 16 and 32 s.
3. The three events of the outage are behind it and are never tried. The test counts the failures of the first of *them*: zero until the 60 s end.

It explains what was seen: both cases fail (2026-12-30 `Silent`, 2027-01-01 `Closed`), rarely, with the same message, and setting up takes the ordinary time. It asks for no change of order by the broker. The platform would be right: an event whose answer was lost is kept, and recognised by its id later. The mistake would be of the test, which takes "the row is there" for "the worker finished".

It is still a hypothesis. The steps below prove or discard it before anything is corrected.

| # | Hypothesis | How it is forced | What the new message shows then | What discards it |
|---|---|---|---|---|
| 1 | The events took turns | Consumer changed on purpose: publish a copy and acknowledge, in place of `BasicNack` | Failures of events 2, 3 and 4 alternating | The order in the message of the forced run of hypothesis 5, and the order recorded in the runs that pass: always the first event |
| 2 | One attempt took very long | `CommandTimeout` of 30 in `WorkerOfItsOwn`, case `Silent` | Few failures, each of tens of seconds | The time of each attempt in the runs that pass; and the failure of 2027-01-01 was `Closed`, where the door ends each connection at once |
| 3 | The consumer stopped receiving | `worker.StopAsync()` after the door shuts | No failures, 0 consumers, events ready | 1 consumer in the message of the forced run of hypothesis 5. For the two runs of the pipeline: not verified |
| 4 | Short of CPU | The case on one processor (`start /affinity 1`) | It is not a cause by itself: it makes the interval of hypothesis 5 wider | The count of step 5 below, with and without the limit |
| 5 | The answer of the event before the outage was lost | Steps 4a and 4b below | Event 1 failed about six times, events 2 to 4 never | A forced run that passes, or that expires with another picture |

A hypothesis that is only not observed is written in `result.md` as "not verified", never as "discarded".

## Practice

TDD from the reproduction of a defect: first a failing run that explains itself, then the failure on demand, then the correction.

- **Forced, not repeated.** The note "Before starting" of the issue is answered so: each cause is forced one at a time. Repeating under load comes second, to measure how often the interval happens by itself.
- **`git bisect` is not used.** The lines of the wait are as #211 wrote them, so there is no good commit to start from. `git blame` of the line goes in `result.md`.

## Design

Only files of `MotorcycleRental/tests/MotorcycleRental.IntegrationTests` change. No production code, unless hypothesis 5 falls.

1. **`Support/HandlerProbe.cs`** keeps each attempt in place of each failed id: event, start, end, and the type of the error or none. `FailuresOf` reads it. New: `Handled(event)`, true when an attempt ended with no error, and `Tell(events)`, the text of the attempts.
2. **`Support/Eventually.cs`** takes one optional parameter, a function that tells what was seen. It is called only when the wait expires, and its text follows the sentence of today. If it throws, the message says "what was seen could not be read" and the type of the error.
3. **`Support/WorkerOfItsOwn.cs`**: `Tell(events)` joins the text of the probe, the events ready, the consumers, and the lines of the consumer from warning up. The part of the broker has its own guard: with the broker out, the attempts are still told. `RecordingLogger` exposes those lines.
4. **`EventQueueTests.cs`**, the outage test only:
   - its three waits give `worker.Tell([before, .. during])`;
   - **the correction:** the wait for the row of `before` becomes a wait for `worker.Probe.Handled(before)`;
   - **the guard:** `worker.Probe.LoseTheNextAnswer()` before `before` is published (see D282).

The message, in form:

```
Not true after 60 s: a fourth failure of the first event, or an event set aside
Attempts that failed, in order (seconds since the first attempt):
  event 1  0.0 to 0.1  NpgsqlException
  event 1  1.1 to 1.1  ...
Failures by event: 1: 6, 2: 0, 3: 0, 4: 0
In the queue: 3 ready (without the one that the worker holds), 1 consumer
Consumer: The event <id> stays in the queue: ...
```

The events are numbered in the order of the list given, which is the order of publication. Only the type of an error is written, never its message.

## Failures of each mechanism

No client is involved: a registration answers 201 as today, and no status changes. What is told here is what the test run answers, and what is stored.

| Mechanism | What goes wrong | What the run answers | What is stored | Proof |
|---|---|---|---|---|
| Wait for `Handled(before)` | It never comes true | Red after 20 s, naming the event before the outage, with its attempts; the door was not shut yet | Nothing, or the row of `before` | Seen on purpose with `Probe.Hold()`, step 7 |
| | The answer is lost after the row was stored | The wait goes on; the second attempt, 1 s later, finds the id and ends well; only then the door shuts | One row of `before` | Test 4, always |
| | The event is handled twice | The same; the last assertion asks for one row for each event | One row | Test 4 |
| Telling what was seen | It fails half way, with the broker out | The expired wait is still the message, with the attempts, and "could not be read" for the queue | Nothing changes | Tests 2 and 3; step 7 |
| | The broker is silent | The red comes later, when the client of the broker gives up, with the same message as the row above | Nothing changes | None: see "Not confirmed" 3 |
| | The worker holds one event while the queue is read | The count does not include it, and the text says so | Nothing changes | The text, step 4 |

## Test plan (TDD)

Tests 1 to 3 are a new class, `ExpiredWaitTests`, in the integration project because the support is there; they need no container and are in no collection. Test 4 runs against the real PostgreSQL and the real RabbitMQ, each in a container of the run.

| # | Test | Level | At first |
|---|---|---|---|
| 1 | `A_wait_that_expires_says_what_was_seen`: a limit of 0 s and a function that tells; the message has the sentence and the text | unit | Red |
| 2 | `A_wait_that_expires_keeps_its_sentence_when_what_was_seen_cannot_be_read`: the function throws; the message has the sentence and the type of the error | unit | Red |
| 3 | `The_probe_tells_how_many_times_each_event_failed_and_in_which_order`: a false handler that fails for event 1, 2 and 1 again and then ends well for 1; the text has that order and the counts 2 and 1, and `Handled` is true for 1 and false for 2 | unit | Red |
| 4 | The outage test, `Closed` and `Silent`, with the guard line and **without** the correction | integration | **Red in both**: the reproduction. Green with the correction |

### Steps, in order

1. **Keep the evidence** (before anything else; the pipeline deletes the report on 2027-01-13). Excerpts of both failed runs in `evidence/01-failed-runs.md`: the result of each case of the class with its times, the message, and what the reports do not say (no line of the consumer, no count by event).
2. Tests 1 to 3, one at a time, red and green. Commit: the message that explains itself.
3. Give the message to the three waits of the outage test. Still no correction.
4. **Produce the failure**, each output in `evidence/02-reproduced.txt`, for both cases:
   - a. *The mechanism*: the guard line alone. The answer of `before` is lost, and the door shuts during the wait of 1 s that follows.
   - b. *The real interval*, with no error invented by the probe and the guard line taken out: a temporary patch of `DatabaseDoor` that holds for 300 ms each answer of the database before looking at the outage. It is turned on after one more event was handled, so that the opening of the connection does not meet the limit of 1 s. The patch is kept in `evidence/` as text and is not committed in the code.

   Expected in both: the same expired wait of 60 s, event 1 with about six failures and the others with none.
5. **Measure the interval by itself**, with a temporary test and no door shut: publish 500 events one by one, wait for each row as the test does, and count how many times the row was seen with `Handled` still false. Once free and once on one processor. In `evidence/03-interval.txt`. Above zero proves that the interval exists in the code as it is; zero proves nothing and is written so.
6. **Force hypotheses 1, 2 and 3**, as the table says, one at a time, each undone after. Repeat the case as it was before the guard and the correction: alone ten times, ten times on one processor, and the whole suite once. In `evidence/04-other-hypotheses.txt`. A failure that comes by itself here is the best evidence there is: keep its whole message.
7. **Correct** (design 4) and see test 4 green. Then, on purpose, `Probe.Hold()` before `before`, and the same with the broker stopped during that wait, to read both messages; undo. (The wait for the fourth failure cannot show the second: its own check asks the broker for the dead-letter queue and throws first, as today.)
8. **20 times in a row**, both cases, in `evidence/05-twenty-times.txt` with the command and the count: once with the final test (the conditions of 4a) and once with the patch of 4b in place of the guard line. One red stops the count: read its message, and go to "If it is not proved".
9. **The test still protects #211**: `EventFailure.Decide` changed on purpose to treat a failure that can pass as any other (three attempts, then set aside). Both cases red on "(4, 0)", in `evidence/06-deliberate-break.txt`; undo.
10. Whole suite, `dotnet build ... --no-incremental -warnaserror` and `dotnet format ... --verify-no-changes`, in `evidence/07-suite.txt`; then the pipeline.

The containers used are the ones that the tests start. `motorcycle_rental_db` and `motorcycle_rental_rabbitmq` are not stopped, changed or removed, and no command removes containers by a general filter. Before the commit, evidence is searched for paths of the machine.

### The other tests of the class

Read for the same cause: an effect seen in the database taken for the end of the work of the consumer, followed by something that the unfinished work changes. To be confirmed by the implementer and copied to `result.md`.

| Test | Found in the reading |
|---|---|
| `With_many_events_waiting_one_is_handled_at_a_time` | Not there: after the rows it only reads, and the largest number at once cannot fall |
| `An_event_that_cannot_be_read_...` | Not there: the event set aside left the queue before the next was delivered |
| `An_event_whose_answer_was_lost_...` | Not there: a call is counted at its start, so the third is counted before its row exists |
| `A_worker_stopped_before_an_event_is_finished_...` | Not there: the door shuts before the event is published, and the end already waits for nothing in hand |
| `The_broker_that_drops_...` | Not there: no door; the event after is stored whether or not the one before was acknowledged |
| `An_event_that_cannot_be_set_aside_...` | Not there: no door |

### If it is not proved

- **Step 4 does not give the expired wait, or gives it with another picture:** hypothesis 5 is discarded with that output. Go on with step 6. If one of the others gives the failure *and* the code can reach it without the forcing, correct it where it is; in the consumer, with a test seen red first, and RK-05 in place of RK-37.
- **No hypothesis is proved, or step 8 has a red:** no correction is merged. The pull request holds steps 1 to 3 and the evidence of what was tried, says `Refs #337` and not `Closes`, and the issue stays open until the next failure tells what it saw. The owner is shown what was tried.
- **Never, in any case:** a limit above 60 s, a repetition, a skip, or an assertion about the order of delivery.

### Acceptance criteria

| Criterion | Proof |
|---|---|
| The cause with its evidence, each other hypothesis discarded or not verified | Steps 4 to 6, `result.md` |
| Produced on demand before the correction, same expired wait | Step 4 |
| 20 times in a row with the correction | Step 8 |
| Still red in both cases when events are set aside after three attempts | Step 9 |
| The message tells how many times each event failed and in which order | Test 3, step 4 |
| If in the consumer, a test seen red | Does not apply if hypothesis 5 is proved; `result.md` says so |
| The other tests of the class | The table above, confirmed |
| The risk register | RK-37, below |
| The whole suite green in the pipeline | Step 10 |

## Documents to change

- `docs/risk-analysis.md`: in the row RK-37, "Happened again in #337" with the date, the two runs, the cause and what keeps it; a line in section 6; version 1.58. No new row: RK-81 is not used. Rating unchanged (1 x 2).
- `docs/guide/testing.md`: one hurdle. A row seen in the database does not say that the worker finished: before a test puts the database out, it waits for `Probe.Handled`. The commands of `CLAUDE.md` get the new count of integration tests (three more).
- `docs/milestones.md` (D281 to D283), `docs/milestone-2/roadmap-andamento.md` (T86, and PA-145), `docs/roadmap.html` and `docs/roadmap.md` (closed).
- No change in `docs/process`, `docs/collaborations.md` or ADR 0008: the consumer does what they say.

## Alternatives considered

| Question | Alternative | Why not |
|---|---|---|
| How to reproduce | Only repeat under load | Two failures in many runs: a green series proves nothing, and the message of today would not explain a red |
| Where to correct | The consumer acknowledges an event whose answer was lost | It cannot know that the row was stored; keeping the event is what #211 decided |
| How to correct | Count the failures of any event, or of the first that fails | The test would pass with only the event before the outage tried, and the three of the outage would prove less |
| | Wait until nothing is in hand (`Probe.Now == 0`) | Also true after an attempt that failed, which is the defect |
| | Wait for the row and then a fixed time | A fixed wait is refused by the testing guide, and only makes the interval rarer |
| | No event before the outage | The outage would no longer meet an open connection, which the plan of #211 wanted |
| The message | Write everything to the output of the test | It needs the output in each support class; the message is what the pipeline already shows |

### Decisions recorded

- **D281.** If hypothesis 5 is proved, the correction is in the test, and the consumer does not change.
- **D282.** The condition that produced the failure stays in the test, as one line that loses the answer of the event before the outage. Without it nothing would fail if somebody went back to waiting for the row, except once in many runs. It costs about one second for each case. Not chosen: a test of its own, which would repeat the whole outage.
- **D283.** The failure produced on demand, with the same expired wait, is enough to correct and close, as the criteria of the issue ask, even if no failure comes by itself in steps 5 and 6.

## Decisions for the owner

- **PA-145. The two failures of the pipeline cannot be read after the fact.** Their reports have no count by event, so what links them to the cause is that the code allows it, that it gives the same expired wait in both cases, and that the others were forced and look different. Recommended, and planned: close the issue (D283); a next failure will tell what it saw, and would open it again. The other option is to keep it open until a failure of the pipeline shows the cause: nobody knows when, and the correction would be merged all the same. If a failure comes by itself in step 6 with the picture of hypothesis 5, this point is not opened.

PA-146 is not used.

## Not confirmed

About the broker, its client and the driver of the database, not read in the code of this repository:

1. RabbitMQ 3.13 puts an event given back with `requeue` at its old place, the head of the queue, when one consumer holds one event at a time. Hypothesis 5 needs it for `before`, and hypothesis 1 is its opposite. Step 4 shows it.
2. A commit whose answer was dropped or never came reaches the consumer as an error that `TransientFailures` takes as one that can pass, and in the silent case how long Npgsql takes to give up (limit of 1 s, plus what it waits for the cancellation). Step 4b shows both.
3. How long RabbitMQ.Client 6.8.1 waits for a broker that accepts and does not answer, which is how late the message could come.
4. After the handler returned, closing the context of EF Core asks nothing of the database, so the door may shut from there on. Step 8, with the patch of 4b, would show the contrary.
5. PostgreSQL shows a row to other sessions before the one that stored it has read the answer. It is the interval itself; steps 4b and 5 show it.
