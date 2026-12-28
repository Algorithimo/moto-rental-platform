# Result of issue #228: a read-only property of a request must not make the API answer 500

## What was done

`RequestBodyFormatter.Read` takes as fields of a request only the properties that have a setter. One line, and its
comment. What is sent for a property with no setter is ignored, readable or not, as a name that is no field.

| Criterion | Proof |
|---|---|
| C1: no 500, sent or not | `A_read_only_field_is_ignored_and_the_others_are_read`; red before the change in `evidence/01-red.txt` |
| C2: the other fields are read and validated | The same test, and `With_a_read_only_field_the_others_are_still_refused` |
| C3: treated as a field that does not exist | The rows of an unknown name in the first test give the same result |
| C4: no request of today changes | `evidence/03-suite.txt` (498 unit, 439 integration, no failure) and `evidence/04-characterization.txt` (`main` and the branch identical) |

The tests that were green from their first run were seen failing with the rule reversed (`evidence/02-rule-changed-red.txt`).

## What changed from the plan

Nothing.

## What was learned

`JsonPropertyInfo.Set` is null both for a property with no setter and for one that only the constructor fills. Since #212
the request is created from an empty object, so a property of the second kind could not receive what was sent: it is left
out with the others. The requests of today have `init`, which is a setter.

## Still to check

The public URL, after the deploy, in a second pull request. No request of the platform has a read-only property, so what
can be seen there is that the requests of today answer as before.
