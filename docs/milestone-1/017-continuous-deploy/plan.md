# Plan of issue #17: continuous deploy on merge to main, with a smoke test

Approach of the issue: **verification**, with the practice **smoke test**: a small automated check that fails the job when the result is not usable. No scenario and no unit test.

No Azure resource is created: the workflow of #16 gains a trigger and a check, and each run writes a new revision of the container app that exists.

## What changes

| Today (#16) | After |
|---|---|
| `deploy.yml` starts by hand only | It also starts when the workflow `CI` completes with success for a push to `main` (`workflow_run`); a failed CI or a pull request deploys nothing |
| The image is tagged with the commit | The same; the commit is the one CI tested (`workflow_run.head_sha`), which is also the one checked out |
| The check of the URL is written inside the workflow and asks the public URL | `infra/smoke-test-api.sh`: the app runs the image given, the newest revision is ready, `/health` answers 200 at the address of that revision, then `/health` and Swagger at the public URL. It runs the same by hand |
| No way back | Started by hand with `tag`, the workflow deploys an image already in the registry without building: the roll back. Documented in the README |

## Decisions taken under the standing instruction

1. **`workflow_run` after CI, not a deploy job inside `ci.yml`.** The CI workflow runs on pull requests with `contents: read` and no token for Azure; keeping the deploy in its own workflow keeps `id-token: write` away from it. The cost: the deploy shows as a separate run, not as a check of the commit.
2. **The smoke test asks the revision, not only the public URL.** With one active revision, the public URL goes on answering with the old revision while the new one fails to start, so a 200 there proves nothing about the deploy. The script first requires the newest revision to be the ready one, then asks the address of that revision.
3. **Roll back is a deploy of an older image**, by the same workflow and the same template, not a switch of traffic between revisions: one active revision is kept (ADR 0002, scale to zero), and the registry keeps every image by its commit.
4. **A failed smoke test does not roll back by itself.** The job fails and says why; going back is a decision of a person, one command.
5. **To see the job fail**, the workflow takes the path of the health endpoint as an input (`health_path`), default `/health`. Merging an API with a broken health endpoint to `main` to prove the check would break the published environment on purpose.

## Verification list

| # | Check | Expected |
|---|---|---|
| 1 | `bash -n infra/smoke-test-api.sh`; the workflow parses as YAML | no error |
| 2 | `bash infra/smoke-test-api.sh <image deployed>` by hand | five lines "ok", exit 0 |
| 3 | The same with another image name, and with `HEALTH_PATH=/health-broken` | "FAIL", exit 1, each for its reason |
| 4 | Merge of the pull request (criterion 1) | CI runs on `main`; `deploy.yml` starts by itself; the app runs the image of the merge commit in a new revision |
| 5 | `gh workflow run deploy.yml --ref main -f health_path=/health-broken` (criterion 2) | the run fails at the smoke test |
| 6 | `gh workflow run deploy.yml --ref main -f tag=<previous commit>` | no build; the app runs the previous image; smoke test green |
| 7 | The public URL after the deploy of the pipeline (criterion 3) | `/health` 200, Swagger 200 |
