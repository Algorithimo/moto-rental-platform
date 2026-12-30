# Result of #27: local identity provider in Compose

Keycloak 26.8.4 is a service of `MotorcycleRental/docker-compose.yml`, with a versioned realm (two clients, two roles, two test people), a script that gives a token of each person, and a smoke test that reads the role in it. The API does not read a token yet: that is #28.

## Acceptance criteria

| Criterion | State | Evidence |
|---|---|---|
| `docker compose up` yields a provider with both test users | Met | [01](evidence/01-up.txt): exit 0; [02](evidence/02-tokens.txt): both sign in |
| A documented command returns an access token carrying the role claim | Met | `bash get-token.sh admin` in the README; [02](evidence/02-tokens.txt): `roles` is `["admin"]` and `["driver"]` |
| Test credentials live only in the versioned seed file and are marked as test values | **Met in part** | The test people live only in the versioned file and are marked as test values. Their passwords are not in it: they are random, in a file of the machine that git ignores. This is the option ADR 0003 recommends, taken in the work; the owner has not answered (D186, PA-94) |

## Verification

All but V17 ran in a copy with its own names, ports and data ([local-copy.sh](evidence/local-copy.sh), [checks.sh](evidence/checks.sh)).

| # | Result | Evidence |
|---|---|---|
| V1 | Passed: exit 0, `keycloak` healthy, `keycloak-db` ended with 0. The images were already on the machine and the build was in the cache | [01](evidence/01-up.txt) |
| V2 | Passed | [02](evidence/02-tokens.txt) |
| V3 | Passed: the password is in no command line, no output and no new file | [03](evidence/03-command.txt) |
| V4 | Passed: a second `up --wait` also ends with 0 | [01](evidence/01-up.txt) |
| V5 | Passed: 11 changed files, each refused with its reason | [05](evidence/05-realm-file.txt) |
| V6 | Passed, with one change from the plan: the broker is created again (below) | [06](evidence/06-existing-stack.txt) |
| V7 | Passed | [07](evidence/07-init-env.txt) |
| V8 | Passed. The case "stopped after the role and before the database" starts from nothing, so there is no earlier account to compare | [08](evidence/08-accounts.txt) |
| V9 | Passed: a start killed twice, at the tables and at the import, recovers with the next `up` | [09](evidence/09-wrong-file-and-kill.txt) |
| V10 | **Different from the plan**: after the file is corrected, `up` alone is not enough (below) | [10](evidence/10-ignored-file.txt) |
| V11 | Passed; the password of Keycloak is not in the log of the database | [11](evidence/11-database-refuses.txt) |
| V12 | Passed | [12](evidence/12-after-the-start.txt) |
| V13 | Passed, and failed twice on purpose with the reason | [13](evidence/13-smoke-test.txt) |
| V14 | Passed | [14](evidence/14-loopback.txt) |
| V15 | Passed: one issuer in the three places; the console signed in, in a browser | [15](evidence/15-issuer.txt), [console](evidence/15-console.jpg) |
| V16 | Passed: no container, volume or network of others changed; no line in `.github/`, `infra/` or `src/` | [16](evidence/16-others.txt) |
| V17 | In part: the checkers and their tests pass. The characterization was not run (the evidence says why); the script still finds one line for each image it reads. The six checks of pull request 316 pass; "Container smoke test" took 1 min 51 s, against 1 min 15 s in the last run of `main` before it. There the images are pulled and the user of the image reads the mounted folder | [17](evidence/17-checkers.txt) |

## What differs from the plan

- **A defect that was already there: the worker stopped at the start.** In the checks the worker was found stopped after `up` had ended with 0, once with the files of `main`, with no Keycloak in them. The health check of the broker was `ping`, which answers when the process runs; the port was refused for ten seconds or more after it, in 5 starts of 5 ([18](evidence/18-broker-health.txt)). The worker gives up at the first refused connection, by design. With one more heavy container at the start the smoke test could fail for this reason, so it is fixed here: the check asks for the port, with a start period, and with it the port was open in 5 of 5. **In a stack that exists, the next `up` creates the container of the broker again.** Its named volume stays, but RabbitMQ keeps its data by host name, which a new container changes, so a message still in a queue at that moment is not seen any more, as with any `down` and `up`. Risk RK-53 was added.
- **A realm file that Keycloak ignored.** The container goes on running, unhealthy, and `up` leaves a running container alone, so correcting the file is not enough: `docker compose restart keycloak` is needed. It is in the testing guide.
- **A wrong password answers 400 and not 401.** `get-token.sh` reads the reason in the answer, not the status.
- **What is stored when an ignored file fails** and the exit codes, which the plan left open: a failed `up --wait` ends with 1; `keycloak-db` ends with 2 when it cannot connect and with 3 on a failed command.
- The image has `grep` and `sed`, which the plan said it had not. The health check still uses `bash` alone.
- One check more than the plan: a person signs up in the page of Keycloak through the client of the front end and returns to the address of Swagger, with `driver` alone. It also shows that the three web origins are accepted.
- `.gitleaks.toml` has one more exception, not in the plan: in one file of evidence, the word "Keycloak" after the name of a variable was taken for a password. The commit had already been pushed, and the scanner reads every commit. The exception holds for that file and that word alone.
- The numbers D184, D185 and PA-88 were taken by #313, D187 to D189, PA-90 and PA-91 by #84, and D190 to D192, PA-92 and PA-93 by #85. This work uses D186, D193, D194, PA-89, PA-94, T60 and RK-53.
- **`docs/architecture.md` entered `main` after the plan was written** (#84). It now has Keycloak as an existing part: the drawing and the table of section 2, the services of section 3, sections 4, 8 and 9, and the count of services (9). Its check has 0 differences ([19](evidence/19-architecture.txt)).
- **`docs/system-use-cases.md` also entered `main` after the plan** (#85). SUC-01 no longer calls planned what the provider does today: the account, the sign-in, the sign-up with the role driver, the refusal. What the API (#28) and the application (#32) do stays planned. Its check has 0 differences ([20](evidence/20-system-use-cases.txt)).
- `docs/requirements-specification.md` and `docs/architecture-target.md` were read and need no change: FR-30 stays planned until #28, and the target page already names Keycloak for local use.

## Left open

- For the owner: D186 with PA-94, and D183 and PA-87, still waiting from #26. The cost of each other answer is in the [plan](plan.md), under "Decisions for the owner". A change is cheapest before the merge.
- PA-89: a change of the realm file does not reach a stack that exists.
- Nothing announces a new version of Keycloak: Dependabot has no security updates for images, seen in its [list of ecosystems](https://docs.github.com/en/code-security/dependabot/ecosystems-supported-by-dependabot/supported-ecosystems-and-repositories) on 2026-12-29. It is read by hand at the end of each milestone; #302 is the place for a check.
- For #28: the table "What #28 finds" of the plan holds, seen in V2 and V15. The client agent has no token yet.

## What was learned about the practice

The smoke test proves what it asks and no more: `up --wait` ended with 0 with the worker stopped, and only looking at the list of containers showed it. Making each failure happen on purpose found four things that reading had not: the status of a wrong password, the running container that `up` leaves alone, the broker called healthy too soon, and what a changed password of the database looks like.
