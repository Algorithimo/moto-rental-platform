# Issue #228: a read-only property of a request must not make the API answer 500

Approach: tdd

No scenarios: the change is in an adapter (the reader of the body), and no request of today has a read-only property.

## Practice

TDD, a defect first: the test that reproduces it is seen failing on the code as it is.

`RequestBodyFormatter.Read` (`MotorcycleRental/src/MotorcycleRental.Api/Requests/RequestBodyFormatter.cs`) knows every
property of the request type. A property with no setter has `JsonPropertyInfo.Set` null
([documentation](https://learn.microsoft.com/dotnet/api/system.text.json.serialization.metadata.jsonpropertyinfo.set):
such a property is skipped on deserialization), and `field.Set!` throws `NullReferenceException` when the field is sent
with a readable value. Introduced by #212 (merge 310e646).

The change: a property with no setter is not one of the known fields. The field is then ignored, with a readable or an
unreadable value, as a name that is no field.

### Choices

| Question | Choice (recommended option, no one to ask) | Reason |
|---|---|---|
| A read-only property filled by the constructor (`Set` is null too) | Left out as well: what is sent for it is ignored, and it keeps the value of an empty body. No request has one: the requests of a body are positional records, whose properties have `init`, or have `init` accessors | Filling it needs the request to be built from the values sent, which #212 removed. The first request that wants one decides it |
| Prove "does not answer 500" through the API? | No. The test is on the formatter | The 500 is the exception leaving the formatter. A test through the API needs a controller, a request and a validator made for it in a host of the integration suite, and would prove the same call |

## Alternatives considered

- `field.Set?.Invoke(...)`: no exception, but an unreadable value of a read-only field would still be refused by name,
  unlike a field that does not exist (criterion C3).
- A test of architecture that forbids read-only properties in requests: forbids instead of handling, and the criteria
  ask for the request to be read.

## Test plan (TDD)

Level: unit, in `RequestBodyFormatterTests`, with a request type and a validator made for the test. No database, broker or
clock.

| Order | Test | Criteria |
|---|---|---|
| 1 | A read-only field sent with a readable value: the request is read, the other fields have the values sent, no error. Seen failing with `NullReferenceException` | C1, C2 |
| 2 | The same with an unreadable value, with the field not sent, with its name in capitals, and with an unknown field in its place (the same result) | C1, C2, C3 |
| 3 | With the read-only field in the body, another field is refused by the validator and another, unreadable, by its name | C2 |
| 4 | No existing request changes: the whole suite, and the characterization of `main` against the branch | C4 |

A test that is green from its first run is seen failing by changing the rule on purpose.
