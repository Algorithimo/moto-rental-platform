# Result of #278: the interfaces hold only what something calls

Approach: verification. Plan in [plan.md](plan.md).

## What was done

Removed, with implementations and test doubles; each was searched for again and none had gained a caller:

- every repository: `GetAllAsync`, `ExistsAsync`;
- motorcycles: `GetByPlateAsync`, `HasRentalsAsync`;
- drivers: `GetByCNPJAsync`, `GetByCNHAsync`;
- rentals: `GetByMotorcycleIdAsync`, `GetActiveRentalByDriverIdAsync`, `GetActiveRentalByMotorcycleIdAsync`,
  `GetByStatusAsync`, `HasActiveRentalAsync`;
- notifications: `GetByYearAsync`, `GetUnprocessedEventsAsync`;
- unit of work: `RollbackAsync`;
- file storage: `DeleteFileAsync`, `DownloadFileAsync` (they come back with #24);
- the factory `ApiResponse.Failure`;
- the registrations of the four repositories, which the unit of work builds itself.

`docs/diagnosis.md` had its line references moved and no longer cites the removed download. The observations left on
#279 were corrected in a commit of their own (cloud guide, its `result.md` and evidence, D163, the progress page).

## Acceptance criteria

| Criterion | Result | Proof |
|---|---|---|
| No declaration, implementation or double of each member | Met: what the search still finds is `IMotorcycleService.GetAllAsync`, out of the scope | [01](evidence/01-search.txt) |
| The API and the worker start and serve what they served | Met | [03](evidence/03-characterization.txt) |
| No test of behaviour removed | Met: see below | [02](evidence/02-suite-and-model.txt) |
| Whole suite green, characterization identical | Met: 559 unit and 538 integration, as before; four files identical | 02, 03 |
| No migration, no pending change of the model | Met | 02 |
| Code references of the pages right again | Met: read against the text; 159 references, 0 broken | `check-references.mjs` |

## Tests

No test was removed, so the counts did not change. One assertion left
`BaseControllerTests.The_status_of_an_answer_does_not_depend_on_the_words_of_its_message`: that a result of kind failure
is answered 500, which only the removed factory could create. That an unexpected error is answered 500 is still proved by
`ErrorAnswerTests.An_unexpected_exception_is_500_and_its_text_is_shown_only_when_asked`, and through the API by
`ErrorStatusTests` and `StartupTests`.

## What differs from the plan

Nothing.

## What is left

The value `ErrorKind.Failure` stays with nothing that creates it, and the last arm of `ErrorAnswer.From<T>`, which
answers it 500, has no test (D164).

## What changes for who calls the public URL

Nothing: no removed member was reached by a request (the factory had no caller in the product, and no use case asked for
the others), and the recorded answers are identical. No request can show the change; the tests and the characterization
are its proof. The deploy after the merge still has to pass.
