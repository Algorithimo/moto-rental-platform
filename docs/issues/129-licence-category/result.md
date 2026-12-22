# Issue #129: result

## What was done

- The defect reported by the client agent was reproduced by a test through the API: a sign-up without the licence category answered 200 and stored category A.
- The category of the request may now be absent, and the validator refuses the absence with "CNH type is required: A, B or AB". Three small edits: the request, the validator, the service.

## Acceptance criteria

| Criterion | Proof |
|---|---|
| A sign-up without a licence category is refused with a message that names the field; nothing is stored | `A_sign_up_without_a_licence_category_is_refused_and_nothing_is_stored` (field missing, and sent as null) |
| A sign-up with category A, B or AB behaves as before | `A_sign_up_with_each_known_category_is_stored_with_it`; the characterization is identical |
| The test that reproduces the defect was seen failing before the fix | `evidence/01-defect-reproduced.txt` |

Suite: 100 unit and 29 integration pass.

## Root cause

The category of the request was an enumeration that cannot be absent, so the JSON reader gave a missing field the first value, A; the validator only asked whether the value was a known one. `git blame` was not needed to find it: the request type has been this way since the first commit of the API, so there is no commit that introduced it to bisect.

## What changed from the plan

Nothing. One thing seen on the way: the category sent as null was already refused before the fix, but by the framework, in its own shape and with a technical message. It is now refused by the application like the missing field.

## Risk register

RK-28 (not foreseen, added by #59): this is its first case, closed here.

## For the owner (nothing changed)

A category sent as a number (`"cnhType": 1`) is still accepted as B, because the JSON reader takes numbers for an enumeration. It belongs to #132 (one error shape, documented values only).
