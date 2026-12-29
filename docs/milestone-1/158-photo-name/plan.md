# Issue #158: plan

Approach of the issue: **bdd+tdd**. A defect found by the architecture review of 2026-12-24: first the test that reproduces it, then the fix.

Practice at the start of Milestone 1: the owner kept the practice named in the issue, BDD + TDD (2026-12-24).

## How it is today, and after

| | Today | After |
|---|---|---|
| Name of the stored file | `cnh/{driver id}/{name sent by the client}` (`DriverService.UpdateCNHImageAsync`) | `cnh/{driver id}/{generated name}{extension}`: the server makes the name; the name sent is read only for its extension, in lower case |
| A name with path segments (`../../../../x.png`) | Answered 200, written outside the storage folder, and the stored address carries the segments | Stored inside the folder of the driver under a server-made name; the address carries no part of the sent name |
| The storage itself (`TempStorageService.UploadFileAsync`) | Joins the name to its folder with no check | Resolves the full path and refuses a name that falls outside its folder (defence in depth; it never happens with the names the service makes) |
| Accepted extensions | PNG and BMP, by the name (`IsValidImageFormat`) | Unchanged; moving the check is #164 |

## Scenarios

| # | Given | When | Then |
|---|---|---|---|
| S1 | A driver | A photo `cnh.png` is sent | It is stored inside `cnh/<driver id>/` under a name the server made, ending in `.png`; the address answered and stored contains no part of the sent name apart from the extension |
| S2 | A driver | A photo named `../../../../x.png` is sent | The file is inside the folder of that driver, and no file is created outside the storage folder |
| S3 | A driver | A photo named with an absolute path (`/tmp/x.png`, `C:\x.png`) or with backslashes (`..\..\x.bmp`) is sent | As S2 |
| S4 | A driver | A photo `CNH.BMP` or `cnh.bmp` is sent | It is accepted and stored with the extension `.bmp` |
| S5 | A driver | A photo `cnh.gif`, or a name with no extension, is sent | It is refused as today and nothing is stored |
| S6 | The storage | Asked to write a name that resolves outside its folder | It refuses, and no file is written |

## Test plan

Order: S2 first, seen failing (output in `evidence/01-red.txt`), then the fix, then the others one at a time.

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_photo_named_with_parent_folders_is_stored_inside_the_folder_of_its_driver` (S2) | Unit: the service with a storage that records the name | Red |
| 2 | `A_photo_is_stored_under_a_name_the_server_made_with_the_extension_sent` (S1) | Unit, same | Green after 1 |
| 3 | `A_photo_named_with_an_absolute_path_or_backslashes_is_stored_inside_the_folder_of_its_driver` (S3, theory) | Unit, same | Green after 1 |
| 4 | `A_BMP_photo_is_accepted_in_any_letter_case` (S4, theory) | Unit, same | Green |
| 5 | `A_photo_of_another_format_or_with_no_extension_is_refused_and_nothing_is_stored` (S5, theory) | Unit, same | Green |
| 6 | `A_name_that_resolves_outside_the_storage_folder_is_refused` (S6, theory) and `A_name_inside_the_storage_folder_is_written_there` | Unit: `TempStorageService` on a temporary folder | Red, then the check |
| 7 | `A_photo_named_with_parent_folders_is_stored_inside_the_folder_of_its_driver` | Integration: upload through the API (`ApiFixture`), assert the answer, the stored row and that no file escaped | Green after 1 |

## Options considered

| Option | Cost | Chosen |
|---|---|---|
| The server makes the name, and the storage checks that the full path stays inside its folder | A few lines in two classes; the client name never reaches the path or the address | Yes |
| Only sanitise the sent name (remove `..`, slashes) | A blacklist misses cases (backslashes on Linux, absolute paths, encodings), and the address still carries the client name | No |
| Only the path check in the storage | Stops the escape, but the address still carries the name the client sent | No; kept as defence in depth |
