# Issue #129: plan

Approach of the issue: **bdd+tdd**. A defect: first the test that reproduces it, then the fix.

## How it is today, and after

| | Today | After |
|---|---|---|
| Sign-up without `cnhType` | Reported by the client agent (#59, finding 4.3): stored as category A, so the driver may rent | Refused, with a message that names the field and the accepted values; nothing stored |
| Why | The category of the request is an enumeration that cannot be absent: a missing field takes its first value, A | The category of the request may be absent, and the validator refuses the absence |

## Behaviour

1. **No category.** Given a sign-up with every field except the licence category, when it is sent, then it is refused with "CNH type is required: A, B or AB" and no driver is stored.
2. **Category sent as null.** Given the same sign-up with the category sent as null, then the same refusal.
3. **A known category.** Given a sign-up with category A, B or AB, then it is accepted and stored with that category (as before).
4. **An unknown category by number.** Given a category sent as a number that is no category, then it is refused with "Invalid CNH type" (as before).

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_sign_up_without_a_licence_category_is_refused_and_nothing_is_stored` (missing, and null) | Integration: the defect is in how the request is read, which only the API shows | Red |
| 2 | `The_licence_category_is_required` | Unit, validator | Red (does not compile before the change of the request) |
| 3 | `A_sign_up_with_each_known_category_is_stored_with_it` (A, B, AB) | Integration | Green; shown failing by a mutation |

Order: 1 red, the fix, 1 and 2 green, then 3.

## Options for the fix

| Option | Cost | Chosen |
|---|---|---|
| The category of the request may be absent; the validator requires it | Three small edits; the stored values and the enumeration do not change | Yes |
| Give the enumeration a first value "none" | Changes the numbers of the enumeration, which other code and the JSON by number depend on | No |
| Mark the field as required for the JSON reader | The refusal would come in the shape of the framework, with a technical message (#132 wants the opposite) | No |
