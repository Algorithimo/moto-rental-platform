# Issue #181: result

## What was done

- The four generic sentences are gone. Each was traced to its causes by reading the code of `main` and by a test against the real database; there are six causes, all answered 409 as before:

| Cause | Before | Now |
|---|---|---|
| The identifier of a driver is already used (in sequence, or twelve sign-ups together) | An error occurred while creating the driver | Identifier already exists |
| The driver was removed while the photo of the licence was saved | An error occurred while updating the CNH image | The driver was changed or deleted by another request. Read it again and repeat the operation |
| The motorcycle was deleted while its plate was saved | An error occurred while updating the plate | The motorcycle was changed or deleted by another request. Read it again and repeat the operation |
| Another request deleted the motorcycle first, or the answer of the delete was lost and the retry found nothing | An error occurred while deleting the motorcycle | the same sentence of the motorcycle |

- Only texts and comments changed in the production code: no status code, kind or shape.
- Two causes written in the old comments were false and are now held by tests as what they are: a rental returned while the photo is saved, and two plate changes on a motorcycle with history, both answer 200.
- A guard reads the compiled strings of the five projects and admits "An error occurred" only in the sentence of the answer 500 (`Architecture/RefusalSentencesTests`).

## Proof

| Criterion | Proof |
|---|---|
| None of the four sentences is answered by the API | The guard; the reviewer put a sentence back in three projects, interpolated and concatenated, and it failed each time; the orchestrator put one back and the guard failed |
| Each cause has a test named after its scenario | `RefusalSentenceTests` (six), `ConcurrencyTests.One_identifier_signed_up_many_times_...`, `ErrorStatusTests`; reds in `evidence/01-red.txt`; five runs in a row with no failure (`evidence/04-five-runs.txt`) |
| Verified at the public URL | `evidence/07-public-url.txt`, after the deploy: the repeated identifier, the one cause a client can produce alone |

Whole suite, run by the orchestrator: 339 unit and 247 integration pass (baseline 338 and 240). Characterization identical to `main`; its scenario walks none of the six causes, so the tests hold the sentences.

## Review

Approved at the first reading. After it, at the request of the orchestrator, the sentence "was changed by another request" became "was changed or deleted by another request": in every cause the record had been removed.

## Differences from the plan

- A pre-check of the identifier in the service was not added: the unique index is the one guard and the sentence comes from one place.
- The driver removed while the photo is saved has no path through the API (no endpoint removes a driver); the branch was kept with the new sentence, since removing it would answer 500.

## Found and not changed

A change of plate passes when a rental of that motorcycle is created between the read and the save: 200, the new plate stored and one active rental, which breaks BR-05. The motorcycle has no row version. It exists on `main` before this issue; reproduced by the reviewer with a throwaway test. Proposed to the owner as an issue of its own (open point PA-31).

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-31 (the race of BR-05), PA-32 (a deleted motorcycle answers 409 under a race and 404 in sequence; a delete whose answer was lost is told that another request did it).
