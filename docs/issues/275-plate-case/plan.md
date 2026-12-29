# Plan of #275: the plate is judged by one rule on both paths

Approach: bdd+tdd

## Practice

BDD for what a client of the API sees, then TDD: the reproduction of the defect first, seen failing, then one test at a
time. Decided with no approval step, inside the loop of `CLAUDE.md`: both paths accept small letters and surrounding
spaces (the recommendation of the issue; D155 in [milestones.md](../../milestones.md), to confirm by the owner). The
label was assessed and kept.

## Alternatives considered

- TDD alone: rejected, because a client perceives the difference and there are several cases.
- Refusing small letters on both paths: rejected, because it breaks a client that changes a plate in small letters today.
- Capital letters made in the request before the validator: rejected, because it would be a second place for the rule;
  the validator of the registration asks the domain, as the one of the change of plate does.

## Behaviour (BDD)

1. Given an empty fleet, when a motorcycle is registered with `abc1d23` or `  abc1d23  `, then it is accepted, and the
   answer, the later read, the list and the event say `ABC1D23`.
2. Given a motorcycle, when its plate is changed to `  xyz9k87  `, then it is accepted and kept as `XYZ9K87`.
3. Given `ABC1D23` in the fleet, when `abc1d23` or `  abc1d23  ` is registered, or another motorcycle is changed to it,
   then the answer is 409 "Plate already exists" and nothing is stored.
4. Given `ABC1D23` in the fleet and another motorcycle that is rented, when its plate is changed to `  abc1d23  `, then
   the answer is 409 "Plate already exists", as for `ABC1D23`.
5. Given `ABC-1234`, `AB1234`, an empty plate or a missing one, when it is sent to either path, then the answer is 400 on
   the field `plate`, with "Plate must be in format ABC1234 or ABC1D23" or "Plate is required".
6. Given the same list of plates, when both paths judge it, then the verdict is one.
7. Given the document of the API, when the two requests are read, then both describe the plate in the same way.

## Test plan (TDD)

In this order. Integration tests run against PostgreSQL in a container; the clock and the publisher are replaced.

| # | Scenario | Test | Level | First seen |
|---|---|---|---|---|
| 1 | 1 | `A_plate_in_small_letters_or_with_spaces_is_registered_and_kept_in_capitals` | Integration | Red: the reproduction |
| 2 | 6 | `Both_paths_give_one_verdict_about_a_plate` | Unit | Red on the validator of the registration |
| 3 | 4 | `A_plate_of_another_motorcycle_with_spaces_is_refused_as_without_them_also_on_a_rented_one` | Integration | Red: the check of a repeated plate does not trim |
| 4 | 7 | `The_plate_is_described_in_the_same_way_in_both_requests` | Integration | Red |
| 5 | 2, 3 | `A_plate_is_changed_in_any_case_and_with_spaces`, `A_repeated_plate_is_refused_however_it_is_written` | Integration | Green; shown failing by breaking the rule |
| 6 | 5 | `A_plate_out_of_the_formats_is_refused_on_both_paths` | Integration | Green; shown failing by breaking the rule |
