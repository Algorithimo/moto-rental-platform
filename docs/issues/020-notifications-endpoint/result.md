# Issue #20: result

## What was done

`GET /api/admin/notifications`: the stored notifications, newest first, in pages, with the total. Each item has the data of the motorcycle that the event kept.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| An integration test registers a cutoff-year motorcycle and finds the notification through the endpoint | Met | `NotificationEndpointWithBrokerTests`, with the real broker and the host of the worker |
| Verified at the public URL after the pipeline deploys it | **Open** | There is no deploy yet (#16, #17). The issue stays open until then |

Suite: 162 unit and 67 integration. The characterization gained the route and nothing else changed (`evidence/01-verification.txt`).

## How the work was done, and what the review found

An agent wrote the code and the tests in a copy of the repository. The orchestrator read the whole diff, rebased it on #19, ran the suite, inverted the order of the query on purpose (two tests failed) and ran the characterization after a clean build. Nothing was changed in the code.

## For the owner (nothing changed)

- A value that is not a number (`?page=abc`) is refused by the framework before the validator, in the framework's own error shape and not in the one of the API. It belongs to #132 (one error shape).
- The list is ordered by the creation time, which has no index. With the volume of a demonstration it does not matter; it is a point for #138 (response time).
- An unexpected failure answers 400, as in the other services (also #132).
- Use case UC-05 is "Partial": the screen is #34.
