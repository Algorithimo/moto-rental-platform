# Result of #210: bound what each request can write to the log

## What was done

- One entry for each request, "Request completed", at its end.
- The path and the method are cut at 500 characters and marked `...(cut)` (`LogValue.CleanAndCut`).
- A refusal by the limit writes no entry of its own; one warning for each window tells that the limit was reached.
- An endpoint outside the limit (`/health`) writes nothing when it answers 200.
- The log files: 10 MB each, 7 kept, about 70 MB at most.

## Proof

| Criterion | Proof |
|---|---|
| Seen failing before | `evidence/01-red.txt` |
| Each rule seen failing when broken on purpose | `evidence/02-deliberate-breaks.txt` |
| The whole suite | `evidence/03-suite.txt`: 446 unit and 384 integration tests pass; 469 and 397 after `main` entered the branch with #208 |
| Limits of the files | `Program.cs`, line 32, and `evidence/04-log-files.txt` |
| Behaviour at the public URL | `evidence/05-public-url.txt`: 120 requests in one window, 100 served and 20 refused; the log has 100 entries for the served, one warning for the 20 refused and none for `/health` |

## What changed from the plan

- A case the plan did not cover, found by the research of doubt 5: a client that has left before the limiter runs, over the limit, gets no status from the framework, so each refusal would have been written as a 200. `Program.cs` marks the request that passed the limiter, and a cancelled one without the mark, with status 200, counts as refused. Two unit tests and one integration test on the real web server were added. That test closes the connection from the server, before the pipeline of the API; a client that drops its own connection was not reproduced.
- The test of `/health` and the tests of the refusals entered the history in the commit of their cycle, as planned; the recording logger of the unit tests moved to `Support/`, shared by two classes.
- The review found that no test proved the mark is put by `Program.cs`: without it the whole suite stayed green. An integration test on the real web server was added, where the client leaves while the action runs (`A_client_that_left_while_it_was_served_is_written_as_served`).
- The decision is D121.

## Left open

- A CORS preflight is answered before the limiter: one bounded entry each time, with no limit of their number. It is a matter for an issue of its own, not yet created.
- `SelfLog` is not turned on: entries lost by a full disk are lost in silence.

## What was learned about the practice

The failing tests gave the numbers of the claim (22 entries for 11 requests, lines of more than 5,000 characters) before any line of production changed. The case of the client that had left came from reading the framework, not from the tests of the plan.
