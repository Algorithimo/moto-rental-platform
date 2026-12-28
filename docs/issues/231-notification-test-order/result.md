# Result of #231: a test of the notifications passed or failed depending on the folder

## Cause

The third notification was not a duplicate. It was the event registered by the test that ran just before, `With_the_broker_stopped_the_attempts_of_the_oldest_event_grow_and_the_readiness_tells_only_of_the_broker`. That test ends when nothing waits in the outbox, which means that the broker confirmed the event, not that the consumer handled it. The next test emptied the tables, and the event was stored after that and counted. No production code changed, and nothing of the product is at fault: the three stored notifications had three different `SourceEventId`, and the event published twice had one ([02](evidence/02-third-event.txt)).

**The folder of the checkout changes the order of the tests.** On the same commit, the order of the group was identical in two runs of each folder and different between `wt-231` and `wt-day-rules` ([01](evidence/01-order-before.txt)). In the first the suspected test ran 18th of 19, after the target; in the second it ran 1st, just before it. Why the path changes the order was not looked into.

**Proof** ([03](evidence/03-cause.txt)), in the same folder and order: the target was red (2 expected, 3 found); with only the suspected test waiting at its end for its notification, green; with that wait removed, red again. In the other folder, the pair "suspected test, then `A_motorcycle_of_another_year_produces_none`" failed 1 time in 5: the same leftover, another test, another path.

## What was done

- `ApiWithBrokerFixture.StartCleanAsync` is how the three classes of the group start: a marker event goes through outbox, queue and consumer, and only then the tables are emptied. It replaces `ConsumerIsListeningAsync`. No fixed pause, retry or forced order.
- The worker of the suite has a `HandlerProbe` around its handler.
- New test, `An_event_still_being_handled_when_a_test_starts_is_not_counted_by_it`: it reproduces the defect in any folder. Red with two stored before the change, green after ([04](evidence/04-red-green.txt)).

## Results

| Where | Before | After |
|---|---|---|
| `wt-231`, whole suite (integration only, before) | 439 integration pass, twice | 498 unit and 440 integration pass |
| `wt-day-rules` | 438 pass and 1 fails, in both runs | 498 unit pass; 440 integration pass, twice, in the same order (the new test came in 8th, after the seven that already ran there) |
| Main checkout, whole suite | - | 498 unit and 440 integration pass, at 842f0aa |
| Pipeline of pull request #241 | - | all checks pass, at 842f0aa |

The runs of the main checkout and of the pipeline are in [08](evidence/08-main-checkout-and-pipeline.txt). The commits after 842f0aa change only text.

After the change ([05](evidence/05-after.txt)): each case of the group immediately before the target, and each case that stops the broker before each case that counts every notification, pass; they ran once each (56 pairs), and seven of them also ran five times each and passed: six after a test that stops the broker and one after the new one. The one pair that was red before had failed 1 time in 5, so 5 green runs of it are a weak proof by themselves; the proof that does not depend on luck is the new test.

**The protection is still tested** ([06](evidence/06-protection.txt)). With only the check by id removed, the target stays green, because the unique index still holds. With the check removed and no `sourceEventId` stored, it fails on `Assert.Single` of the delivered event (2 matching items).

When the marker is never stored, the start fails after 60 s with a text that names the marker ([07](evidence/07-marker-never-stored.txt)).

## The other tests of the group

"Counts every notification" means that a leftover of another test would change what it reads. The pairs are in [03](evidence/03-cause.txt) (before) and [05](evidence/05-after.txt) (after).

| Test | Counts every notification? | Result |
|---|---|---|
| Cutoff year, one notification and the event marked as sent | yes | exposed to the leftover (`SingleAsync`); covered by the start. Its `Attempts == 1` also needs the publisher connected again, which the marker proves |
| Broker stopped, a registration | yes (0 while stopped) | exposed; covered by the start. It waits for its own notification, so it leaves nothing |
| Broker stopped, attempts grow | no | the one that left the event behind; unchanged, because the next start now waits for it |
| Event published twice because marking failed | no, only of its motorcycles | not exposed |
| Another year produces none | yes | exposed, and failed once in 5 after the suspected test; covered by the start |
| No queue receives the event | no | not exposed |
| Endpoint of the notifications | yes (`total`) | exposed; covered by the start |
| `EventQueueTests`, all 9 cases | yes | exposed (the worker of the suite writes in the same table); they now wait as the others do, where they only emptied the tables |
| `StartupWithBrokerTests`, 2 cases | no | not exposed; they do not call the start |

## What differs from the plan

- Step 2 printed the ids in the target and in the suspected test only, not in every test of the group: in the failing order only that test ran before the target, and the list of what the worker of the suite published covered every event.
- The pair test has one more case after the change, the new test.
- The risk register gained RK-37, although the plan changes it only for a defect of the product: its own section 6 asks every defect to be compared with it, and no row foresaw a test whose result depends on what ran before it.
- `docs/roadmap.md` did not change: the issue closes in its order, and nothing there tells the state of one issue.

## Left on the disk

The disposable worktree `wt-day-rules` was taken out of git, but its folder stayed on the disk: the removal was blocked.

## No check at the public URL

The change is only in the tests: no request to the public URL can show it. The tests are its proof, so this file and the records are in the first pull request, and there is no second one.

## What was learned about the practice

TDD for a defect of a test worked because the cause was proven before the test was written: the trx of two folders gave the order, the ids gave the event, and the wait in one test turned the red on and off. The forced pairs alone would have misled: run once, all of them passed, because it is a race, and the pair that reproduces the failure of `wt-day-rules` passed in `wt-231` all six times it ran. The test that holds the handler is what reproduces it without luck.
