# Guide: pages, diagrams and the roadmap

Commands, patterns and hurdles of this area; when to open it is in "Read before you start" of [CLAUDE.md](../../CLAUDE.md). Commands run from the repository root.

## Commands

| Purpose | Command | Checked |
|---|---|---|
| Rebuild process diagrams | `node docs/process/build.mjs` | 2026-12-19 |
| Test the artifact checker | `node --test docs/tools/check-artifacts.test.mjs` (name the file: this Node takes a folder as a file) | 2026-12-22: 9 pass |
| Test the plan checker and the guard of the planner | `node --test docs/tools/check-plan.test.mjs .claude/hooks/planner-guard.test.mjs` (no Docker; the pipeline runs it) | 2026-12-27: 21 pass |
| View the roadmap | serve `docs/` over HTTP and open `roadmap.html` | 2026-12-19 |

## Patterns

- Diagrams are generated: change the model in `docs/process/build.mjs` and rebuild; do not edit `.bpmn` or `.svg` by hand.

## Known hurdles

| Hurdle | Solution |
|---|---|
| GitHub shows `.html` as source and does not render `.bpmn`. | Markdown pages embed the generated `.svg`; the HTML roadmap is opened locally. |
| Paragraphs in Portuguese added to the README in #16 and #17 went to `main` with their accents as single Latin-1 bytes: the helper that edits byte for byte wrote the new text in that encoding, and GitHub showed broken characters (#18). | After an edit that adds text with accents, check the file is valid UTF-8 (`iconv -f utf-8 -t utf-8 <file> > /dev/null`); the ship step now refuses a staged file that is not. |
| The diagrams in `docs/process.md` describe the code as it was when drawn; they go stale silently. | An issue that changes a drawn behaviour updates the model and the divergence table in the same pull request. |
