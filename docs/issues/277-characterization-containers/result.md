# Result of #277: containers of its own for the characterization

`docs/issues/004-dotnet10/run.sh` starts a database and a broker for the run, on ports Docker chooses on `127.0.0.1` with passwords made up for it, takes a free port for the API, removes everything at the end and records nothing when it fails. The scenario is the same file as before.

No request to the public URL can show this change: it is a script run by hand on a developer's machine. The runs below are its proof.

## Criteria

| Criterion | State | Proof | Seen live |
|---|---|---|---|
| Before and after give identical answers, rows, schema and start with no broker | met | `01-before-after.txt`: the four files differ in 0 lines, with the script of `main` run from a copy that changes only names, ports and password file | yes |
| Rows and start with no broker equal to the last recorded | met | `02-last-recorded.txt`: 0 lines of difference against the run of #267; 809, 6, 140 and 9 lines, as in #274 | yes |
| Runs with no local password file, and with the development stack stopped | in part (PA-74) | `04-no-password-file.txt`, `05-stack-not-seen.txt` | no password file: yes. Stack stopped: **no**, it was running and was not stopped; a stand-in of `docker` refused its containers and no connection went to its ports |
| Stack running with data: same containers, still running, same rows | met | `06-development-stack.txt`: same ids, start, digest of the data, counts and queues; no stop or restart event | yes |
| Two runs at once both end, with the same output | met | `07-two-at-once.txt` | yes |
| Nothing left after a run that ends, fails half way or is interrupted by the keyboard | in part (PA-74) | `07`, `11-half-way.txt`, `12-interrupted.txt`, `13-docker-fails.txt` | yes, but the keyboard was a console event sent to a hidden console (and `kill` to a process group), not the key in a terminal |
| A database or broker that does not become ready: bounded time, error, no output | met | `10-not-ready.txt`: 60 s and 120 s, exit 1, none of the four files | yes |
| No secret in output, logs or repository; no port off `127.0.0.1` | met | `08-ports.txt`, `09-secrets.txt` | yes |
| The check can fail | met | `03-seen-failing.txt`: a sentence changed on purpose shows as one line of difference | yes |

## What changed from the plan

- The ports are read after the two waits, not before. `docker port` answers nothing for a paused container, so the first version ended with "the database stopped" for one that was only not ready.
- A failed scenario waits one second before it asks what stopped. An API killed from outside was still seen as alive at once, and the message was "the scenario failed".
- Every `rm` of the script takes its variables as `${VAR:?}`: the safety check of the assistant refused a command that held an unguarded one.
- A run refused before it starts anything (no argument, no build, Docker not answering) keeps the files of the same name, as step 1 of the design says. The heading of the list of failures says no file at all; step 1 was followed, so that a mistyped framework does not delete the evidence of an earlier run.
- After the merge of `main` with #275 one more run was recorded: the same four files as `evidence/new-*`.

The two changes of the script were made after some runs of the list. `01` compares the old script with a run of the final one; V5, V8, V9, V10, V11b, V11d and V13 ran before the second change (the one-second wait), which only touches the path of a failed scenario.

## Not confirmed by the plan, and what was measured

1. Docker Desktop publishes `127.0.0.1::port` on a free port, only there: yes (`08`).
2. `rm --force --volumes` removes a paused container and its anonymous volumes: yes (`10`, nothing left).
3. `docker exec` on a paused container: the run ends at its limit; whether each call fails or waits was not told apart.
4. RabbitMQ creates its user before it accepts connections: no run saw the worker stop at its start.
5. `--contentRoot` moves the settings and not the current folder: yes (the same four files).
6. The API logs "Now listening on" with the port it got: yes.
7. In Git Bash, `jobs -p` in the trap, the winpid and `timeout --foreground`: yes; no API or worker was left. The command cut at 60 s in V13b was `sleep`, not a `docker.exe` that hangs.
8. A console event to a hidden console reaches bash and runs the trap: yes, exit 130.
9. The development stack was running and held data.

## What was learned about the practice

Characterizing the script itself worked: the first run of the new one gave the same four files, and every later change could be checked the same way. It says nothing about the failures, which were provoked from outside one by one, and that is where the two defects of the first version showed.

Testing an interruption from a driver can lie. Cases started with `&` had SIGINT ignored, so the `trap` seemed broken; the plan warned of it, and it is now a known hurdle of the testing guide.

## Tests

No .NET test is added. Before the change, `main` at ba79e02: 548 unit and 524 integration. Final run, after the merge of `main` with #275: 559 unit and 538 integration, 0 failures; 94 Node tests pass.
