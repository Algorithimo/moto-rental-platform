# Result of #24: the licence photo in Blob Storage, with a local equivalent in Compose

A licence photo is a PNG, a BMP or a JPEG by its name and by its content. It is kept in a private container of Blob Storage, which is an emulator (Azurite) in the local stack. A new photo takes the place of the one before, which is removed. The driver and the administrator read it at `GET /api/drivers/{id}/cnh-image`. The plan is in [plan.md](plan.md).

> **The first start of the development stack after this merge empties the old links of a photo.** The migration `LicencePhotoReference` writes null in `CNHImageUrl` where it starts with `/temp-storage/`. Those files were in the disk of a container and are gone with it. The driver sends the photo again; going back does not restore the link. Before that start, `bash init-env.sh` adds the key of the storage to `.env`.

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| On the local Compose stack, an upload stores a blob in the private container of the emulator | met | [08-stack.txt](evidence/08-stack.txt): one blob, `public access: none`, 403 with no signature; `LicencePhotoUploadTests.A_photo_of_each_format_is_stored_in_the_container_and_the_database_keeps_only_its_name`, `BlobStorageTests.The_first_upload_makes_a_private_container_and_stores_the_photo_with_its_content_type` |
| A file name with path segments cannot write outside the driver folder | met | `LicencePhotoUploadTests.A_name_with_path_segments_stays_in_the_folder_of_the_driver`, four names; for the folder, `TempStorageServiceTests` |
| Nothing is stored in the database except the reference | met | The first test above compares every other column before and after; [08-stack.txt](evidence/08-stack.txt) shows the column |
| FT-041 (note of 2026-12-30) | in part | The three formats, the name and the largest size are proved. Of the driver in the answer only the address of the photo is read by a test: it is one of the missing tests of #323 |
| FT-042 (note of 2026-12-30) | met | `LicencePhotoUploadTests.A_photo_sent_again_removes_the_previous_one_and_none_of_another_driver` |

The other items of the issue: the content is checked by signature and size (`LicencePhotoFormatsTests`, `RequestLimitTests`), and there is an authorised way to read the photo (`LicencePhotoReadingTests`, `CrossDriverTests`, `AuthorizationMatrixTests`).

## Verification

| What | Result |
|---|---|
| The two whole suites, on the tree with `main` merged | 752 unit and 755 integration, 0 failures: [unit.txt](evidence/unit.txt), [integration.txt](evidence/integration.txt) |
| Red before green, one file for each cycle | [01](evidence/01-formats-red.txt), [02](evidence/02-size-red.txt), [03](evidence/03-folder-and-setting-red.txt), [04](evidence/04-blob-adapter-red.txt), [05](evidence/05-version-and-migration-red.txt), [06](evidence/06-order-of-the-upload-red.txt), [07](evidence/07-reading-red.txt); of the review, a connection string that cannot be read and an account that does not exist, [12](evidence/12-connection-string-red.txt) |
| "The application knows no type of Azure", with a violation made on purpose | It fails: [11-azure-rule-red.txt](evidence/11-azure-rule-red.txt) |
| The stack, in a disposable project with names, ports and volumes of its own ([compose.disposable.yml](evidence/compose.disposable.yml)) | Every row of the plan, with the one difference below; the photo is still there after new containers; with the storage stopped, 500 in 11.3 s, `/health/ready` 200, and the photo of before when it comes back: [08-stack.txt](evidence/08-stack.txt) |
| Every request of the guide of the API | 54 requests, 0 differences: [09-guide-run.txt](evidence/09-guide-run.txt) |
| The transition of the migrations | It passes: [10-transition.txt](evidence/10-transition.txt) |
| `smoke-test.sh`, which now sends a photo and reads it back | Not run on this machine, where its ports and names are the ones of the development stack. The pipeline runs it |

The development database was not touched: the volumes and the containers of the machine were the same before and after the disposable stack.

## What differs from the plan

- The default account of the emulator is answered 404 `ResourceNotFound`, and not refused with 403. An emulator that has that account on answers 404 `ContainerNotFound` for the same request, so the account is off.
- Reading has a limit of its own, 12 s. The client of Azure opens again, up to five times whatever its options say, a content that stops in the middle, and no option bounds the whole.
- The other request of the test of a removal that fails changes the driver, and does not send a photo: the removal of the second photo would have deleted the refused one, and hidden what the test asks.
- Files outside the plan: `FixedPortTests.cs`, whose expression refused the address of the emulator; `IdempotencyTests.cs`, where one class became internal to be used again; `Support/Api.cs`, because an answer may now be an image; `docs/diagnosis.md`, whose references moved; and the two `local-copy.sh` of #27 and #28, commands of the [testing guide](../../guide/testing.md) that did not know the port of the storage and would have met the one of the development stack.
- `docs/collaborations.md` entered `main` with #89 after the plan was written: COL-03 has now the order of the calls of this issue, and reading the photo back (SUC-09) is in it, because the storage takes part. Its check ends with 0 differences.
- The threat model has one row more than planned, TM-57. TM-29 was two threats: the content is treated, and the photos of the published environment still go to the disk of its container (PA-108, #308).
- `X-Content-Type-Options: nosniff` came from #327. A test of the reading asks for it, because the bytes are the ones a client sent.

## Open points

- PA-108: with the setting absent the photos go to a folder. The migration to Azure has to choose the storage.
- PA-109: of two photos of one driver at the same moment, one is refused with 409. Until now both were accepted.
- A `Storage:ConnectionString` that is absent stops the start; so does one that cannot be read. A valid address that does not answer, or a wrong account, fails only at the first photo, with 500.
- The photo and its reference can still be separated by a volume erased by hand: RK-63.

## What was learned about the practice

- The order of the steps, and not a transaction, is what keeps the storage and the database together: the photo is stored before its reference and removed after it. The scenarios that found the design were the ones of a failure between two steps, not the normal case.
- A test that waits for something with no limit hides the reason of a red run: the first red of the client that leaves hung. A wait in a test has a limit.
- A test added while reading back was built was green from its first run, so it proved nothing of the change, and it was removed before the commit.
