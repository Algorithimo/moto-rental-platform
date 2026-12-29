# Result of #274: one line ending for text files

`.gitattributes` states LF for text, in the repository and in every working tree; the evidence folders are `-text`, so git converts nothing there. 14 files were normalized in `8a8ac42`, which holds nothing else and is listed in `.git-blame-ignore-revs`.

| Acceptance criterion | State | Proof |
|---|---|---|
| With line endings ignored, the normalizing commit is empty | Met: 0 bytes of patch | `evidence/01-normalizing-commit.txt` |
| Every file of an evidence folder keeps its content identifier | Met: 567 of 567 | `evidence/02-evidence-and-byte-order-marks.txt` |
| The same files start with a byte order mark | Met: 100 before and after | the same |
| Fresh clone on Windows and on Linux clean, and a second normalization changes nothing | Met, with `core.autocrlf` true, false and, on Linux, input | `evidence/04-fresh-clones.txt` |
| A file rewritten with CRLF, one line changed, shows a diff of one line | Met: 1 line, against 117 on `main` | `evidence/05-one-line.txt` |
| The gate still reads text and passes; old lines refused are dealt with in the open | Met: none was refused; a password planted with CRLF is refused | `evidence/06-gate.txt` and the checks of the pull request |
| Build, suite, smoke test and scripts | Met: 548 unit and 524 integration; the smoke test ran in the pipeline only; characterization identical | `evidence/07-suite.txt`, `08-characterization.txt` and the checks of the pull request |

Endings before and after: `evidence/03-endings.txt`. What is left with CRLF is in evidence folders (13 files).

No request to the public URL can show this change: it alters no behaviour, so the tests and the characterization are its proof.

## Also in this pull request

The decisions of the owner of 2026-12-29 (D149 to D151), the issues #274 to #282 in the roadmap pages and in the progress page, the rule of one pull request in `CLAUDE.md`, and the observations of the review of #273 that still held. The session report of #273 also holds its cost, which is not published: the repository is public and no page states such an amount.

## Different from the plan and the issue

- The smoke test was not run locally: it needs the development stack stopped, which is not allowed here.
- "With no other branch open": no other pull request was open; other worktrees exist on this machine, and a branch of theirs that changes one of the 14 files merges with `git merge -X renormalize`.
- The roadmap already shows the issue as closed, as D151 asks.
- `CLAUDE.md` is larger than the 32 KB that #221 asked of it, and was before this change.

## What was learned about the practice

A list of commands fits a setting of the repository. The check that would keep the rule, a step of the pipeline that refuses CRLF in the index, was not asked: a commit made with another tool could still bring one in.
