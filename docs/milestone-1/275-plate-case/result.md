# Result of #275: the plate is judged by one rule on both paths

## What was done

- The registration asks the rule of the domain (`Plate.HasValidFormat`), as the change of plate does: the second copy of
  the format is gone from `CreateMotorcycleRequestValidator`.
- The check of a repeated plate (`MotorcycleRepository.ExistsByPlateAsync`) normalizes as the domain does; before, it
  put the plate in capital letters and kept the spaces.
- Both requests describe the plate in the same words in the document of the API.
- Decision D155 (both paths accept), to confirm by the owner. RK-30 updated, register 1.31.

The two paths differed since `db8dadf` (2025-08-13), the first commit with the code of the API: the registration had a
regular expression of its own, and the change of plate went to the entity, which puts the plate in capital letters.
`e02577f` gave the change of plate a validator that asks the domain, and kept the behaviour. Proof: `git bisect` with a
probe that runs on the old commits ([evidence/02-bisect.txt](evidence/02-bisect.txt)).

## Acceptance criteria

| Criterion | State | Proof |
|---|---|---|
| `abc1d23` registered; answer, read, list and event say `ABC1D23` | Met | `MotorcyclePlateTests`; evidence 01 (red), 04 (green) |
| Spaces around the plate, on both paths | Met | Same class; `A_plate_is_changed_in_any_case_and_with_spaces`; evidence 05, 06, 08 |
| A repeated plate refused with 409, nothing stored | Met | `A_repeated_plate_is_refused_however_it_is_written`; evidence 08 |
| The four invalid plates refused on both paths with the sentences of today | Met | `A_plate_out_of_the_formats_is_refused_on_both_paths`; evidence 09 |
| One test asks both paths and requires one verdict | Met | `PlateAgreementTests`; evidence 03 and 10 (each path changed alone) |
| The document describes the plate in the same way | Met | `The_plate_is_described_in_the_same_way_in_both_requests`; evidence 07 |
| Commit named, register updated, decision listed | Met | Above; [risk analysis](../../risk-analysis.md); D155 |
| After the deploy, both paths answer so at the public URL | Not checked here | After the merge, told in a comment on the issue |

## Checks

- Whole suite: 559 unit and 538 integration tests pass (548 and 524 before): evidence 11.
- Characterization, `main` against the branch: identical (evidence 12). Its scenario sends plates in capital letters, so
  it shows that nothing else moved, not the new behaviour.
- `check-artifacts.mjs`: 0 problems. Code references of the diagnosis, the process and the requirements: 0 broken.

## Different from the plan and the issue

- Scenario 4 (a rented motorcycle changed to the plate of another one, with spaces) was not in the issue: it answered
  "Cannot update plate while motorcycle has active rentals" instead of "Plate already exists".
- One request accepted before is refused now: a change of plate to the own plate of the motorcycle written with spaces
  around it answered 200, because the check did not see it, and is now 409 "Plate already exists", as the same plate
  without spaces already was (evidence 13). The reason of D155 says so.

## What was learned

A second copy of a rule was found by asking both places about the same inputs; the check of a repeated plate was a third
place that normalized in its own way, and the unique index hid it in every case but two: the rented motorcycle, and
the change to the own plate written with spaces, which was answered 200.
