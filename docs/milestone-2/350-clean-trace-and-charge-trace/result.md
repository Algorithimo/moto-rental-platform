# Result of #350: no failed send in the trace, and the charge found by the rental id

## What was done

- **A publication that failed leaves no span** (D284): `OutboxDispatcher` takes the recorded mark off it. The warning is still written inside it, so it has the trace of the registration. The outbox, the waits and the order did not change.
- **Each request for a charge is a trace of its own** (D285): `ChargeRequesterService` opens `ask for charge` around the request and around what is written when its answer cannot be recorded; `TraceStart` records it by that name. The line about the result has its identifier, and `follow.sh` lists it by the id of the rental, with no change of the script.
- PA-136 and PA-138 confirmed and PA-141 and PA-142 changed, as the owner decided on 2027-01-01; PA-109, PA-134 and PA-135 confirmed the same day, and the automatic search for personal data in the dashboard left for before the view is published (#308).
- The three observations of the review of #337: the testing guide and the comment of `Probe.Handled`, and the counts of its result. RK-37 in the rating of 2026-12-29 was left: it is the record of a passed gate, when the known causes were two.

## Acceptance criteria

The tests are in `MotorcycleRental/tests`; the run on a disposable copy of the local stack is [stack.txt](evidence/stack.txt), made by [proof.mjs](evidence/proof.mjs) on the copy of [stack.sh](evidence/stack.sh). In that file, each text of the dashboard that the script prints was cut to a line "(opened in the dashboard: ...)", and the pictures it names as `c3-accepted-1` to `3`, `c4-no-answer` and `c4-no-connection` were not kept.

| Criterion | State | Proof |
|---|---|---|
| Broker stopped, at least two failures; after it returns, one sending with the handling and the notification, and no failed one | Met | `EventTraceTests.With_the_broker_stopped_...`; C1: [after](evidence/c1-broker-back.png), with 5 attempts in the outbox |
| While out, the registration and no sending | Met | The same test; [while out](evidence/c1-broker-out.png) |
| The outbox keeps the attempts, the last error and the order | Met | The same test (two events); `OutboxDispatcherTests.An_event_that_fails_keeps_its_place_...` and `OutboxTests` unchanged |
| Each failed attempt is in the log with the trace of the registration, and `follow.sh` shows it | Met | `OutboxDispatcherTests.A_publication_that_fails_leaves_no_span_...`; C2 |
| Confirmation lost: no sending for that attempt, the handling stays, one notification | Met | `EventTraceTests.A_sending_whose_confirmation_was_lost_...`; C5, [the dashboard](evidence/c5-confirmation-lost.png) |
| By the id of a rental, the trace of the request of its charge, with the call: accepted, refused for good, not accepted | Met | `ChargeRequestTests.The_lines_of_each_rental_...`; C3, [refused](evidence/c3-refused.png) |
| Provider unreachable or silent: found the same way | Met | The same test (no answer) and `With_no_connection_...`; C4 |
| Several at once: a trace each, no line under another | Met | The same test (four), `ChargeRequesterServiceTests.Each_charge_...`, C3 (three returns claimed together) |
| No id of a record and no secret in a trace | Met | The bytes that leave, in `ChargeRequestTests` (ids of the rentals and secret) and `EventTraceTests.A_registration_is_one_trace_...` (motorcycle and event) |
| Telemetry off: events sent and charges asked as before | Met | The suite: its worker, and the ones of `ChargeRequestTests` but the two new, have no telemetry |
| No page outside the folders of the issues says the old behaviour | Met | Searched by the words and the numbers of the open points; ADR 0008 keeps its text of #42, marked as replaced, and the rows of `docs/milestones.md` keep what was decided then |
| PA-136, PA-138, PA-141 and PA-142 recorded | Met | [The progress page](../roadmap-andamento.md) |

## Checks

- Before: 887 unit and 894 integration tests. After: 889 and 897, none failing ([suite.txt](evidence/suite.txt)). Build with `-warnaserror` and `dotnet format` exit 0 ([build.txt](evidence/build.txt)).
- Seen red: the two tests of the sending before the code; the one of the lost confirmation with the line of D284 taken out; the sampler and the unit test of the charge before the code; the two integration tests of the charge with the span taken out.
- [check-follow.sh](../043-follow-a-rental/evidence/check-follow.sh) of #43 passes ([output](evidence/check-follow.txt)). Its sample has a line of a charge with no trace, which the script still has to handle (logs of before), and was not changed.
- The copy of the stack was removed and what belongs to others stayed the same ([remove.txt](evidence/remove.txt)).

## Returned by the review

Commit 228aad9 was returned for one point, in a test: the one with the broker stopped read the rows of the outbox as soon as the spans arrived, and the worker commits `SentAt` and the attempts after them, at the end of its round. It now waits for both rows to be marked. Proved with a delay of 50 ms before that commit, put only for the run: red with "the events were not sent in the order they were stored", then green. The same error was looked for in the other tests of the issue and found in the two of the charge: they waited for 2 spans at the receiver where the trace has 3, and read the root before it ended. With a delay of 500 ms before the end of the span they failed, and with the wait for the whole trace they pass.

## What differs from the plan

- C5 was made with the memory alarm of RabbitMQ: the broker reads the publication only after it, so the publisher gives up and the message arrives later.
- The proof also asked for three charges at once, by returning three rentals with the worker stopped.

## What was found

- **The consumption with no sending** (C5) is drawn at the first level of the trace of the registration, beside the sending that worked, with no mark that its parent is missing.
- The span of a charge is `ask for charge`, and its children are the `PUT` and the commands that record the answer.

## Not checked

- The characterization (`docs/issues/004-dotnet10/run.sh`) was not run. By reading, no answer and no schema changes.
- An answer that could not be recorded was not produced on the stack: it is proved by the unit test.
- The dashboard was read on this machine only, with the version of the Compose file.
- The smoke test runs in the pipeline, not here.
- A request of charge cut because the worker is stopping is outside the issue: its trace, with no line, is exported as its call was before.

## What was learned about the practice

The test of the shape of a trace had to learn to wait for what is there: with a span left out on purpose, "the parent of every span" never arrives.
