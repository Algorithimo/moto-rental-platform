# Plan of #277: containers of its own for the characterization

Approach: verification

The script changes; what it records does not. No scenario and no unit test is written: the scenario of `docs/issues/004-dotnet10/scenario.mjs` is the check, and the failures of the script are provoked from outside and written in the list below.

## Practice

Characterization (golden master), used on the script itself: for one commit and one build, the script of `main` and the new one must record the same four files. The old script is run from a temporary copy with only the names, the ports and the passwords changed, never committed.

### How it is and how it will be

| | Today (`docs/issues/004-dotnet10/run.sh`) | After |
|---|---|---|
| Database and broker | `motorcycle_rental_db` and `motorcycle_rental_rabbitmq`; drops `motorcycle_rental_dev` | Two containers made for the run and removed with their anonymous volumes; a database named `characterization` |
| Passwords | `MotorcycleRental/.env` | Two random values, made with `/dev/urandom` as in `docs/issues/056-outbox/migration-check.sh` |
| Ports | 5432, 5672 and 5067, fixed | Chosen by Docker on 127.0.0.1; the one of the API by the system (port 0) |
| Host | `localhost` | `127.0.0.1` |
| At the end | API and worker stopped only when everything went well | Everything of the run removed at any end that a trap can see |
| When something fails | Goes on, writes what it has, exits 0 | Exits with an error and leaves none of the four files |

### Design of the script

Same file, same two arguments, same `OUT_DIR`, same requests, same order, same names of the output files.

1. **Start.** `set -euo pipefail`. Refuse, before any container exists: a missing argument, a name with characters other than letters, digits, `.`, `_` and `-`, a build that is not there (the two DLLs), Docker not answering. Only then remove the four files of that name, so that a later failure cannot leave an old file that looks new. The old script overwrote them too.
2. **Identity of the run.** `RUN=characterization-<random>`; containers `$RUN-db` and `$RUN-broker`, both with the label `characterization-run=$RUN`. `RUN` is printed first: it is how "left by this run" is judged. No network is created: the two containers do not talk to each other.
3. **Images.** Read from `MotorcycleRental/docker-compose.yml` by the lines `image: postgres:` and `image: rabbitmq:`, and refused when either is not found exactly once. `docker compose config` is not used: it needs the password file. An image that is missing is pulled in a step of its own, limited to 300 s, before `docker run --pull never`, so a slow download is never confused with a container.
4. **Secrets.** Given to Docker by the name of the variable alone (`-e POSTGRES_PASSWORD`, `-e RABBITMQ_DEFAULT_PASS`), with the value only in the environment of that command, and to the API and the worker by environment. No command line, message or file holds them. No `set -x`.
5. **Ports.** `-p 127.0.0.1::5432` and `-p 127.0.0.1::5672`, read back with `docker port`. The management port is not published. The API starts with `ASPNETCORE_URLS=http://127.0.0.1:0` and its address is read from the line "Now listening on" of its log (`Microsoft` is at Information in `appsettings.Development.json`). Nothing looks for a free port and takes it later, so two runs cannot choose the same one.
6. **Ready.** Deadlines by the clock, not by a number of tries: database 60 s (`pg_isready -h 127.0.0.1` inside the container; by the socket it answers during the initialisation too), broker 120 s (`rabbitmq-diagnostics -q check_port_connectivity`), API 60 s, worker 60 s (the line "Motorcycle Event Consumer started", as `perf/outbox-baseline.sh` does, in place of `sleep 3`). A container or process that has already stopped ends the wait at once. The database is not created by the container: the API creates it with its migrations, as today.
7. **Working folder.** `mktemp -d`. The API and the worker start in it, with `--contentRoot` giving the folder of the project, so that `logs/` and `temp-storage/` (relative to the current folder in `Program.cs` and `TempStorageService.cs`) belong to the run. The path of the DLL is absolute, which also makes the processes recognisable by their command line. The paths are given in the Windows form (`pwd -W`, or `pwd` elsewhere).
8. **Scenario.** `node scenario.mjs`, limited to 180 s; a failure of it stops the run. Then wait until no event waits in the outbox, 60 s at most, and then the 5 s of today. Reaching those 60 s is not a failure: an event that is never sent is a behaviour to record, as today. Before the rows are read, the API, the worker and both containers must still be running.
9. **Queries.** Each `docker exec` is checked. A query that fails is a failure, not an empty line; in particular the question whether `OutboxMessages` exists must tell "no" from "could not ask". `die` inside `$(...)` ends only the subshell: assign first, then test.
10. **Start with no broker.** As today, with port 5999, refused if something listens there. Here "health answered 000" and "process alive: no" are results to record, not failures of the script.
11. **Recording.** The four files are written in the working folder and moved to `OUT_DIR` together at the end; `done <name>` is the last line. An end before that removes whatever of the four was already moved. The logs `.api-*` and `.worker-*` keep their names and place, also after a failure: they are the diagnosis, and git ignores them.
12. **Removal.** `trap cleanup EXIT`; `INT`, `TERM` and `HUP` exit with 130, 143 and 129, so they pass by the same place. `cleanup` first ignores the three signals, stops the processes given by `jobs -p` (reading the winpid before `kill`, as `perf/outbox-baseline.sh` does), then removes with `docker rm --force --volumes` what `docker ps -aq --filter label=characterization-run=$RUN` lists, up to three times, and asks again. Looking by label and not by a saved id also finds a container whose creation was never answered. If something is left, or Docker does not answer, it says so with the command to run and the exit code is not 0.
13. **Limits.** Every Docker command goes through `timeout --foreground -k 5 60`. Without `--foreground`, `timeout` takes a process group of its own and a Ctrl+C would not reach what runs inside it.

### What it does not promise

- `kill -9`, a machine turned off or Docker stopped leave the containers: no trap sees them. The guide gives the command that lists and removes them by label, with the warning to give the value of one run, because another may be going on.
- Two runs with the same name and the same `OUT_DIR` overwrite each other. The usage says to give each its own name.
- User secrets of .NET are still read in Development, as today; the variables of the environment win over them.
- A run that crosses midnight of Brasilia, as today.

### Files the change may touch

`docs/issues/004-dotnet10/run.sh`; `docs/guide/testing.md`, `docs/guide/cloud.md`, `CLAUDE.md`; `docs/roadmap-andamento.md`, `docs/roadmap.md`, `docs/roadmap.html`, `docs/milestones.md`; this folder (`plan.md`, `result.md`, `evidence/`, `ctrl-c.ps1`). `scenario.mjs` and `business-day.mjs` are not touched. Nothing under `MotorcycleRental/` is.

### Order

1. Old copy recorded on the commit of the branch before the change (V1), under the machine lock.
2. The script, then V2 to V16.
3. The guide and PA-65 (V17).
4. The observations of #276, in a commit of its own (V18).
5. `result.md`, records and roadmap (V19).

## Alternatives considered

| Alternative | Why not |
|---|---|
| Testcontainers, from a small .NET project | It gives ports and removal ready, but rewrites the script in another language, so before and after would no longer be the same instrument |
| `docker compose -p <run>` over the file of the stack | `container_name` and the ports are fixed there and it asks for the password file; it would need a second Compose file, with the images written twice |
| Keep the containers of the developer, with a database and a virtual host of its own (as the baseline of the outbox) | The issue asks for the opposite: no local password and the stack stopped |
| The API and the worker in containers too | It would characterize the image in Production, not the build of `bin/Debug/<tfm>`: another golden master |
| Scenarios and tests of the script (`bdd+tdd` or `tdd`) | The behaviour of the product does not change, and a suite for one local script would need a fake Docker, which is what can be wrong here |
| A free port found by a helper and given to the API | Another program can take it between the two moments; port 0 has no such interval |
| A switch in the script to make it fail | Not needed: every failure below is provoked from outside |

Choices taken by the recommended option, because nobody was there to be asked: the images are read from the Compose file (one place for the version); the old files of the same name are removed at the start; a run whose result is good but whose removal failed exits with an error and says that the files were recorded; the two helpers of the checks are not options of the script.

## Verification list

Rules for all of them:

- The development containers are only read. Never `stop`, `rm`, `restart`, `pause`, `ALTER`, `DROP` or Compose commands on them. The lines that pause or kill a container choose it by `label=characterization-run=<the RUN printed>`, never by image or by "the last one".
- "Nothing left" is `docker ps -aq --filter label=characterization-run=$RUN` empty; the volumes noted during the run (`docker inspect --format '{{range .Mounts}}{{.Name}} {{end}}'`) answering "no such volume"; `docker network ls` with no name of the run (it creates none); and the Windows ids of the API and the worker, noted during the run by the command line that holds the path of this worktree, no longer existing. Total counts are not used: other sessions start and remove containers.
- Build first (`dotnet build MotorcycleRental/MotorcycleRental.sln`) and do not build again until the comparisons end.
- Before a file enters `evidence/`: search it for `Users`, and replace the path by `<repo>`; no `Password=`; no data of the development database, only counts and digests.
- "Four files" are `<name>-responses.json`, `-database.txt`, `-schema.sql` and `-no-broker.txt`. Outputs of the checks go to a temporary `OUT_DIR`.

### Results

| # | Criterion | Command | Expected | Evidence |
|---|---|---|---|---|
| V1 | Before and after are the same | Under the machine lock: two disposable containers with the images of the Compose file, on 127.0.0.1:55432 and 127.0.0.1:55672, random passwords in a temporary file. The copy of the script of `main` changes only the two container names, the two ports (`Port=`, and `RabbitMQ__Port` in the common `export`) and the path of the password file; `diff` of the copy against `git show origin/main:docs/issues/004-dotnet10/run.sh` is saved. Then `OUT_DIR=<tmp> bash <copy> net10.0 old` and, with the same build, `OUT_DIR=<tmp> bash docs/issues/004-dotnet10/run.sh net10.0 new`; `diff` of each of the four files | The first `diff` shows only names, ports and password path. The four others are empty. The two containers are removed after | `01-before-after.txt`, with the number of lines; the four files of `new` are kept in `evidence/`, because #274 kept only a summary |
| V2 | Equal to the last recorded | `diff` of `new-database.txt` followed by `new-no-broker.txt` against lines 10 to 24 of `docs/issues/267-loopback-ports/evidence/07-characterization.txt`. The number of lines against #274: 809, 6, 140 and 9 | Empty; same numbers. A difference is explained by the issue that made it, or it is a defect | `02-last-recorded.txt` |
| V3 | The check can fail | In a temporary clone, never in this worktree: change one expected text of the API, build, run the new script there and compare with `new` | `diff` shows that text and nothing else: the new script really characterizes the build it is given | `03-seen-failing.txt` |

### Isolation

| # | Criterion | Command | Expected | Evidence |
|---|---|---|---|---|
| V4 | No local password file | `test ! -e MotorcycleRental/.env` in the worktree, then a run. Then the same with a decoy `.env` holding two wrong passwords, removed after. `grep -n "\.env" run.sh` | Both runs end with 0 and record the same four files; `grep` finds nothing | `04-no-password-file.txt` |
| V5 | Development stack stopped, without stopping it | A script named `docker`, in a temporary folder put first in `PATH`, writes each command to a file and answers "No such container" with exit 1 to any that holds `motorcycle_rental`; everything else goes to the real `docker`. During the run, `Get-NetTCPConnection -OwningProcess <API, worker>`, repeated. `grep -nE "motorcycle_rental|localhost|5432:|5672:|5067" run.sh` | The run ends with 0 and the same four files. No command in the file names the stack, or acts on containers without the name or label of the run. No connection to 5432, 5672 or 15672 of the host. `grep` finds no name of a container, volume or database of the developer. **Not seen live**: the run with the stack really stopped. `result.md` says so; if the stack happens to be already stopped when the work starts, one run then is the live proof, and nobody starts it for this | `05-stack-not-seen.txt` |
| V6 | Development stack running, with data | Before and after V1, V7 and V9 to V13: `docker inspect` of the two containers (`.Id`, `.State.Running`, `.State.StartedAt`, `.RestartCount`); the digest `docker exec motorcycle_rental_db pg_dump -U postgres --data-only motorcycle_rental_dev \| grep -vE '^\\(un)?restrict' \| sha256sum`; the counts of rows of the tables, in a session with `default_transaction_read_only=on`; `rabbitmqctl -q list_queues name messages`. `docker events` for the interval, only `stop`, `kill`, `die`, `restart`, `destroy` and `pause`, for the two containers | Same ids, still running, same start, same digest, counts and queues, no event. The counts are not all zero: if they are, the criterion "holding data" is not proved and `result.md` says it. If the development API or worker is running, a difference may be theirs: note it before | `06-development-stack.txt` |
| V7 | Two at once | Two runs started together, names `a` and `b`, one `OUT_DIR` | Both exit 0; `RUN`, the ports of the containers and the port of the API all differ; the four files of `a`, `b` and `new` are the same; nothing left of either. One of them ending first does not disturb the other | `07-two-at-once.txt` |
| V8 | Ports | While a run is going on: `docker inspect --format '{{json .NetworkSettings.Ports}}'` of the two containers; `Get-NetTCPConnection -State Listen` for the process of the API; the same for the second start of the API | Every `HostIp` is `127.0.0.1`; 15672 and the other ports of the image have no host port; the API listens only at `127.0.0.1`, on a different port of the system each time | `08-ports.txt` |
| V9 | Secrets | While a run is going on, from outside: read the two passwords into variables with `docker inspect` (never printed). After it, `grep -cF` for each in the output of the script, the four files, the logs `.api-*` and `.worker-*`, `docker logs` of the two containers (saved during the run) and the commands noted by V5. During it, the command lines of the processes `docker`, `dotnet` and `node`. A second run has other passwords. `git diff origin/main` read | Every count is 0; no command line holds a value; the passwords of the two runs differ (told only as "different") | `09-secrets.txt`, with counts only |

### Failures

Each is seen live, with `RUN`, the exit code, the last message, the list of files in `OUT_DIR` and "nothing left". For all: exit code not 0, none of the four files, and also when files of the same name existed before.

| # | What happens | How it is provoked, from outside | Expected |
|---|---|---|---|
| V10a | The database does not become ready | A loop outside looks for the container by label and, as soon as it exists, `docker pause` | Ends at the limit of 60 s, plus at most one command and the removal; "the database was not ready in 60 s"; the paused container is removed |
| V10b | The broker does not become ready | The same, on the broker | The same, at 120 s, naming the broker |
| V10c | The container stops while it is waited for | `docker kill` on it, before it is ready | Ends at once, not at the limit: "the database stopped" |
| V11a | It fails before anything is started | `run.sh net99.0 x`; a run with no argument; a `docker` in `PATH` that answers an error | A message for each; no container was ever created |
| V11b | It fails half way: the database goes | `docker kill` on the database of the run once the log of the API shows the first requests | The scenario may end with 0, because an answer 500 is an answer; the check of step 8 stops the run: nothing is recorded |
| V11c | It fails half way: a process goes | `taskkill //F` on the worker of the run, found by its command line; in another run, on the API | "the worker stopped", "the API stopped"; nothing recorded |
| V11d | It fails in the last part | `docker kill` on the database during the 90 s of the start with no broker | The last query fails and stops the run; the files of the first part, already ready, are not recorded either |
| V12a | Ctrl+C with a real console | `ctrl-c.ps1`, below, in three runs: while the broker is waited for; with the API and the worker up; in the 90 s | Exit 130, no file, nothing left. The message comes after the command in the foreground ends |
| V12b | Interruption by signal | `set -m; bash run.sh ... & ; kill -INT -- -$!`, and once with `-TERM` | 130 and 143, the same end |
| V12c | Ctrl+C again during the removal | A second event as soon as the first is taken | The removal goes to its end; nothing left |
| V13a | A creation whose answer is lost | The `docker` of V5 passes `run` to the real one and then answers an error | The run fails and the container that was created is removed: it is found by label |
| V13b | A Docker command that does not end | The same `docker` sleeps 600 s at the first `exec` | Cut at 60 s and the run fails by the limit of the wait |
| V13c | The removal fails | The same `docker` refuses `rm` once; in another run, always | Once: tried again, nothing left. Always: exit code not 0, a message with the name of the run and the command to use; that command, given to the real `docker`, removes it. If the run was good, the four files stay and the message says so |

Evidence: `10-not-ready.txt`, `11-half-way.txt`, `12-interrupted.txt`, `13-docker-fails.txt`.

### How a Ctrl+C is reproduced, and what is not the same

There is no keyboard in an automated shell, and two easy ways prove nothing: `kill -INT <pid>` reaches only bash, and a script started with `&` in a shell without job control starts with the signal ignored, which bash does not let a trap undo.

- **V12a, the closest.** `ctrl-c.ps1` starts `usr\bin\bash.exe` of Git with `Start-Process -WindowStyle Hidden`, which gives it a console of its own, and `exec bash run.sh ...` with its output to a file. When the moment comes it leaves its own console, attaches to that one (`AttachConsole`), ignores the event for itself and calls `GenerateConsoleCtrlEvent(CTRL_C_EVENT, 0)`. That is what Windows gives to every process of a console, native ones (`node`, `dotnet`, `docker`) included. It must first call `SetConsoleCtrlHandler(NULL, FALSE)`, because a process can inherit "ignore Ctrl+C" from the shell of the agent. Only functions of Windows, called with `Add-Type`: no new dependency. Never send the event while attached to the console of the session.
- **V12b, the signal.** `set -m` gives the script a process group of its own with the signal not ignored, and `kill -INT -- -<group>` is what the terminal of Git Bash does on the key for the processes of MSYS.
- **Not the same as the key.** Neither presses it: the path from the keyboard to the terminal window (mintty) is not walked, and V12b does not reach native programs as a terminal does. `result.md` says which of the two was seen for each moment. If V12a cannot be made to work after three tries, V12b is the proof and the difference is written in `result.md` and in PA-74.

### Documents and records

| # | What | Check |
|---|---|---|
| V14 | `bash -n docs/issues/004-dotnet10/run.sh`; `git diff --stat origin/main -- docs/issues/004-dotnet10` | No error; only `run.sh` changed, so the scenario is the same |
| V15 | The suite: `dotnet test MotorcycleRental/MotorcycleRental.sln` | 548 unit and 524 integration, or the number of `main` at that moment; saved |
| V16 | The command of the guide, copied from the page and run as written | Ends with 0; the files it leaves in the default folder are not committed |
| V17 | `docs/guide/testing.md`. The row of the command: needs Docker and a build, no `.env` and no stack; it no longer drops the development database; how to compare; the command for what a killed run leaves. The hurdle of the empty file goes away (it is what the script now does). The hurdle of the password of the volume (#158) stays for the API and loses the characterization. The hurdle of `localhost` (#267) stays: it is about any client. The ones about building first, midnight, the masked name and what a golden master does not prove stay. PA-65: closed by #277, in `docs/roadmap-andamento.md` | `grep -n "characterization" docs/guide/testing.md`, each line read against the script |
| V18 | Observations of #276, a commit of its own. **Corrected**: section T51 names pull request #286 and its review, approved with no return, and its session (no .NET test added, 548 and 524; Node from 50 to 94). `CLAUDE.md`: "with no page given, it reads `README.md`, `CLAUDE.md`, `docs/`, its guides and ADRs". `docs/guide/testing.md`: the row of the steps of the pipeline names the Node steps, and that locally the base of the roadmap is `git show origin/main:docs/roadmap.html`, not `HEAD^1`. `docs/guide/cloud.md`: `roadmap.yml` was run by hand on 2026-12-29, after the merge. **Only recorded**, in T51: an option written wrong is ignored by `check-roadmap.mjs` and it exits 0; no test proves that the token reaches the reading; taking `base.closed` out of `touchedBy` fails no test; a milestone not named "Milestone N" would print "Milestone NaN"; a pull request that does not exist gives "not compared" and exit 0 (PA-70); a pull request from a fork and the schedule were not proved | `git show --stat` of the commit: those four files and nothing else; the corrected sentences read against `ci.yml` and `roadmap.yml` |
| V19 | Records: `result.md` (criterion by criterion, what was seen live and what was not, the public URL shows nothing of this change); T52 or the next free id, with its section and the row of #277, in `docs/roadmap-andamento.md`; #277 closed in `docs/roadmap.md` and `docs/roadmap.html`. D158 in `docs/milestones.md`: the characterization brings its own database and broker, with the images read from the Compose file. PA-74 only if something stays unproved: the stack really stopped, and the key itself. No risk is added: no defect of the product was found, so RK-46 is not used unless that changes | `node docs/tools/check-plan.mjs docs/issues/277-characterization-containers/plan.md`; `node docs/tools/check-artifacts.mjs`; `node docs/tools/check-roadmap.mjs`; `node docs/issues/001-diagnosis/check-references.mjs`; `git ls-files -z '*.test.mjs' \| xargs -0 node --test`: 0 problems each |
| V20 | The pull request: `Closes #277`, checks green | `gh pr checks <n> --watch` |

## Not confirmed

Not read in the code of this repository; each is settled by the line named.

1. Docker Desktop on Windows accepts `-p 127.0.0.1::5432`, chooses a free port and publishes it only there (V8).
2. `docker rm --force --volumes` removes a paused container and the anonymous volumes of both images (V10a, V10b, nothing left).
3. `docker exec` on a paused container fails or waits; the design accepts both (V10a).
4. RabbitMQ creates its default user before it accepts connections; if not, the worker stops at its start and the run fails with "the worker stopped" (V7).
5. `--contentRoot` moves the settings folder of both hosts without changing the current folder. If not, the API starts with neither migrations nor Swagger and V1 fails loudly. The way out is to start in the folder of the project, as today.
6. The API writes "Now listening on: http://127.0.0.1:<port>" with port 0, through Serilog (V1). The way out is a port asked to the system by Node just before the start, tried again when it was taken.
7. In Git Bash, `jobs -p` inside a trap still lists the processes, `/proc/<pid>/winpid` gives the one of `dotnet.exe`, and `timeout --foreground` ends a native program (V11, V12, V13b).
8. A console event sent to a hidden console reaches bash of MSYS as `SIGINT` and runs the trap (V12a).
9. Whether the development stack is running and holds data at the moment of the work: this plan was written without a shell (V6).
