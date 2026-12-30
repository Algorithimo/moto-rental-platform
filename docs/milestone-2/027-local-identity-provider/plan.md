# Plan of #27: local identity provider in Compose

Approach: verification

The deliverable is a service of the local stack, its versioned settings and a documented command. No code of the platform changes, so there are no scenarios and no unit tests; each failure is a line of the verification list.

## Practice

**Smoke test**, as the issue names: `MotorcycleRental/smoke-test.sh`, which the pipeline already runs, also gets a token for each test person and reads the role in it. Two additions:

- a check of the realm file that needs no container (`check-realm.sh`, next to `check-ports.sh`), because [ADR 0003](../../adr/0003-identity-provider.md) found mistakes that Keycloak accepts in silence;
- failures made on purpose, once, on a throwaway copy of the stack. A smoke test is worth what it can fail on (#11).

## Alternatives considered

| Subject | Chosen | Not chosen, and why |
|---|---|---|
| Practice | Smoke test | Integration tests with Keycloak in a container: they belong to #28, when the API reads a token. Unit tests: there is no logic of the platform to test |
| Where the accounts live | A database `keycloak`, with a role of its own, in the PostgreSQL server of the stack: same volume as the drivers | **A volume of its own with the file of Keycloak**: two lines and no work on the database, but two stores. With only the database running, which is how the machine is used for development, a prune of unused volumes would erase the accounts and leave the drivers: the last row of the failure table of the ADR. It is the fallback if V4 fails. **Nothing kept** (the default): each new container loses the accounts |
| Who creates that database | A service that runs once at each `up` and creates what is missing | `docker-entrypoint-initdb.d`: it runs only on an empty volume, so whoever has the stack would need hand work. The health check of `postgres`: hides a change in a question, and changing that service recreates the container of the database |
| Passwords of the test people | Made by `init-env.sh` | Written in the realm file: see "Decisions for the owner" |
| The documented command | A script, `get-token.sh` | A `curl` line to copy: it would put the password in the command line or in the history |
| Keycloak in the default start | Yes | A Compose profile: the first criterion says `docker compose up` |

## Decisions for the owner

None of these is confirmed: they were asked and not answered. The recommended option was taken in the work, and no page may say that the owner confirmed it. **A change is cheapest before the merge**: the realm file is read only when the realm does not exist, so afterwards it reaches only a stack whose data was erased (PA-89).

| # | Question | Followed here | Cost of the other choice |
|---|---|---|---|
| 1 | The criterion says "Test credentials live only in the versioned seed file"; question 12 of the threat model asks for no versioned credential, and the repository is public | The versioned file names the people and their roles and shows that they are for tests; `init-env.sh` makes the passwords | Two values in the realm file; two lines less in each of `init-env.sh`, `.env.example` and the Compose file; `get-token.sh` reads the realm file; one check of `check-realm.sh` goes; perhaps one exception in `.gitleaks.toml`; TM-44 becomes accepted, by decision of the owner, and not treated |
| 2 | D183: who signs up becomes `driver`, and nobody becomes `admin` by it | As written | One line of the realm file (`composites`) |
| 3 | PA-87: a lost role lasts until the token ends, about five minutes | As written | One number of the realm file (`accessTokenLifespan`); asking the provider at each request is #28 |
| 4 | D183: the password grant, for a client that exists only on the machine | As written | The client `moto-rental-cli` and `get-token.sh` go, and the second criterion then needs a browser |

`result.md` says of the third criterion: "**Met in part.** The test people live only in the versioned file and are marked as test values. Their passwords are not in it: they are random, in a file of the machine that git ignores. This is the option ADR 0003 recommends, taken in the work; the owner has not answered (PA-94)."

## What is built

All in `MotorcycleRental/`. Nothing in `.github/` or `infra/`, which the owner did not authorise for this issue, and nothing in `src/`.

### The realm file: `keycloak/import/moto-rental-realm.json`

It starts from [the file that worked](../026-identity-provider/evidence/token-check/moto-rental-realm.json), and the table "What the realm file needs" of the ADR is followed row by row. What changes:

- the people are `admin@example.test`, "Test Administrator", and `driver@example.test`, "Test Driver" (`.test` is reserved for tests and belongs to nobody); the display name of the realm says "local, test accounts". JSON has no comments, so the mark is in the values;
- the passwords are `${TEST_ADMIN_PASSWORD}` and `${TEST_DRIVER_PASSWORD}`;
- `moto-rental-web` returns to `http://localhost:4200/*` (the front end, #31), `http://localhost:8080/swagger/oauth2-redirect.html` and `http://localhost:5067/swagger/oauth2-redirect.html` (Swagger, #28), with those three origins in `webOrigins`. #32 narrows the first when its return address exists. The addresses match exactly, so Swagger opened at `127.0.0.1:8080` cannot sign in: the README gives `localhost`. `https://localhost:7231` (`launchSettings.json`) stays out: it is only in the profile `https`, and the documented `dotnet run` takes the first one, `http`;
- no realm attribute `frontendUrl`: it would override `KC_HOSTNAME` and change the issuer.

### The Compose file

Two services **after `worker`**, so that no line cited by other pages moves.

`keycloak-db` runs once and ends:

- image `"postgres:16-alpine"`, **in quotes, with a comment that says why**: `docs/issues/004-dotnet10/run.sh` and `docs/milestone-1/281-pages-match-code/run-guide.sh` look for the line `image: postgres:`, and the first refuses to find two;
- waits for `postgres` healthy, then runs `psql` over `keycloak/database.sql`, stopping at the first error, with a limit for the connection (10 s) and for each command (30 s);
- `tmpfs` over the data folder of the image, so that it leaves no anonymous volume.

`keycloak/database.sql` can be run again: it creates the role `keycloak` if it is missing, sets its password from the variable every time, and creates the database `keycloak`, owned by it, if it is missing, from `template0` (a session open on `template1` does not block that). It reads no table of the platform. The password is read from the environment inside `psql` (`\getenv`), never written in a command line. `\getenv` says nothing when the variable is missing, so the Compose file refuses a missing or empty one first (`:?`). No `--single-transaction`: `CREATE DATABASE` does not run inside a transaction.

`keycloak`:

| Setting | Value | Why |
|---|---|---|
| Image | `quay.io/keycloak/keycloak:26.8.4` | The version of the ADR, pinned |
| Command | `start-dev --import-realm` | As in the check of the ADR. Local only. In this mode nothing listens before the import ends; with `start` the endpoints open while it runs, and the health check would have to be looked at again |
| Port | `127.0.0.1:8180:8080` | Loopback only; `check-ports.sh` covers it with no change. The port of the health and metrics is not published |
| `KC_HOSTNAME`, `KC_HOSTNAME_BACKCHANNEL_DYNAMIC` | `http://localhost:8180`, `true` | One issuer for everybody, and internal addresses for who asks from inside |
| Database | `KC_DB=postgres`, address, user `keycloak`, password; `KC_DB_POOL_MAX_SIZE=10` | The server is shared with the API and the worker; the default pool could take all its connections |
| Administration | User `admin`, `KEYCLOAK_ADMIN_PASSWORD` | The console is at `http://localhost:8180/admin`. The variable is read only when the realm `master` does not exist: a new value in `.env` changes nothing on a volume that exists |
| Import | `./keycloak/import`, read only | A folder: a single file that is missing would be created by Docker as a folder |
| `depends_on` | `keycloak-db`, `service_completed_successfully` | No start with no database |
| Memory | Limit of 1 GB | What the check of the ADR used |
| Health check | `bash` opens `127.0.0.1:8080`, asks `/realms/moto-rental` and wants the status 200. Every 5 s, limit 5 s, start period 180 s, 5 retries | The image has `bash`, no `grep` and no `sed`, and probably no `curl`: the check uses only what is built into `bash`. Asking for the realm, and not for the general health, is what catches a file that was ignored |
| Restart policy | None | A wrong file ends the container instead of going round. `--wait` then fails, after the other services have settled. `up` has no time limit of its own: the health check and the limits of `keycloak-db` are what end it |

Network: `motorcycle_rental_network` only. The client agent is in another one and does not reach Keycloak; its `run.sh` names the services it starts, so it does not start Keycloak, and it already calls `init-env.sh`. When #28 closes the API, the agent needs a token: that is for #28.

The API does not wait for Keycloak and does not know it: that is #28.

### `init-env.sh`: whoever already has a `.env`

Today it stops when the file exists. After: it writes only the names that are missing or empty, keeps every other line as it is, and prints the **names** it added. Four new names: `KEYCLOAK_ADMIN_PASSWORD`, `KEYCLOAK_DB_PASSWORD`, `TEST_ADMIN_PASSWORD`, `TEST_DRIVER_PASSWORD`; the values are letters and digits, which the replacement in the realm file needs. It writes to a temporary file beside it (`.env.XXXXXX`, which git ignores) and renames it at the end, so a run that is interrupted leaves the old file whole.

Who does not run it gets, from every `docker compose` command, `run "bash init-env.sh" in this folder first`, as for the other passwords today. Nothing is stopped or changed. After running it, the same `up` works: the containers of the database, the broker and the API do not change, and the accounts are created in the volume that exists.

### `get-token.sh`

`bash get-token.sh admin|driver` prints the access token and nothing else; with `--claims`, the decoded content instead. For use: `TOKEN=$(bash get-token.sh admin)`.

- The password is read from `.env` and goes to `curl` by its standard input (`--data-urlencode "password@-"`), with no line break, which would be sent too; never as an argument. It is not printed and no file is written.
- It asks `http://127.0.0.1:8180` (`KEYCLOAK_URL` changes it): on Windows `localhost` costs 2 s for each connection. The issuer in the token is the same.
- `curl` has a limit of 10 s. On any failure it prints nothing on the standard output, says on the error output what happened and what to do, and ends with 1; with a wrong argument, the usage and 2.
- It needs only `bash`, `curl`, `sed` and `base64`, which Git Bash has.

### `check-realm.sh` and `smoke-test.sh`

`check-realm.sh` reads the realm file and the resolved Compose file with Node, as `check-ports.sh` does, and refuses:

1. a password of a person that is not exactly `${NAME}` (`${NAME:default}` would version a password, and `${A,B}` tries two names), or a client with a secret;
2. a `${NAME}` that the service `keycloak` does not receive: Keycloak leaves it as it is, and the password would be that public text;
3. a role of a person that the file does not declare (Keycloak would create it);
4. a default role that holds anything but `driver`;
5. a client with `fullScopeAllowed` on, the password grant in any client but `moto-rental-cli`, or a realm attribute `frontendUrl`.

`smoke-test.sh` calls it after `check-ports.sh`, starts `keycloak` with `api` and `worker`, and after the checks of today:

- gets a token for each person with `get-token.sh`, and wants `roles` equal to exactly `["admin"]` or `["driver"]`, `moto-rental-api` in `aud`, the issuer below, and 300 seconds of life;
- asks the discovery document from inside the network (with `wget`, in the container of the database) and wants the same issuer and a `jwks_uri` at `http://keycloak:8080`;
- on a failure, also prints the end of the log of `keycloak` and `keycloak-db`.

No token is printed: the scanner of the gate and the log of the pipeline are public.

### What #28 finds

| What | Value |
|---|---|
| Issuer, for everybody | `http://localhost:8180/realms/moto-rental` |
| API in a container: where the settings and keys are read | `http://keycloak:8080/realms/moto-rental/.well-known/openid-configuration`. The API gives this address and the issuer apart: the container does not reach `localhost:8180` |
| API run by the SDK | The same document at `http://127.0.0.1:8180`. Its `jwks_uri` follows the address that asked |
| Audience, claim of the roles | `moto-rental-api`, `roles` |
| To set | Plain `http` allowed, for the local stack only; whether `api` waits for `keycloak` |

## Failures: what each one answers and what is stored

Each row is seen in the verification list. "Client" is who runs the command or asks for a token; the API answers as today in all of them. "Fails" is an exit code other than 0; the exact one is written down when seen. Compose names the service in `service "keycloak-db" didn't complete successfully: exit N`, and the **container** in `container motorcycle_rental_keycloak exited (N)` and `... is unhealthy`.

| Mechanism | What happens | What the client receives | What is stored | Line |
|---|---|---|---|---|
| Variables | One is missing or empty | `docker compose` ends with an error and the sentence "run bash init-env.sh"; nothing starts or stops | Nothing changes | V6 |
| `init-env.sh` | Repeated, or its answer was lost | "kept as it is" | The same file, byte for byte | V7 |
| `init-env.sh` | Interrupted half way | The error of the shell; running it again completes | The old file, whole; perhaps a temporary file that git ignores | V7 |
| `keycloak-db` | The password of the volume is not the one of `.env` | `up --wait` fails and names `keycloak-db`; its log says the authentication failed. A Keycloak that was already running goes on. The API fails today for the same reason; the way out is in the testing guide | Nothing changes | V11 |
| `keycloak-db` | It waits and does not end | The limits of 10 s and 30 s end it: same answer as above | What was created before stays, and the next `up` goes on from there | V11 |
| `keycloak-db` | Repeated, stopped half way, or done and the `up` was interrupted | The next `up` ends with 0 | One role, one database, the same accounts | V8 |
| Realm file | A mistake that Keycloak refuses | `up --wait` fails, after the other services have settled, and names the container; its log has the line of the error | The empty tables of Keycloak; no realm and no administrator, because the import is one transaction. After the file is corrected, `up` creates all | V9 |
| Realm file | A name that Keycloak ignores (not `.json`) | `up --wait` fails, the container of Keycloak unhealthy, after about 3.5 minutes | The realm `master` only. After the correction, as above | V10 |
| Realm file | A mistake that Keycloak accepts | `check-realm.sh` ends with 1 and names it, before any image is built | Nothing | V5 |
| First start | The container is killed while it creates the tables, or while it reads the file | `up --wait` fails; the next one ends with 0 | Some or all of the tables, and no realm; after the next one, the whole realm and both people | V9 |
| Realm file | The realm already exists | `up` ends with 0 and the file is not read | The accounts and passwords of before (PA-89) | V8 |
| Accounts in PostgreSQL | The database stops while Keycloak runs | `get-token.sh` ends with 1 and a message; when the database is back, it gives a token with no other command | The accounts of before | V12 |
| Accounts in PostgreSQL | Both want connections | Both are served: Keycloak holds 10 at most | What each one asks | V12 |
| Keycloak | It is down | `get-token.sh`: "Keycloak does not answer", 1. The API registers a motorcycle as before | What the API was asked | V12 |
| Keycloak | It accepts the connection and never answers | `get-token.sh` ends after 10 s, with 1 and the same message | Nothing | V12 |
| Token | The answer was lost, or the command is repeated | Another token; the first works until it ends | One more session, which ends by itself | V3 |
| Passwords of the people and of the console | The one of `.env` is not the one of the account (`.env` was made again and the volume stayed) | `get-token.sh` says that the password was refused and that the one of the first start is the one that holds; 1. The console refuses the sign-in, and the README says the same | The account of before | V12 |
| `down --volumes` | It fails half way, or is repeated | The error of Docker; running it again ends it | Accounts and drivers are in one volume: both or none | V8 |

**If V9 shows that a start cut short does not recover**, which the source makes unlikely, `keycloak-db` erases the database `keycloak` and creates it again when it holds no realm, and that is seen working before the pull request.

## Working on this machine without touching what is there

`motorcycle_rental_db` and `motorcycle_rental_rabbitmq` are in use, and the owner may have another copy of the project running. Therefore:

- `MotorcycleRental/smoke-test.sh`, `client-agent/run.sh` and any `docker compose` command are **not run in the worktree or in the main checkout**, except `docker compose config`, which starts nothing. No `prune`, no `docker stop` by hand.
- Everything runs in a copy made by `evidence/local-copy.sh`: `git archive` of the branch into a new temporary folder, where the script changes, in the Compose file and the scripts, the container names (`i27_...`), the image names (or the build would replace the images of the machine), the published ports (each one plus 20000, also in `KC_HOSTNAME`) and the name of the Compose project (`i27`). It has its own `.env`, made there.
- The script stops with a message, having touched nothing, if a name or a port of the copy is taken. At the end, also after a failure, it removes the project `i27`, its volumes and its images, and compares the containers, volumes and networks of others before and after.
- Before starting, `docker stats --no-stream`: with less than 2 GB free for Docker, wait. A security scan running at the same time makes the times worthless: write them down with that note.

**Only the pipeline proves** the real file, with its names and ports, on a clean Linux machine: that Keycloak, which runs as user 1000, can read the folder there (the files need read permission for others), and how long it takes. `result.md` says so.

**Time in the pipeline.** The job has 15 minutes and cannot be changed here. This adds an image of 751 MB and one to two minutes. A start that hangs is ended by the health check in about 3.5 minutes, with the log printed, before the limit of the job; a download that hangs is ended only by the job, with no log. The time of the job before and after goes to `result.md`. **Above 10 minutes, stop** and tell the owner, because the way out is in `ci.yml`.

## Records in the same pull request

First bring `main` into the branch (#313 changes several of these pages) and **check that the numbers are free**: D186, D193, D194, PA-89, PA-94, RK-53, and the next T of the progress page.

| Page | Change |
|---|---|
| `docs/milestones.md` | **D186**: the versioned file names the test people, `init-env.sh` makes the passwords; taken in the work by the recommended option, not answered by the owner. **D193**: the accounts live in a database of their own in the PostgreSQL of the stack, created at each start if missing. **D194**: the issuer is `http://localhost:8180/realms/moto-rental` for everybody, and who is inside reads the keys at `http://keycloak:8080` |
| `docs/milestone-2/roadmap-andamento.md` | The T row; **PA-89**: a change of the realm file does not reach a stack that exists; chosen: say it, and the way is `down --volumes`, which also erases the drivers; other option: apply the file at each start, which would undo what was changed by hand; **PA-94**: the third criterion is met in part; chosen in the work, by the recommended option: random passwords outside the repository; other option: the passwords in the realm file; the owner has not answered. The observation of T58 about #27 gets where it was settled |
| `README.md`, in Portuguese | Table of technologies; the tree; what `init-env.sh` does when `.env` exists; address, console and users; the command for the token, with Git Bash; what `down --volumes` erases; memory and time; what the smoke test checks; Keycloak as optional in the part of the SDK. "Não tem autenticação" stays: the API still asks nobody |
| `.env.example`, `.dockerignore` | The four names with no value; `keycloak/` and the new scripts |
| `docs/threat-model.md` | TB-6 and TB-7: Keycloak exists locally (section 3, table and colour of the drawing in section 4, title of TB-7). TM-42 also covers it. **TM-44 treated**, with `check-realm.sh`. **TM-45 stays open**, now #28 alone, naming what #27 did. Section 6, "What is known": the answers to questions 2, 12 and 13. Section 7: TM-44 changes list. Section 9: 24 treated, 4 accepted, 28 open; the row of #27 goes |
| `docs/adr/0003-identity-provider.md` | One dated line at the end: what #27 settled and where. The record itself does not change |
| `docs/test-plan.md` | The sentence on demonstration users: how they are made and where the passwords are. `docs/requirements-specification.md`: no change, FR-30 stays "Planned" until #28 |
| `docs/architecture-target.md` | No change expected: it draws the published environment and already names Keycloak locally. Read it and say so |
| `docs/roadmap.html`, `docs/roadmap.md` | 27 in `SNAPSHOT.closed`; one line in the timeline |
| `CLAUDE.md` | State; the commands of `init-env.sh` and of the start; a new one for the token |
| `docs/guide/testing.md` | List of services; the smoke test; `check-realm.sh`. Hurdles: the quoted image; the realm that is not read again; what cost time |
| `docs/risk-analysis.md` | RK-53 only if the work finds a defect nobody foresaw. If used, the count of 39 changes here, in `CLAUDE.md` and in the threat model |

**Nothing announces a new Keycloak.** Dependabot has no security updates for images ([supported ecosystems](https://docs.github.com/en/code-security/dependabot/ecosystems-supported-by-dependabot/supported-ecosystems-and-repositories)), and its version updates are off here (D135). The version is read by hand at the end of each milestone, in the list of `docs/milestones.md`; #302, which audits the base images, is the natural place for a check, and `result.md` points to it. Observation only: the comment on the first line of `.github/dependabot.yml` lets one think that images are covered; that file is outside this issue.

## Order of work

1. The research is done (2026-12-29): "Settled by reading" and "Not confirmed", at the end.
2. `init-env.sh` (V6, V7), which needs no container.
3. The realm file and `check-realm.sh` (V5).
4. `local-copy.sh`, then the two services (V1, V4), then `get-token.sh` (V2, V3).
5. The smoke test, and the failures (V8 to V13).
6. `main` into the branch, the records, the checkers, the pull request, the pipeline (V14 to V17).

## Verification list

Outputs go to `evidence/`, with no password, no signed token and no path of the machine. "In the copy" is the folder of `local-copy.sh`.

| # | Proves | Check | Expected |
|---|---|---|---|
| V1 | Criterion 1 | In the copy, from nothing: `bash init-env.sh`, `docker compose up -d --build --wait`, `docker compose ps -a` | Exit 0; `keycloak` healthy, `keycloak-db` exited with 0; the time is written down |
| V2 | Criterion 2 | In the copy, in Git Bash: `bash get-token.sh admin --claims` and the same for `driver` | `roles` is exactly `["admin"]` and `["driver"]`; `aud` has `moto-rental-api`; `exp` less `iat` is 300; `iss` is the one of `KC_HOSTNAME` |
| V3 | The command keeps the password | `bash -x` is not used. While it waits (`docker compose pause keycloak`), the list of processes with their arguments; then its two outputs; `git status --porcelain --ignored`; a second run | The password is in none of them; no new file; two different tokens |
| V4 | `--wait` accepts a service that ends | Exit code of V1, and of a second `up -d --wait` | 0 and 0. If not, the fallback of "Alternatives considered" |
| V5 | Criterion 3, and what Keycloak accepts in silence | `bash check-realm.sh` on the real file; then changed copies, one for each refusal, `${NAME:default}`, `${A,B}` and `frontendUrl` included. `grep` of the realm file for the four values of `.env` | 0; then 1 with the reason, each time; nothing found |
| V6 | Who has a `.env` of today, and existing data | In the copy, the Compose file and `init-env.sh` of `main`: start, register a motorcycle and a driver. Then the new files: `up` with no `init-env.sh`; `init-env.sh`; `up -d --build --wait` | First, exit other than 0 with the sentence, and the containers still running. Then four names added and the three old lines identical. Then exit 0; the same container of the database; motorcycle and driver still answered by the API; both tokens |
| V7 | `init-env.sh` repeated and interrupted | Run twice and compare; one name with an empty value; no final line break; made to fail before the rename | Same file; the empty one gets a value; the last old line is not joined to the new one; the old file whole |
| V8 | Accounts live as long as the drivers | In the copy, note `sub` and the driver: `up` again; `down` and `up`; stop `keycloak-db` after the role and before the database, and `up`; `down --volumes` and `up` | The same `sub` and driver in the first three; in the last, no driver and another `sub` |
| V9 | A wrong realm file, and a start cut short | From nothing, with `uma_authorization` in the default role; correct and `up`. Twice more from nothing, `docker kill` of the container of the copy at the line "Initializing database schema", then at "Full model import requested"; `up` after each | Fails with `container i27_keycloak exited`, and "Unable to find composite realm role" in its log; after each `up`: 0, both tokens, a new sign-up gets `driver`, and the console accepts its password |
| V10 | A file that is ignored | From nothing, the realm file renamed to `.txt` | Fails with `container i27_keycloak is unhealthy`, in about 3.5 minutes; correct and `up`: 0 and both tokens |
| V11 | The database refuses or does not answer | Another password for the volume; then a command of `database.sql` held by a lock; the first one also with Keycloak already running | Fails naming `keycloak-db`, with the reason in its log, in less than a minute; the Keycloak that was running still gives tokens; correct and `up`: 0 |
| V12 | After the start | Stop and start `postgres`; stop `keycloak`; pause `keycloak`; another `TEST_DRIVER_PASSWORD` in `.env`; `pg_stat_activity` while 20 tokens are asked together | As in "Failures"; the API registers a motorcycle with Keycloak stopped; 10 connections of Keycloak at most |
| V13 | The smoke test passes and can fail | The one of the copy; then with the role of the driver changed to `admin` in the realm file, and with `KC_HOSTNAME` changed | `SMOKE TEST PASSED`; then 1 with the reason, twice; nothing of `i27` left |
| V14 | Loopback only (question 13) | `bash check-ports.sh`; in the copy, the port of Keycloak at the network address of the machine | One port more than before, 0; refused |
| V15 | One issuer | The discovery document asked by `localhost`, by `127.0.0.1` and from inside the network; the console opened in a browser, in the copy | The same `issuer` in the three; `jwks_uri` with the address of who asked; the console signs in |
| V16 | Nobody was disturbed | Lists of `local-copy.sh`, before and after; `git diff --stat origin/main -- .github infra MotorcycleRental/src` | The same containers, volumes and networks of others; no line changed there |
| V17 | The whole | The six checks of the pull request, with the time of "Container smoke test"; `check-artifacts.mjs`, `check-roadmap.mjs`, `check-references.mjs`, `check-plan.mjs` with this plan; `bash docs/issues/004-dotnet10/run.sh net10.0 after-27` after a build, with `OUT_DIR` in a temporary folder | Green, under 10 minutes; 0 problems and 0 broken; the characterization finds its image and ends with 0 |

## Not confirmed

Only running answers these.

| What the plan supposes | How it stands | Seen by |
|---|---|---|
| The exact exit code of a failed `up --wait` | Not found | V9 to V11 |
| A Keycloak that was running goes on when `keycloak-db` fails | Inferred | V11 |
| `/dev/tcp` works in the `bash` of the image | Not found | V1 |
| The next start recovers from a kill during the creation of the tables | Not covered by the reading | V9 |
| The issuer in the token of the password grant is `KC_HOSTNAME` | Inferred | V2 |
| The `curl` of Git Bash reads `password@-` as the documented one | Not run | V2, V3 |
| `statement_timeout` ends a `CREATE DATABASE` that waits | Inferred | V11 |
| 1 GB is enough with PostgreSQL as the database | The documentation asks for 750 MB at least; seen only with the file of Keycloak | V1 |
| `webOrigins` takes the three origins | Not answered | #28 |
| The user 1000 of the image reads the mounted folder on the runner | Not run | V17 |

## Settled by reading

Read in the source at the tag, or in the documentation, on 2026-12-29. Nothing was run, so the verification list still sees each one.

| What | Source |
|---|---|
| `up --wait` accepts a service that ends with 0 while the one that waits for it is in the same `up`; `up --wait keycloak-db` alone treats the end as an error, so nobody documents that command. This machine and the runner have 2.38.2 | docker/compose v2.38.2, `pkg/compose/start.go`, `getDependencyCondition` |
| Each `up` starts again the same container that had ended | docker/compose v2.38.2 |
| The `KC_DB` settings, and a pool of 100 by default | [All configuration](https://www.keycloak.org/server/all-config) |
| `master`, the realm and the first administrator are created in one transaction; the tables before it, outside. The administrator is created only when `master` does not exist | Keycloak 26.8.4, `KeycloakApplication.java`, `runBootstrap` |
| In `start-dev` nothing listens on 8080 before the import ends; a file that is not `.json` is ignored | Keycloak 26.8.4 |
| Issuer and authorization endpoint always at `KC_HOSTNAME`; token endpoint and `jwks_uri` at the address that asked; `frontendUrl` overrides | Keycloak 26.8.4, `HostnameV2Provider.java`, `OIDCWellKnownProvider.java` |
| A `${NAME}` with no variable stays as text | Keycloak 26.8.4, `StringPropertyReplacer.java` |
| `password@-` reads the standard input, line breaks included | Documentation of `curl` |
| `\getenv`, `\gexec`, `template0`, exit 3 on an SQL error with `ON_ERROR_STOP` | Documentation of PostgreSQL 16 |
| The entry point runs `psql` as given; the volume is `/var/lib/postgresql/data` | Image `postgres:16-alpine` |
| The return address of Swagger, `/swagger/oauth2-redirect.html` | Swashbuckle 10.3.1 |
