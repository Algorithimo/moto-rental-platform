# Plan of #262: the tests of the real web server listen on a port of their own

Approach: tdd

No scenarios (BDD): only code of the tests changes, and no client of the API perceives it.

## Practice

TDD as for a defect: reproduce, prove the cause, then change. Nothing under `MotorcycleRental/src` is committed. The choices below were made without waiting for an approval, as the loop of `CLAUDE.md` says.

What the code says today:

- Six calls to `UseKestrel(0)` (`IdempotencyTests.cs:438`; `RequestLogTests.cs:110`, `135`, `204`, `218`, `234`), used by seven tests, nine cases. Each is made on the factory that `ApiFixture.NewHost` returns, which comes from `WithWebHostBuilder`.
- `Program.cs` and the versioned settings name no address to listen on. `launchSettings.json` names 5067, not 5000. The XML documentation of the package (10.0.16) says "Use `0` to allow dynamic port selection".
- Every other listener of the suite already takes a free port (`Support/DatabaseDoor.cs`, the containers).

**The cause is not known.** The explanations that step 2 has to tell apart:

| | Explanation |
|---|---|
| E1 | The number given to `UseKestrel(int)` has no effect on a host made from `Program.cs`, and the server falls back to its default address |
| E2 | Only the value 0 is lost; another number is obeyed |
| E3 | A setting of the machine or of the process names port 5000 (`ASPNETCORE_URLS`, `ASPNETCORE_HTTP_PORTS`, `urls`, the section `Kestrel`) |
| E4 | The number is lost by the factory derived with `WithWebHostBuilder`, so by our `NewHost` |

## Alternatives considered

| Question | Chosen | Not chosen, and why |
|---|---|---|
| Practice | TDD from the reproduction | Characterization: there is a known wrong result, not an unknown behaviour to keep |
| How to ask for a free port | One helper, `Support/RealWebServer.cs`, `OnTheWebServer()`, which calls `UseKestrel(options => options.Listen(IPAddress.Loopback, 0))`. The system chooses the port at the moment of the bind, so no other process can take it in between | Look for a free port and pass its number: another process can take it in between. Leave the six calls and add a setting `urls` to each: a seventh call would forget it |
| If probe P6 refuses the chosen way (port still fixed, wrong `BaseAddress`, or a warning in the log) | `UseKestrel()` with `UseSetting("urls", "http://127.0.0.1:0")`, inside the same helper, if P5 gave a free port | Change what `RecordedLog` leaves out: it would hide a real warning |
| The test of the client that leaves | Keep it, and wait for the end of that request on the server | Remove it: no other test covers a body cut by the client. Wait longer: it stays a race |
| The automatic check | A test that reads the sources of the integration project | A search in the compiled assembly: it sees that `UseKestrel` is called, not from where nor with which port. A check of the port at run time: a fixed port passes when it is free |

## Test plan (TDD)

Evidence goes to `evidence/`, with the path of the machine replaced by `<repo>`. "The nine cases" are the ones of the seven tests above.

### Before any correction

1. **Reproduce** (`01-red-port-held.txt`). See that nothing listens on 5000 (`netstat -ano`), then hold it from another process for the whole run: `node -e "require('net').createServer().listen(5000,'127.0.0.1')"`. Run the whole integration project.
   Expected: red with "address already in use", and only among the nine cases. E1 to E4 all say that the nine fail, the four of `IdempotencyTests` included, which the measurement of the issue did not report. If those four pass, explain why before going on.
2. **Prove the cause** (`02-cause.txt`), with port 5000 free. A temporary test, not committed, starts one host for each probe and prints the addresses of `IServerAddressesFeature`, `client.BaseAddress`, the settings `urls`, `http_ports` and `Kestrel` of the host, and the entries of `RecordedLog`.

   | Probe | E1 | E2 | E3 | E4 |
   |---|---|---|---|---|
   | P1 `UseKestrel(0)`, as today | 5000, no setting names it | the same | 5000, **and a setting names it** | 5000, no setting names it |
   | P2 `UseKestrel(n)`, n a free port | **5000** | **n** | 5000 | 5000 |
   | P3 `UseKestrel()` | 5000 | 5000 | 5000 | 5000 |
   | P4 `UseKestrel(0)` on a subclass of `WebApplicationFactory<Program>` that sets the same settings in `ConfigureWebHost`, with no `WithWebHostBuilder` | **5000** | 5000 | 5000 | **a free port** |
   | P5 `UseKestrel()` and the setting `urls` with port 0 | a free port | a free port | a free port | a free port |
   | P6 the chosen way | a free port, no entry in the log | the same | the same | the same |

   Then read where the number is used in the source of the package at its tag (`gh api "repos/dotnet/aspnetcore/contents/src/Mvc/Mvc.Testing/src/WebApplicationFactory.cs?ref=v10.0.16"`) and quote the lines that explain the result. A result that fits no column is a new explanation: write it and probe it. After three refuted, it is the brake of `CLAUDE.md`.
3. **The weak test** (`03-client-leaves.txt`). Put the defect of #256 back: in `RequestSizeMiddleware`, remove the block that lets an endpoint with `DisableRateLimitingAttribute` pass. Run `A_client_that_leaves_in_the_middle_of_a_body_to_health_writes_nothing` 20 times and count the reds. Expected: fewer than 20.

### The corrections, one commit each

4. **Test, red first:** `RealWebServerTests.Two_hosts_on_the_real_web_server_run_at_the_same_time` (integration, same collection). Two hosts of `ApiFixture.NewHost` go through `OnTheWebServer()`, both are alive together, their ports differ and each answers 200 to `/health`. The helper starts with today's `UseKestrel(0)`: red, address already in use. Then the chosen way: green. It needs no other program and names no port.
   Then the six calls use the helper, and the private one of `IdempotencyTests` goes away.
5. **Test, red first:** `FixedPortTests.No_test_listens_on_a_fixed_port_or_starts_the_web_server_by_itself` (integration project, no collection, so no container). It reads the `.cs` files of the project, found with `[CallerFilePath]`, and lists file and line of:
   - `UseKestrel(`, `UseUrls(`, `ListenLocalhost(`, `ListenAnyIP(`, `.Listen(`, `WithPortBinding(` or the setting `"urls"`, outside `Support/RealWebServer.cs`;
   - an address of `IPAddress` followed by a port other than 0, in any file.

   The message names `OnTheWebServer()`. It also asserts that it found the call of the helper, so a reading that finds no file is not a pass. Seen failing before the six calls are moved (write it before that part of step 4), and again on a deliberate `UseKestrel(o => o.ListenLocalhost(5000))` in a test. Its limit, to write in `result.md`: it does not follow a port kept in a variable.
6. **The client that leaves.** An `IStartupFilter` of the test, outside the pipeline of the API like `DropsTheConnectionWhenAsked`, tells when a `POST /health` began and, in a `finally`, when it ended. The test sends the headers and the first chunk, waits for the beginning, closes the socket, waits for the end, and then does what it does today (the later requests and `AssertOnlyRequestsAsync`).
   With the defect, the server waits for the rest of the body, the close makes the read fail, and the entries are written before the end is told: red every time. Without it, the end comes with the 200.
   Proof: 20 of 20 red with the defect of step 3 back, on the assertion about the entries and not on a wait; 20 of 20 green without it.

When a wait fails:

| What happens | What the run shows |
|---|---|
| The request never reaches the server, or never ends there | The test fails after at most 20 s, the limit of `Eventually` today, and says which of the two did not come. Nothing is tried again |
| The first host of step 4 starts and the second does not | The test fails with the error of the bind, and both are disposed (`await using`), so no port stays held for the next test |
| The port that the system gave is wanted by another process | That process is refused, not the test: the port is held from the bind on |

### After the corrections

7. **The seven tests still protect** (`04-deliberate-breaks.txt`). Each break is made in `src`, seen red at the assertion, and undone:

   | Test | Break |
   |---|---|
   | `A_client_that_left_before_the_limiter_ran_writes_no_entry_of_its_own` | `RequestLoggingMiddleware`: `refused` is only the status 429 |
   | `A_client_that_left_while_it_was_served_is_written_as_served` | The same class: remove the condition on `PastTheLimit` |
   | `Health_answers_200_to_a_body_declared_larger_than_the_web_server_takes`, `Health_with_a_body_that_cannot_be_read_answers_200_and_writes_no_stack`, and the client that leaves (step 6) | The defect of step 3 |
   | `A_malformed_key_is_refused_and_nothing_runs`, three cases | `IdempotencyKey.IsValid`: remove the rule of the empty key, of the control character and of the length, one at a time |
   | `When_the_client_gives_up_the_operation_ends_and_its_whole_answer_is_kept` | `IdempotencyMiddleware`: do not replace `RequestAborted` while the endpoint runs; if it stays green, leave the body of the client in place too |

   Also show that the tests run on the real web server: with `OnTheWebServer()` doing nothing, `RealWebServerTests` and the case of the empty key fail.
8. **Port held, whole run** (`05-green-port-held.txt`): step 1 again. Expected: every integration test passes. The program is still holding the port at the end (`netstat`, before and after).
9. **Two copies together** (`06-two-copies.txt`). A second worktree on the same commit, disposable; build both first. Start `dotnet test ... --no-build` of the integration project in both at once and print the time of the start, of the end and the exit code of each. Three times in a row, every attempt kept, the failed ones too.
   A failure that is not of a port is not run again until it passes: keep its output and look for its cause (first suspect: the load of two sets of containers against a time limit). If it is not of this change, record it with its proof and propose an issue.
10. The whole suite green (`07-suite.txt`), `git diff --stat` with only the lines meant (the endings of the source files are mixed), `git diff --stat main -- MotorcycleRental/src` empty, CI green. No check at the public URL: no request to it can show this change.

### Records

Of the issue:

- `CLAUDE.md` (pattern of `[Idempotent]`) and `docs/guide/testing.md` (hurdle of #73): "`UseKestrel(0)`" becomes "`OnTheWebServer()`", if step 2 shows that following the advice leads to the fixed port. `docs/guide/testing.md` gains the hurdle, with the proved cause; `CLAUDE.md`, the counts of the tests.
- `docs/risk-analysis.md`: RK-37 happened again, by what runs beside the suite and not only before it: extend its text and add the dated line in section 6. No new row, so RK stays 38.
- `docs/roadmap-andamento.md`: row and section of T44.

Decided by the owner on 2026-12-28, in the same pull request:

- (a) PA-58 of `docs/roadmap-andamento.md`: CONFIRMED by the owner on 2026-12-28 (a refusal caught by the unique index is logged by its message only). The doubt is written in two more places: D132 of `docs/milestones.md` gains the confirmation, and `docs/issues/256-limit-and-log-gaps/result.md` a dated line at the criterion of the conflict. The `plan.md` of #256 stays as it was written.
- (b) `docs/roadmap.html` (`ISSUES`, the `aria-label` from 119 to 120, `SNAPSHOT.closed` when it closes) and `docs/roadmap.md` (row of phase 1, timeline, "Backlog: 120 issues") gain #262, and say that #253 and #254 are left for after Milestone 2. The field `m` of those two follows the milestone they have on GitHub.
- (c) `docs/roadmap-andamento.md`: the section "Reviewer observations for the end of the milestone", with the text the orchestrator sends.

Check with `node docs/tools/check-artifacts.mjs` and `node docs/tools/check-plan.mjs docs/issues/262-test-ports/plan.md`.

### Files to touch

`MotorcycleRental/tests/MotorcycleRental.IntegrationTests`: `Support/RealWebServer.cs`, `RealWebServerTests.cs` and `FixedPortTests.cs` (new), `RequestLogTests.cs`, `IdempotencyTests.cs`. The records above and this folder.

## Not confirmed

- Which of E1 to E4 is true: step 2.
- ASP.NET Core 10.0.16: that `UseKestrel(Action<KestrelServerOptions>)` with `Listen(IPAddress.Loopback, 0)` is obeyed on a host made from `Program.cs`, that `client.BaseAddress` then has the port the system gave, and that the server writes no warning about replaced addresses (`RecordedLog` would count it): probe P6.
- Kestrel: that a client that closes in the middle of a chunked body makes a pending read fail at once: step 6, with the defect back.
- That `[CallerFilePath]` gives a path that exists in the pipeline. No project file of the repository turns on the option that rewrites it; the first run of CI answers. If it does not, copy the sources to the output of the build.
