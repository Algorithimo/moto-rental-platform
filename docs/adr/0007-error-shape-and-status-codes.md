# 0007. Every refusal is problem details, with a status for each kind

- Status: accepted under the owner's standing instruction; confirmed by the owner on 2026-12-29
- Date: 2026-12-24
- Decided by: the recommended option was taken without waiting for the owner; the other option and its cost are below
- Issue: #132

## Context and problem

The API answered a refusal in two shapes: its own envelope (`success`, `data`, `message`, `errors` as a list of texts), and the validation shape of the framework (`title`, `errors` by field) when a value could not be read. A wrong address, method or media type had an empty body. The messages of the framework named classes, namespaces and byte positions, and mistakes were told in rounds: first the first unreadable value, then the validators. Every refusal was 400, whether the request was wrong or the motorcycle was already rented, and a creation was 200. The screens (Milestone 2) need to put each message next to its field and to tell "correct this" from "this is not possible now". Which shape does a refusal have, and which status?

## Decision drivers

- A client reads every refusal with one piece of code, whatever layer refused.
- A customer can act on the message: the field, and what is accepted.
- Nothing internal is told: no class, no exception, no stack trace.
- The successful answers, already used by the examples and the scripts, do not change shape.

## Options considered

1. Problem details (RFC 9457) for every refusal; the envelope stays for successful answers.
2. Keep the envelope for refusals and add the fields to it.

## Decision

**Option 1.** Content type `application/problem+json`, with `title`, `status`, `detail` when the refusal is not about a field, and the extension `errors` when it is: an object with the name the request gives each field and the list of its messages. `traceId` finds the request in the log (true since #41: it is the trace id, the same text of `X-Request-ID` and of each line of the log).

| Situation | Status |
|---|---|
| Creation | 201, the body of before, and `Location` with the address of the record |
| Mistake in the request (body, address, form) | 400 |
| Unknown id, address that does not exist | 404 |
| Method or media type not accepted | 405, 415 |
| The request is right and a business rule refuses it | 409 |
| Body too large, too many requests | 413, 429 with `Retry-After` |
| The system could not do the work | 500; the text of the exception only in Development, a stack trace never |

**One place translates.** `MotorcycleRental/src/MotorcycleRental.Api/Errors/ErrorAnswer.cs` is the only class that chooses the status and writes the shape: results of the services, exceptions, unreadable requests, limits and the statuses the framework sets alone all go through it.

**The body is read field by field.** The reader of the framework stops at the first value it cannot convert, so all the mistakes could not be told together. `RequestBodyFormatter` reads each field, runs the validator over what was read, and joins both. The alternative, request classes with only text fields, would make the validators convert and the OpenAPI document lose the types.

### Consequences

- Good: one shape over every endpoint, kept by `EveryEndpointTests`, which discovers the endpoints; a new one is covered the day it is added.
- Good: all the mistakes of a request come in one answer.
- Good: a screen knows from the status whether the customer can correct the request.
- Bad: a client that read `errors[0]` of a refusal, or that expected 400 for a business refusal or 200 for a creation, breaks. No published client exists today.
- Bad: successful answers and refusals have different shapes; the client chooses by the status or by the content type.
- Bad: the reader of the body is code of this repository to maintain. It reads flat objects, which is what the requests are; a request with a nested object needs it extended.
- Limit: a request that the web server refuses before the application (for example a NUL character in the address) has an empty 400 that no code of the API writes.
- What it costs: no money.

## Pros and cons of the options

### 1. Problem details

- Good: a published standard; the framework and the generators of clients know it, so the OpenAPI document (#133) describes it with a known type.
- Good: the content type alone says that the answer is a refusal.
- Bad: changes every refusal that exists, and the tests that read them.

### 2. The envelope with fields

- Good: a smaller change now; one shape for success and refusal.
- Bad: a custom shape, that every client and the OpenAPI document must learn; the refusals of the framework still have to be translated.
- Cost of changing to it later: one class (`ErrorAnswer`) and one test helper (`Refusals`), plus every client written until then.

## Sources

- RFC 9457, Problem Details for HTTP APIs: the members `title`, `status` and `detail`, the media type, and the permission to add extension members.
- The behaviour before was observed, not read: the [characterization of `main`](../milestone-1/132-error-shape/evidence/before-responses.json); after, the [difference](../milestone-1/132-error-shape/evidence/05-characterization.diff) and the [answers of the running server](../milestone-1/132-error-shape/evidence/06-on-the-web-server.txt).
