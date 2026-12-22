# Issue #1: result

## What was done

- [docs/diagnosis.md](../../diagnosis.md): the code against the six steps of the goal. For each step, what is covered and what is missing or diverging, each statement with file and line and the issue that deals with it; then the findings that block publishing, the corrections to earlier text and what was not verified.
- `check-references.mjs`: reads the diagnosis and checks that every cited file and line exists, printing the line next to the reference so the text can be compared with the code.
- `CLAUDE.md`: the state paragraph now comes from the diagnosis; the hurdle about RabbitMQ was completed; the command of the checker was added.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| The diagnosis exists and covers the six steps | `evidence/02-six-steps.txt`: 6 |
| Every claim points to a file in the repository | `evidence/01-references.txt`: 97 references, 0 broken. Claims of absence ("no authentication", "never called") point to a search: `evidence/03-searches-with-no-match.txt`, `evidence/04-callers.txt` |
| No usage numbers or results that were not measured | `evidence/06-numbers.txt`: the only percentages are the penalty rates of the code and a quotation of a README claim |
| Defects named in the issue are recorded | `evidence/05-defects-named-in-issue.txt` |
| Nothing else changed | `evidence/07-build.txt`: full build (`--no-incremental`), 0 errors, 13 warnings, as before |

## What changed from the plan

- Check 3 (the cited line says what the text says) found two references off by one line (the address returned by the temporary storage and the daily rates). Both were corrected; a reference that exists is not yet a reference that is right, and only reading the output catches that.
- The first version said the earlier note about RabbitMQ was wrong. Reading the consumer showed the effect was right and the cause incomplete: the consumer connects when the host starts. The text was rewritten before it was published.
- The first search for "stored events in the API" matched compiled files under `bin/`. The search was limited to source files.
- An incremental build reported 0 warnings because nothing was recompiled; the evidence uses a full build, and the note went to "Commands" in `CLAUDE.md`.
- The build output carries paths of the machine; only its summary lines are kept, because the repository is public.

## What was learned about the practice (gap analysis)

- It needs the target stated first. The six steps of the roadmap were the target; without them this would have been a code review with no end.
- Separating "read", "run" and "not verified" kept the document honest: the race conditions and the start without a broker are conclusions from reading, and they are labelled so. Each has an issue that will observe it (#64, #11, #15).
- A claim of absence cannot cite a line. It cites the search that found nothing, and the search has to be saved, with its exact pattern.
- The analysis found nothing that needs a new issue: every gap already had one. It did add a second place for the concurrency pattern (the duplicate plate check), which #64 should consider.

## Left open

- The diagnosis was written from reading. The first issue that starts the API (#11) should confirm or correct the notes marked "read, not run".
