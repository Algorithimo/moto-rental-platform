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
out with the others. The requests of today have `init`, which is a setter. A property with a `private set` and no
`[JsonInclude]` falls in the same rule, what is sent for it is ignored, because `System.Text.Json` does not use a
non-public setter without that attribute
([documentation](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/immutability#non-public-members-and-property-accessors)).

The review also proved the change over HTTP, in a throwaway clone with a controller made for it: `total: 7` in a
read-only field was answered 500 without the change and 200 with it.

## At the public URL

After the deploy of 550abe3, a motorcycle with an unknown field, an unreadable `year` and no `plate` was answered 400 with
`year` and `plate` only, and nothing was stored; a valid one with an unknown field was answered 201, and was then deleted
(`evidence/05-public-url.txt`). No request of the platform has a read-only property, and only the registration of a
motorcycle was exercised: what was seen there is that it answers as before, with the rule of an unknown field, which C3
gives to a read-only one. The general proof of C4 is the suite and the characterization (`evidence/03-suite.txt` and
`evidence/04-characterization.txt`).

The issue took two pull requests: #229 with the code, and a second one with this proof and the roadmap pages.
