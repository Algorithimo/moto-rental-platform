# Result of #89: collaborations specification

2026-12-30. Practice: derived artifact with traceability, by the [plan](plan.md).

## What was done

[`docs/collaborations.md`](../../collaborations.md): the 16 ports, seven collaborations with a drawing, the state of each range of steps and what happens when it stops, the states of a rental and of a payment, and what each caller does with each answer. A [script](evidence/check-collaborations.mjs) compares it with its sources, and `check-artifacts.mjs` reads the new kind `COL-`. No code of the product changed, so no request can show anything and nothing was checked on the Compose stack. The .NET suite was not run here: the pipeline runs it on the pull request.

## Acceptance criteria

| # | Criterion | State | Proof |
|---|---|---|---|
| 1 | Every collaboration traces to a system use case | Met | [01](evidence/01-check.txt); the checker refuses one with none ([02](evidence/02-deliberate-breaks.txt)) |
| 2 | Every component named exists in the architecture overview | Met | The participants of the seven sequence drawings ([01](evidence/01-check.txt)) |
| 3 | The document ends with a traceability table, and the counts match the content | Met | Section 7 ([01](evidence/01-check.txt)) |
| 4 | No invented usage number | Met | The numbers with a unit are limits of the code or choices of a record ([14](evidence/14-v8-numbers.txt)), said in section 1 |
| 5 | The owner approved the document, recorded in `docs/milestones.md` | Met | The row under IOC; the question and the answer in [17](evidence/17-v12-approval.md) |

The drawings were seen on GitHub, on the branch ([03](evidence/03-v9-col-01.png) to [11](evidence/11-v9-state-payment.png)). The order of the calls against the code is in [15](evidence/15-v6-order-against-code.md), the open choices in [13](evidence/13-v7-open-choices.txt) and the other checkers in [12](evidence/12-checkers.txt).

## What the script proves, and what it does not

It proves that each collaboration names use cases and each use case is in one or left out; that the participants are parts or actors; that each message of a drawing is in one range of steps, and a step of a planned part is not `exists`; that the ports, states, statuses, failures of ADR 0012, labels of the cards, endpoints, planned issues and counts agree with their sources. It does not prove that the order of the calls is the one of the code, nor that a failure is at the right step: that is read by a person. 17 deliberate breaks are refused and named.

## What differs from the plan

- Section 6 has one line more, the rule of the photo before a rental (#57): the system use cases count it as not decided.
- In COL-02 the year is looked at before the id of the event, as the code does it.
- The script also checks that each range of steps and each "at step" of the failures is a message of the drawing, and that no label of a card is written without its use case.

## What the review changed

The first version was refused for three lines that did not hold against the code or a record:

- COL-07 said that the API reads exist; the read of the state of a payment does not, and is planned (#68).
- COL-06 put the failure of the platform staying out after step 5; the event never passes step 1.
- COL-04 said that the refusal for a missing photo stores nothing; an answer below 500 is stored under the key ([ADR 0009](../../adr/0009-idempotency-key.md)).

In the same round: the column is "At step", with its sense said in section 1, and the rows were read again by it (the provider that never confirms moved to step 1 of COL-06); the refusals with 409 say that they stay under the key; rows were added for a commit whose answer is lost (COL-02) and a photo that fails to be written (COL-03), both read in the code and not run, and for a good event with another amount (COL-06).

A second round followed the approval: the worker goes on asking after an event with another amount, a row was added for an answer of the provider that the worker cannot record (COL-05, step 12), and two rows went to the order of their steps.

## What was learned about the practice

- The script compares names, steps and references, not what each line says: the three lines refused passed it with no difference.
- A trace looked for in a whole section is satisfied by any identifier in it: the sources of the failure tables cite `SUC-`, so the break of `check-artifacts.mjs` had to take every one of the section out.
