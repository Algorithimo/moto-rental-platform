# Plan of #231: a test of the notifications passes or fails depending on the folder

Approach: tdd

No scenarios (BDD): it is code of the tests, and nothing a client perceives changes.

## Practice

TDD as for a defect: see the failure again, prove its cause, write the test that reproduces it in any folder, then correct. No production code changes.

### What the code says today

"The group" is every test of `ApiWithBrokerCollection`: `MotorcycleNotificationTests` (7), `NotificationEndpointWithBrokerTests` (1), `EventQueueTests` (9 cases) and `StartupWithBrokerTests` (2). They share one database, one broker and one worker.

- **Order.** The documentation of xunit.v3 3.2.2 says that the default order of the test cases is "unpredictable but stable" for the identical assembly, and that the id of an assembly is computed from its path. So the path probably decides the order. To be proven by step 1.
- **Suspected cause.** `With_the_broker_stopped_the_attempts_of_the_oldest_event_grow_...` ends when `/health/outbox` says that nothing waits. That means the broker confirmed the event, not that the consumer handled it. Publisher and consumer reconnect separately, so the event can sit in the queue for seconds.
- **Why the start of the next test does not stop it.** `InitializeAsync` empties the tables and only then waits for the consumer. The late event is stored after that, and counted. `EventQueueTests` does not even wait for the consumer.

All of this is a hypothesis until steps 1 to 3 are done.

### What stops the work

Stop, correct nothing and report with the evidence, compared with RK-05 and the rest of the risk register, when:

- two stored notifications have the same `SourceEventId`, or the third one has the id of `delivered` or of the sentinel: a real duplicate;
- the third belongs to an event that no earlier test registered or published, or has no `SourceEventId`: an effect of the product;
- removing the suspected cause (step 3) leaves the test red in the same folder and order: the cause is another one. Go back to step 2; after three causes refuted, it is the brake of `CLAUDE.md`.

If the failure does not come back in `wt-day-rules`, that is not a stop: record it, and use the pairs of step 3 as the reproduction.

## Alternatives considered

| Question | Chosen | Not chosen, and why |
|---|---|---|
| Several forced orders, or the one that failed? (asked by the issue) | **Both, for different things.** The order that failed gives the event and its owner. Forced pairs, run once and not committed, find the same weakness in the other tests | Only the failing order: it says nothing of the other predecessors, which the acceptance criteria ask for. Only forced orders: they could show another failure than the one reported. All orders of the group: too many, and a leftover shows in the test right after it |
| How to force a pair | A temporary test that runs one test and then the other, each with its own `InitializeAsync` and `DisposeAsync` | A custom orderer of xUnit: it orders the cases, but whether it orders across classes was not confirmed |
| Where to isolate | **At the start of each test, in the fixture:** send a marker event through the outbox, wait for its notification, then empty the tables. Outbox and queue are in order and the consumer handles one event at a time, so whatever was left is handled before the marker. It also proves that publisher and consumer are connected again | A wait at the end of the test that leaks: the next test written can leak again, and a test that fails half way never reaches its end. Counting only the test's own events: each test would have to remember it, and "nothing else was stored" would no longer be checked |
| Purging the queue, a fixed pause, a retry, a fixed order, a broker for each test | None | A purge misses the event already in the hands of the consumer; the others are out of scope |

## Test plan (TDD)

All are integration tests, with PostgreSQL and RabbitMQ in containers of the suite. The containers `motorcycle_rental_db` and `motorcycle_rental_rabbitmq` are never touched. Evidence goes to `evidence/`, with the path of the machine replaced by `<repo>`.

### Before any correction

1. **See the failure and the order.** Create the disposable worktree `.claude/worktrees/wt-day-rules` of the main checkout, on the same commit. In it and in `wt-231`, run the whole integration project with a `trx` logger, twice each. From the `trx`, list the tests of the group sorted by start time. Expected: the order is the same in both runs of a folder and differs between the folders. If it does not differ, say so: the criterion asks for the answer, not for this answer.
2. **Name the third event.** With temporary output in `The_same_event_...`, print `SourceEventId` and `MotorcycleId` of each stored notification; in the tests of the group, print the ids each one registers or publishes. State the event and the test that created it. The plate does not identify it: most tests use `ABC1D23`.
3. **Prove the cause.**
   - In `wt-day-rules`, same order: make only the suspected test wait, at its end, for the notification of its motorcycle. The target must turn green. Undo it: red again.
   - The temporary pair test, in `wt-231`: each of the other 18 cases of the group immediately before the target; and each case that stops the broker before each case that counts every notification. Five runs of each red or doubtful pair, because a race can pass by luck. Keep the table of results.

Remove all temporary code; keep it as a `.txt` patch in `evidence/`, so that step 6 can apply it again.

### The correction

4. Refactor, suite green: `ApiWithBrokerFixture.StartCleanAsync()` holds what the `InitializeAsync` of the three classes do today, and they call it. The worker of the suite gets a `HandlerProbe` around its handler, as `WorkerOfItsOwn` does.
5. **Test, red first** (`MotorcycleNotificationTests`): `An_event_still_being_handled_when_a_test_starts_is_not_counted_by_it`
   - hold the handler, publish an event, wait until the handler has it;
   - call `StartCleanAsync()` without awaiting; wait until it ended or the worker published something more; release the handler (also in a `finally`, or the rest of the group hangs); await the start;
   - publish a second event and wait for its notification: the only `SourceEventId` stored is the second one.

   Today it fails in any folder, with two stored. It forces no order and sleeps no fixed time.

   Green: `StartCleanAsync()` stores a marker of the cutoff year in the outbox (`ToOutboxMessage()`), waits with `Eventually` (60 s, because the clients reconnect every five) until it is marked as sent and its notification is stored, and only then calls `ResetAsync()`. Look for the marker by `MotorcycleId`, not by `SourceEventId`, or step 7 fails for the wrong reason. `ConsumerIsListeningAsync` has no use left: remove it.

   Do not rename any test or class: the name is probably part of what decides the order.

### After the correction

6. Repeat step 1 in both folders and the pairs of step 3: same folder, same order, all green.
7. **The protection is still tested.** In `MotorcycleCreatedHandler`, on purpose, remove the check by id **and** store the notification with no `sourceEventId`. The target must fail on `Assert.Single` of the delivered event, not on a timeout. Removing only the check leaves it green, because the unique index still holds: record both, then undo.
8. **The other tests of the group.** One row each in `result.md`, from reading and from the pairs. They count every notification in: the cutoff year, the broker stopped with a registration, another year, the endpoint, and all of `EventQueueTests`. The rest do not count them: say so. In the cutoff-year test read `Attempts == 1` too: it depends on the publisher being connected again, which the marker now proves.
9. Whole suite green (498 unit, 440 integration) in `wt-231`, in `wt-day-rules`, in the pipeline and in the main checkout. The last one is run by whoever coordinates, on the commit of the branch, only if that checkout is clean, and it is put back after. Then remove `wt-day-rules`.

### When the wait at the start fails

| What happens | What the test run shows |
|---|---|
| The marker is never stored (worker dead, broker down) | After 60 s the test fails with the text of the wait, which names the marker. The tables are not emptied and nothing is retried. See it once by holding the handler for good |
| The broker has just come back | The outbox tries the marker again by itself; the start takes some seconds and the test runs. Covered by the pairs of step 6 |
| An earlier event was delivered twice | Both deliveries are before the marker, so both are handled before the tables are emptied |
| The confirmation of the marker itself is lost, and it is sent twice | The second copy could be stored after the tables are emptied. Accepted: it needs the connection to drop in that instant, with no test stopping the broker |
| The earlier test failed and left the handler held | Avoided by the `finally` of step 5 |

### Files the coder may touch

- `MotorcycleRental/tests/MotorcycleRental.IntegrationTests/Support/ApiWithBrokerFixture.cs`
- `MotorcycleNotificationTests.cs`, `NotificationEndpointWithBrokerTests.cs` and `EventQueueTests.cs`, of the same project
- `docs/guide/testing.md`: the new hurdle, and the row of #8, which names `ConsumerIsListeningAsync`
- `CLAUDE.md`: only the counts and dates of the test commands
- `docs/roadmap.html` (`SNAPSHOT`) and `docs/roadmap.md`, when the issue closes
- `docs/issues/231-notification-test-order/`

Nothing under `MotorcycleRental/src` is committed. The risk register changes only if the work stops for a defect of the product.

## Not confirmed

- That the id of a test case, and so its order, includes the id of the assembly; and how xUnit orders the classes inside a collection. Step 1 answers what matters.
- That RabbitMQ puts an event that was not acknowledged back at its place in the queue when the consumer drops. The marker counts on it only for an event being handled at that instant.
- That the clients of the broker reconnect every five seconds: read in comments of the tests, not in the library.
