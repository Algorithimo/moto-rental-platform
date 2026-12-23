# Issue #17: result

## What was done

- `.github/workflows/deploy.yml` starts by itself when the workflow CI completes with success for a push to `main`, builds the image of the commit CI tested and tags it with that commit. Started by hand it still deploys the newest commit; with the input `tag` it deploys an image already in the registry, with no build.
- `infra/smoke-test-api.sh` replaces the check that was written inside the workflow: the app runs the image given, the newest revision is the ready one, `/health` answers 200 at the address of that revision, and `/health` and Swagger answer at the public URL.
- README: how a merge is published and how to roll back.

## Acceptance criteria

| Criterion | Proof (`evidence/01-runs.txt`) |
|---|---|
| A merge to main publishes a new revision with no manual step | The merge of #153 started CI and then the deploy (event `workflow_run`); the app went from revision 0000001 to 0000002, running the image of the merge commit |
| A broken health endpoint makes the workflow fail | Run 51235356314: the smoke test asked `/health-broken` on the new revision, got 404 and failed the job. By hand the script also fails for an image that is not the one running |
| Verified at the public URL after the pipeline deploys it | `/health` 200 and Swagger 200 at the public URL, with the app reading back the image of the commit |

How to roll back is in the README ("Nuvem (Azure)"): `gh workflow run deploy.yml --ref main -f tag=<commit>`. It was run: the app went back to the image of #16 in revision 0000003 and forward again in 0000004. A tag the registry does not have fails before anything is deployed.

## What changed from the plan

Nothing in the design. One run was wasted: the first attempt to see the job fail failed for the wrong reason, because Git Bash rewrote `/health-broken` into a path of the local disk before `gh` sent it. The log showed it in the address asked, and the run was repeated with `MSYS_NO_PATHCONV=1`. It is the hurdle of #13 again, with another program, and is now written under "Known hurdles" for any value that starts with a slash.

## What was learned about the practice

A smoke test is only worth its name if it can fail for the reason it exists. Two details made this one honest. First, where it asks: the public URL kept answering 200 all the time, also while a revision was being replaced, so the script asks the address of the new revision and first requires it to be the ready one. Second, reading the failure: the wasted run was red, and a red run looked like the proof wanted; only the line of the log showed that the path asked was not the one meant. A failure seen on purpose has to be read as carefully as a pass.

## For the owner

- What the broken-health proof does not cover: an image whose `/health` really does not answer. In that case the new revision does not become ready, the old one goes on serving, and the smoke test fails at "the newest revision is not ready". That branch was not exercised against a real broken image, because it means merging one to `main`.
- A failed deploy does not go back by itself. The job fails; the command of the roll back is in the README.
- A pull request that only changes documentation is deployed too: the image is rebuilt and a new revision is made. It costs about two minutes of runner and nothing in Azure.
- The registry keeps one image for each merge; nothing removes old ones yet.
