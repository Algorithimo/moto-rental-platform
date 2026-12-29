# Plan of #274: one line ending for text files

Approach: verification

## Practice

A verification list: each acceptance criterion measured by a command, before and after. The change is a setting
of git and one mechanical commit, so there is no behaviour or logic to test first.

The rule: `* text=auto eol=lf`, so text is LF in the repository and in every working tree, whatever
`core.autocrlf` says. No file needs CRLF: there is no batch or PowerShell script, and `dotnet` reads a solution
with LF. The evidence folders are `-text`: git converts nothing there, in either direction.

## Alternatives considered

- **Golden master of the content** (hash every file with the carriage returns removed, before and after). It
  proves the first criterion again, with a script of our own; `git diff --ignore-cr-at-eol` does it with none.
- **A test or a pipeline step that refuses a CRLF file** (TDD). Not asked: with the attribute, git normalizes
  what is committed, so there is no way to commit one by the usual commands. A step of the pipeline would also
  change `.github/`.
- **`* text=auto` with no `eol`** (LF in the repository, the ending of the system in the working tree). A Windows
  checkout would give CRLF to the files that containers and bash read, one exception for each kind.

Recommended and taken: the verification list, as the issue says.

## Verification list

"Before" is `origin/main` at 5f374f7. Outputs in `evidence/`.

| # | Criterion | Command | Expected |
|---|---|---|---|
| V1 | The normalizing commit changes line endings only | `git diff --ignore-cr-at-eol <commit>^ <commit>` | empty |
| V2 | Evidence folders untouched | `git ls-tree -r` of the evidence paths, before and after | same content identifiers |
| V3 | Same files start with a byte order mark | list the first three bytes of every tracked blob, before and after | same list |
| V4 | Fresh clone on Windows and on Linux | `git status`; `git add --renormalize .`; `git status` | clean both times |
| V5 | A file rewritten with CRLF, one line changed | commit it in a sample clone, `git show --stat` | 1 line added, 1 removed (before: the whole file) |
| V6 | The gate still reads text and passes | the two local steps of `gate.yml` over `origin/main..HEAD`; a secret planted in a sample clone | passes; the planted one is refused; the pipeline is green |
| V7 | Build, suite, smoke test, scripts | `dotnet test`, `smoke-test.sh` in the pipeline, `run.sh` of the characterization against containers made for it | 548 and 524 pass; no difference nobody intended |
