# Result of #41: traces and metrics of HTTP and of the database

## What was done

- **The API and the worker** send traces and metrics by OTLP over HTTP when `Telemetry:OtlpEndpoint` names an address (D260). With no address nothing is registered. HttpClient, Npgsql and the runtime already publish theirs, so three packages were enough.
- **The Compose file** has the service `telemetry`, the Aspire Dashboard, at `http://localhost:18888`, with a token that `init-env.sh` writes. Nobody waits for it.
- **One identifier for a request** (D262): the trace id takes the place of the Guid in `X-Request-ID`, and is also in each line of the log and in the `traceId` of a refusal. Before, `traceId` was in no line of the log, against ADR 0007. The API begins the trace and takes none from the client.
- **What leaves is a list of names** (D261): no path, query, message or stack. The health addresses, the refusals by the limit and the looks of the worker at the database leave no trace.

## Acceptance criteria

The tests are in `MotorcycleRental/tests`; the run on the local stack is [stack.txt](evidence/stack.txt), made by [stack.sh](evidence/stack.sh).

| Criterion | State | Proof |
|---|---|---|
| 1. The request of a rental shows, locally, a trace with the spans of HTTP and SQL | Met | `TelemetryTests.A_rental_is_one_trace_with_the_request_and_its_commands`; C1, [the trace in the dashboard](evidence/c1-rental-trace.png) |
| 2. The logs carry the trace id | Met | `RequestLogTests.One_identifier_is_in_the_header_in_the_entry_and_in_the_refusal`, `LogLineTests.A_line_inside_a_request_has_its_trace_id_and_one_outside_has_none`; C2, and the smoke test |

In the log of the worker no line has one: what it does belongs to no trace until #42.

The whole suite: 863 unit and 860 integration tests before, 878 and 881 after, none failing, and the same after `main` was merged with #34, with the 244 tests of `web/` ([suite.txt](evidence/suite.txt)). The runs that were red before the code are in [red-runs.txt](evidence/red-runs.txt), the rules broken on purpose in [breaks.txt](evidence/breaks.txt), and the checkers in [checkers.txt](evidence/checkers.txt).

## The checks on the stack

| # | Result |
|---|---|
| C1 | Pass: the rental is one trace, with the request and its two commands, one of them `INSERT INTO "Rentals"` |
| C2 | Pass: the two lines of that request, and no other |
| C3 | Pass: requests, connections of the database and runtime for [the API](evidence/c3-metrics-api.png); connections, calls and runtime for [the worker](evidence/c3-metrics-worker.png), which receives no request |
| C4 | Pass, by a search made by hand, once, **with no output kept: nothing in `evidence/` proves it**, and no script repeats it. What was searched is the file where the dashboard keeps what it receives. `INSERT INTO "Drivers"` was there, as the control, and not the company number, the licence number, the name or the plate, `Username=` or the beginning of a token. [The list of traces](evidence/c4-traces.png) shows routes only |
| C5 | Pass: every rental was answered 201, with the dashboard stopped, back and paused, and both processes ended by themselves with it paused, in 9 s and with code 0. On 2027-01-01 the first part was run again in a new copy, after `main` was merged, and the rental made after the dashboard came back is [in the dashboard](evidence/c5-trace-after.png), with nothing else restarted |
| C6 | Pass; with a wrong name in the address of the worker it fails with the sentence of the check |
| C7 | [Three runs of each](evidence/response-time.txt), in turns: the difference between off and on is smaller than the one between two runs of the same kind. A local number says nothing about NFR-16 |
| C8 | Pass: [the restore and the advisories](evidence/01-packages.txt) |
| C9 | Pass: the suite and the checkers |

## What changed from the plan

- **`ApiFixture` makes a random password for its database.** It was `postgres`, a word found everywhere, so looking for the password in what leaves proved nothing.
- Two names were added to the list, `http.connection.state` and `db.client.connection.state`: without them the metrics cannot tell an idle connection from a used one.
- **F7 of the API is measured on the end of the two providers**, and not of the host: the host of the tests ends before the program finishes. The real process is in C5. For the same reason the tests wait for the last request at the receiver, and do not trust the end of the host.
- Test 13 asks that no command of the database begins a trace, and not that `OutboxMessages` is absent: the listener is of the whole process, and the other hosts of the suite read that table with a parent.
- The simple processor of the library no longer blocks the request, as the plan expected for the break of test 14. The break was made with a processor that does.
- `.gitleaks.toml`, which the plan does not name, gained one exception: the gate took the invented `Idempotency-Key` of `TelemetryPrivacyTests` for the key of a service. It names that file and that value.
- The check of the address in the smoke test compares the whole text, `http://telemetry:18890`.
- **`With_the_queue_full_requests_are_answered` failed once in the pipeline and was corrected.** The provider listens to the whole process, and a span of another host took the one place of the queue before the first request of the test. With 30 spans of others made on purpose the old test fails with the same message, and the new one passes ([breaks.txt](evidence/breaks.txt)).
- **F1, F4, F7 and F8 of test 14 were green from the start, and each was then seen red with the rule broken on purpose** ([breaks.txt](evidence/breaks.txt)). When the process calls the receiver before it starts, F1 and F8 fail. When a failure to send reaches who is being served, F1 and F4 get 500 in place of 201, and F8 has no charge accepted. When the end of the process waits for the receiver, F7 fails.
- **F7 accepts up to 8 s, and not the 15 s of the plan.** With 15 s the test was green also without our limit of 2 s for an attempt, because the library stops waiting after 5 s for the traces and 5 s for the metrics. The limit is worth keeping: with it the end takes 5.9 s in the API and 4.0 s in the worker; without it, 10 s in both, which is when Docker kills a process where the `stop_grace_period` of the Compose file is not used. With 8 s the test fails without the limit.
- The library ends the sampler together with its provider, so each provider gets a new one.

## What was not checked

- Whether `http.client.*` counts the calls of the exporter itself (item 3 of "Not confirmed" in the plan). If it does, it is one more server in that metric.
- The characterization (`docs/issues/004-dotnet10/run.sh`) was not run: its lock does not open on this machine. By reading, its scenario masks `traceId`, the one field of an answer that changes.
- Nothing was checked in the cloud, which is off, and `infra/` has no address: no telemetry is sent there.

The other items of "Not confirmed" were answered: the restore passes; the tags of the metrics are the ones of the list; the batch has to be 1 together with a queue of 1; the console writes `{TraceId}` as the file does.

## What was learned about the practice

- **Reading the bytes that leave found what reading the documentation did not.** The first run showed the path of the request, the client program and the connection string, the last one also in the metrics, as the name of the pool.
- **An absence needs a control.** Each test of what is not there first looks for what has to be there. With no control, a batch that had not left yet passed as clean.
- **A secret that is a common word cannot be looked for.**

## Open points

- PA-134: the API does not continue the trace of who calls it.
- PA-135: the text of the SQL is in the trace, with no value.
- RK-76: a library that writes something new; the list keeps it inside.
