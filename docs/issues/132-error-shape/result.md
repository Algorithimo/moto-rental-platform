# Issue #132: result

## What was done

- Every answer that is not a success is problem details (RFC 9457, `application/problem+json`): `title`, `status`, and either `errors` by field, spelled as the request spells it, or a `detail` a person can act on. One class of the API writes them all, `Errors/ErrorAnswer.cs`: results of the services, exceptions, a request that cannot be read, an unknown address (404), a wrong method (405), a wrong media type (415), a body too large (413) and too many requests (429). Successful answers keep their envelope.
- Status codes ([ADR 0007](../../adr/0007-error-shape-and-status-codes.md)): a creation answers 201 with `Location`; validation 400; unknown id 404; a refusal of a business rule 409, with the sentence it had; a failure 500 with nothing internal.
- A request is read field by field (`Requests/RequestBodyFormatter.cs`), so every mistake of one request is answered together: a field missing, a wrong format (with what is accepted: the date format, the names of a plan) and a value not allowed. A field in a wrong format is not also called missing. A plan sent as a number is refused.
- A missing return date is "required"; an all-zero id is not called missing; amounts in messages are written `R$ 18.00` whatever the language of the machine.
- Open point PA-9 of #163: a value that only the database refused (a NUL character, a text longer than its column, an amount no column holds) is refused by a validator with the name of its field (RK-28). Open point PA-10: the request log writes the status the client received.

## Proof

| Criterion | Proof |
|---|---|
| Every refusal has the same shape, checked over all endpoints | `EveryEndpointTests` reads the endpoints from the host at run time; a throwaway endpoint with its own shape, added by the reviewer, failed it; six breaks made on purpose in `evidence/04-broken-on-purpose.txt` |
| No class name, namespace or position in the body | `RequestMistakeTests`, `EveryEndpointTests`, `ErrorAnswerTests`; the reviewer probed bodies in other encodings, 200 levels deep, duplicate and unknown fields, numbers out of range: no text of the framework in any answer |
| Several mistakes answered together | `RequestMistakeTests.Mistakes_of_different_kinds_are_all_in_one_answer_and_a_wrong_format_is_not_also_called_missing`; red first in `evidence/02-red-mistakes.txt` |
| The decision is in an ADR | ADR 0007, both options with their cost, accepted under the owner's standing instruction (D86 to D89 in `docs/milestones.md`) |
| Verified at the public URL | `evidence/09-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator on the branch over `main`: 255 unit and 178 integration pass (baseline 242 and 107). The characterization (`evidence/05-characterization.diff`): 40 steps; schema, rows and the start with no broker identical; 24 answers differ, each by a decision: 6 creations 200 to 201, 9 business refusals 400 to 409 with the same sentence, 1 unknown id in the new shape, 6 validation answers by field, 2 amounts in reais.

## Review

Approved at the first reading. The reviewer ran the suite, made six breaks of its own in the translator, the reader of the request and the limits of the validators, and each was caught.

## Differences from the plan

- `MotorcycleRental/docs/Guia_API.md` was updated although the task did not name it: it showed the old status codes and numeric plans.
- The smoke test of the image was changed (it expects 201) and first ran in the pipeline of the pull request, not locally: the development stack was up.
- The shape of an error in the OpenAPI document is left to #133; only the status codes were corrected there.

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-13 (problem details or the envelope), PA-14 (409 for a business refusal, 201 for a creation), PA-15 (four generic sentences kept), PA-16 (smaller choices of the shape).
