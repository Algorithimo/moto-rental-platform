# Issue #158: result

## What was done

- The server makes the name of the licence photo: `cnh/{driver id}/{generated name}{extension}`. The name sent is read only for its extension, already validated as PNG or BMP, in lower case (`DriverService.UpdateCNHImageAsync`).
- Second line of defence: `TempStorageService` resolves the full path and refuses a name that falls outside its folder. It takes its folder as a parameter, so its tests use a temporary one; the registration in the container is unchanged.
- RK-03 in `docs/risk-analysis.md` records the change; the rest of the risk (photos lost on restart, a file accepted by its name) stays with #24. References in `docs/diagnosis.md`, `docs/process.md` and `docs/requirements-specification.md` follow the moved lines.

## Proof

| Criterion | Proof |
|---|---|
| A name with path segments (`../`, an absolute path, a backslash) is stored inside the folder of its driver, under a server-made name | `LicencePhotoNameTests` (unit, five sent names) and `LicencePhotoUploadTests` (integration: through the API, no file outside the storage folder); red first in `evidence/01-red.txt` and `evidence/01-red-storage.txt` |
| The address answered and stored contains no part of the sent name | Same tests; `evidence/03-characterization.txt`: the only difference in the answers of the API is that address, `licence.png` became a generated name |
| PNG and BMP still accepted, other extensions refused | `A_BMP_photo_is_accepted_in_any_letter_case`, the tests of a refused format |
| Verified at the public URL | `evidence/04-public-url.txt`, after the deploy |

Whole suite on the branch, run by the architect: 193 unit and 71 integration pass. A deliberate break (the sent name back in the path) failed 7 unit tests and the integration test.

## Root cause

The sent name went into the path since the original code of the challenge (`d5503d0`, 2025-08-13: `git log -S'{request.FileName}'`); there is no later commit to bisect.

## Differences from the plan

None in the code. The work of the coding agent was interrupted when the machine shut down, after its last commit; the index of its worktree and the files of `bin/` were left corrupt (zeros), and were rebuilt before the checks.

## What was learned about the practice

BDD on a defect: the scenarios were few and concrete (the names an attacker would send), and the unit tests could prove them with a storage that records the name, while one integration test proves the file system. The characterization caught the one intended difference, which shows the scenario of the golden master does upload a photo.
