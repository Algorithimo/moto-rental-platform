# Plan of #350: no failed send in the trace, and the charge found by the rental id

Approach: tdd

Issue: [#350](https://github.com/Algorithimo/moto-rental-platform/issues/350). It depends on #42, #43 and #320, which are closed. BDD is skipped: no rule of the business and no answer of the API changes. The issue's alternative, BDD with the operator as the user, was not taken: each acceptance criterion is already the sentence of a test about spans and lines of the log.

## Practice

Red, green, refactor, one test at a time. The tests about the shape of a trace cross the real parts (API, PostgreSQL, RabbitMQ stopped and started, the consumer, an HTTP provider answering in each way); the ones about what a use case does use fakes.

## Alternatives considered

| Option | Why not |
|---|---|
| Open the send span only after the publication succeeded | The publisher writes the header from the current span, and the warning needs the trace: the span has to exist while sending |
| Filter the failed `send` span in `OnlyAllowedNames`, by its status | A rule about sending hidden in the list of names, and it would also catch any other span with an error |
| A root span of kind `Consumer` or `Producer` around the charge, with no change of the sampler | The kind would say something that did not happen: nothing is consumed and no message is made |
| The id of the rental as an attribute of the span | Against D261 and out of the scope of the issue |

## Design

- **Sending (D284).** In `OutboxDispatcher`, a publication that throws takes the recorded mark off its `send` span, which then is not exported. The warning is still written inside it, so it has the trace of the registration. `MarkAsFailed` of the span goes away there; the consumer keeps it.
- **Charge (D285).** `ChargeRequesterService` opens a span `ask for charge`, of a source of its own, around one request and around what is written when its answer cannot be recorded. `TraceStart` records that name with no parent, as it does for the HTTP call. The call to the provider and the commands of the database are its children.

## Test plan (TDD)

| # | Test | Level | First red |
|---|---|---|---|
| 1 | `OutboxDispatcherTests.A_publication_that_fails_leaves_no_span_and_its_warning_has_the_trace_of_who_stored_the_event` (in place of the test about the type of the error) | Unit | The span is recorded |
| 2 | `EventTraceTests.With_the_broker_stopped_no_sending_is_in_the_trace_and_after_it_returns_only_the_one_that_worked` (in place of the test of the attempts); also the attempts, the last error, the order and a second event | Integration, broker | `send` spans during the outage |
| 3 | `EventTraceTests.A_sending_whose_confirmation_was_lost_is_not_in_the_trace_and_its_handling_stays` | Integration, broker | Two `send` |
| 4 | `TraceStartTests`: the span of a charge with no parent is recorded | Unit | Dropped |
| 5 | `ChargeRequesterServiceTests.Each_charge_is_asked_in_a_trace_of_its_own_and_what_is_written_of_it_has_that_trace`, with the answer that cannot be recorded | Unit | No activity |
| 6 | `ChargeRequestTests.The_lines_of_each_rental_have_the_trace_of_its_own_call_and_no_id_leaves` (accepted, refused, no answer, refused request, together) | Integration, provider | No trace in the lines |
| 7 | `ChargeRequestTests.With_no_connection_the_attempt_is_in_a_trace_with_the_call` | Integration | As 6 |

Tests 3, 6 and 7 may be green after the code of 1 to 5; each is then seen red with the rule broken on purpose. Telemetry off is kept by the suite, whose worker has none.

## On the stack, before the merge

A disposable copy of the stack, project of its own (`evidence/stack.sh`).

| # | Check | Expected |
|---|---|---|
| C1 | Broker stopped, a motorcycle registered, two attempts, then the broker started; the trace read while out and after | While out, no `send`; after, one, with `process` and the insert |
| C2 | `follow.sh <motorcycle id>` | Lists the warnings of the attempts in the trace of the registration |
| C3 | Rentals returned with the provider in normal and refuse modes, and stopped; `follow.sh <rental id>` | A trace for each request of charge, with the `PUT` |
| C4 | The lines in the log of the container after a connection refused and a time out | With the trace id |
| C5 | A confirmation of the broker lost: how the dashboard draws the consumption with no sending | Recorded, or said as not checked |
| C6 | `check-follow.sh` of #43, build with `-warnaserror`, `dotnet format`, the whole suite, the checkers | Green |
