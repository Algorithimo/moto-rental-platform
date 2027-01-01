# Result of #43: follow one rental end to end

## What was done

- `MotorcycleRental/follow.sh <id>`: the traces of a rental or of a motorcycle, found in the logs of the API and of the worker, in the order of time, with their addresses in the dashboard. It is the saved query the issue asks for.
- [The how-to](../../follow-a-rental.md): the steps, what a reader finds, the limits and the basic metrics.
- `/health/charges` says `unconfirmed` and `oldestUnconfirmedAgeSeconds` (PA-131). `AcceptedAt` keeps the first acceptance (D278).

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| A reader can follow the documented steps and reach the trace of an operation they just performed | Met | On a disposable copy of the local stack: the operations ([flow.txt](evidence/flow.txt)), the script ([follow.txt](evidence/follow.txt)) and the sign-in and the opening of the addresses ([dashboard.txt](evidence/dashboard.txt)). The request of a charge is not an operation of the reader, and its trace is found by the time, not by the id (PA-142) |
| The screenshot comes from a real run of the local Compose stack | Met | [c2-return-trace.png](evidence/c2-return-trace.png), taken by [pictures.mjs](evidence/pictures.mjs) |

The names of the metrics of the how-to are the ones the dashboard showed for each process ([dashboard.txt](evidence/dashboard.txt)).

## Checks

- [check-follow.sh](evidence/check-follow.sh): the script with no stack; it failed when the order of the sort was changed on purpose.
- The suite: 887 unit and 891 integration tests pass ([suite.txt](evidence/suite.txt)); before, 887 and 889. Build with `-warnaserror` and `dotnet format` ([build.txt](evidence/build.txt)).
- The new tests of `/health/charges` were seen red: with no fields, with a filter that forgot the state of the charge, and with `AcceptedAt` rewritten.
- The copy of the stack was removed and what belongs to others stayed the same ([remove.txt](evidence/remove.txt)).

## What differs from the plan

Nothing. Of the task: the line of the worker about a charge has no trace id, which was expected from reading the code and confirmed on the stack, and is said in the how-to and in PA-142.

## Not checked

- The characterization (`docs/issues/004-dotnet10/run.sh`) was not run.
- `follow.sh` was run with the bash of Git on Windows only.
- Step 3 of the how-to was done with the token made for the disposable copy: no `.env` was opened by hand or by a script of the proof (`init-env.sh` and `docker compose` read the one of the copy by themselves). The search of a refused confirmation (`grep "was refused"`) was read in the code and not run.
- No automatic search for personal data in the dashboard (it waits for the owner since #41). #43 adds no attribute to a trace.
- The smoke test runs in the pipeline, not here.

## What was learned about the practice

A how-to has one reader with one goal, and that decided what went out: why a trace is as it is stayed in the decision records, linked and not repeated. Running each step as the reader showed what the page had to say and the code did not tell: a rental is several traces, each read is one more, and the charge has no address.
