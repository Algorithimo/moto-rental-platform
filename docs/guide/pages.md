# Guide: pages, diagrams and the roadmap

Commands, patterns and hurdles of this area; when to open it is in "Read before you start" of [CLAUDE.md](../../CLAUDE.md). Commands run from the repository root.

## Commands

| Purpose | Command | Checked |
|---|---|---|
| Rebuild process diagrams | `node docs/process/build.mjs` | 2026-12-19 |
| Run every test of the checkers and of the reports | `git ls-files -z '*.test.mjs' \| xargs -0 node --test` in bash (no Docker; the pipeline runs it). One file: name it, this Node takes a folder as a file | 2026-12-29: 7 files, exit 0 |
| Check the roadmap pages | `node docs/tools/check-roadmap.mjs` (no network); `--against-github` compares every issue with GitHub (`GITHUB_TOKEN` optional; `--base <roadmap.html of main> --pull <n>` fails only for what the pull request changes). `PROBLEM` fails, `WARNING` does not; "not compared" means GitHub was not read, not that nothing differs | 2026-12-29: by themselves, 0 problems |
| Open the prototype of the screens | double click `docs/prototype/index.html`; no server and no network | 2026-12-29 |
| Compare the prototype with its README, the system use cases and the code | `node docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs` (an installed Edge, or `--browser <path>`; `--dir <copy>` checks a copy, `--screenshots` also writes the images, `--only <part>` compares a part and says so). Run it after changing a state, its row, a sentence of a refusal or a price | 2026-12-29: 104 states, 0 differences, under a minute |
| Compare the UI test cases with the prototype, the functional cases and the roadmap | `node docs/milestone-2/088-ui-test-cases/evidence/check-ui-cases.mjs` (no browser; `--page <file>` checks a copy). Run it after changing a state, its row or a walk of the prototype, or a case | 2026-12-29: 106 cases, 0 differences |
| Check the commits of the branch for secrets | `MSYS_NO_PATHCONV=1 docker run --rm -v "$(dirname "$(git rev-parse --path-format=absolute --git-common-dir)"):/repo:ro" -v "$PWD/.gitleaks.toml:/rules.toml:ro" ghcr.io/gitleaks/gitleaks:v8.30.1 git /repo --config /rules.toml --log-opts="--text --diff-merges=first-parent origin/main..$(git branch --show-current)" --redact --no-banner --no-color --ignore-gitleaks-allow` in bash, with Docker running; exit 1 when it finds one. Only the secrets step of the gate, not its other steps. The number of commits it prints must not be 0: when it could read no commit it also answers "no leaks found" | 2027-01-01: 15 commits, no leaks, exit 0 |
| View the roadmap | serve `docs/` over HTTP and open `roadmap.html` | 2026-12-19 |

## Patterns

- Diagrams are generated: change the model in `docs/process/build.mjs` and rebuild; do not edit `.bpmn` or `.svg` by hand.
- Whoever writes a page checks it before handing it over. Open the source (code, test, ADR or issue) of each statement you added or changed. Then search all the pages for the same fact, count or state, and correct every place that tells it, summary and traceability tables included. Before the first push, run the secrets check of "Commands" on the commits of the branch.

## Known hurdles

| Hurdle | Solution |
|---|---|
| GitHub shows `.html` as source and does not render `.bpmn`. | Markdown pages embed the generated `.svg`; the HTML roadmap is opened locally. |
| Paragraphs in Portuguese added to the README in #16 and #17 went to `main` with their accents as single Latin-1 bytes: the helper that edits byte for byte wrote the new text in that encoding, and GitHub showed broken characters (#18). | After an edit that adds text with accents, check the file is valid UTF-8 (`iconv -f utf-8 -t utf-8 <file> > /dev/null`). No check of the repository does it. |
| The checkers of the system use cases (#85), of the functional test cases (#86) and of the collaborations (#89) failed on a note of version: they read "decided in #n" anywhere in the page as a choice still open, and the issue was closed (#303). | In a note about a closed issue write "answered by #n" or "as D245 says". |
| The diagrams in `docs/process.md` describe the code as it was when drawn; they go stale silently. | An issue that changes a drawn behaviour updates the model and the divergence table in the same pull request. |
