# Review of the table "Read before you start"

First round, on eda6fcd: rejected. Each row of the guides was read against the table.

| Task | What it needs | Before | After |
|---|---|---|---|
| Change the pipeline | the steps run locally and the smoke test of the image, in the guide of the tests | only the guide of the cloud named | both named |
| Close a milestone | the session of the client agent | named only for who already runs the client agent | "closes a milestone" |
| Change a checker, the planner or its guard | their tests, in the guide of the pages | not named | named |
| Add or update a package, add a project | the rule of the major versions; the packages a host declares | not named | both guides named |
| Any task that pipes the output of a test | an exit code is hidden by a pipe | in the guide of the cloud | in `CLAUDE.md` |
| Any task after a shutdown | broken output and index | in the guide of the tests | in `CLAUDE.md` |

Also changed, noted by the review as weaker: a value that starts with a slash went back to `CLAUDE.md`; "is checked at the public URL", "runs the API, the worker" and "checks code written by an agent" entered the table.
