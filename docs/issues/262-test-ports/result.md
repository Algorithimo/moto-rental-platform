# Result of #262

## The cause

`UseKestrel(int)` keeps the number on the factory it is called on. `ApiFixture.NewHost` returns a factory of `WithWebHostBuilder`, which was given the method `CreateHost` of its parent; that method applies the number of the parent, which has none. Kestrel starts (the derived factory reads that it was asked) and takes its default address, `localhost:5000`. Any number is lost, not only 0.

`evidence/02-cause.txt` has the six probes and the lines of the package at v10.0.16. Only E4 of the plan fits: the number is obeyed with no derived factory (not E1), another number is lost too (not E2), and no setting or variable names the port (not E3).

## Acceptance criteria

| Criterion | Met | Proof |
|---|---|---|
| Cause proved, told from other explanations | yes | `evidence/02-cause.txt` |
| Port 5000 held: fails before, passes after | yes | `01-red-port-held.txt` (9 of 489 fail, all "address already in use"), `05-green-port-held.txt` (491 pass, the holder still listening at the end) |
| Two copies at once, three times | yes | `06-two-copies.txt`: six runs of 491, overlapping, none failed, none left out |
| The seven tests still use the real web server and prove the same | yes | `04-deliberate-breaks.txt`: each red with its defect; with the helper doing nothing, the new test and the case of the empty key fail |
| The client that leaves: 20 of 20 red with the defect, 20 of 20 green without | yes | `03-client-leaves.txt`: before, 0 of 20 red; after, 20 of 20 red on the entries of the log and 20 of 20 green |
| No fixed port, repetition, longer wait or forced order | yes | the diff; the two new waits use `Eventually` with its limit of 20 s |
| A new fixed port is refused by an automatic check | yes | `FixedPortTests`, seen failing on the six calls of before and on a deliberate `ListenLocalhost(5000)` |
| No file under `MotorcycleRental/src` changes | yes | `07-suite.txt` |
| Suite green and risk register updated | yes | `07-suite.txt` (533 unit, 491 integration); RK-37 |

## What was done

`Support/RealWebServer.cs` is the one way to ask for the real web server: the address goes in the options of Kestrel, with port 0, so the system chooses it at the bind. The six calls use it. The test of the client that leaves waits for the server to begin and to end that request, told by a filter of the test outside the pipeline of the API: before, it judged the log while the server could still be waiting for the body.

## The limit of the check

`FixedPortTests` reads the sources line by line. It does not follow a port kept in a variable, nor a way to listen whose name it does not know. It also leaves the helper itself out, so a `ListenLocalhost(5000)` inside `RealWebServer.cs` is not seen by it; `RealWebServerTests` is what catches that.

## Records

(a) PA-58 confirmed by the owner on 2026-12-28, in `roadmap-andamento.md`, D132 and the `result.md` of #256. (b) #262 in `roadmap.html` and `roadmap.md`; #253 and #254 left for after Milestone 2 by decision of the owner of the same day, said and drawn so in both, with their milestone unchanged. (c) The observations of the reviewers copied into `roadmap-andamento.md`, none left out.

## What differs from the plan

- The proof of the client that leaves, before and after, is all in `03-client-leaves.txt`.
- The break of `IdempotencyMiddleware` went red with its first form, so the body of the client was not touched. It is red where the test reads the replayed answer (no body), one line before the assertions on it.
- `[CallerFilePath]` also works in the pipeline: "Build and test" passed on the pull request (#263), with the other checks.
- No check at the public URL: no request to it can show a change of the tests.

## What was learned about the practice

Reproducing first told the four explanations apart cheaply: one temporary test with six hosts. The documentation of the package says "use 0 to allow dynamic port selection", and it was true only on a factory that nobody derived.
