# Issue #77: plan

## Practice

Derived artifact with traceability, the practice named in the issue: the list of actors and business rules is derived from the diagnosis of #1 and from the processes already drawn, and every rule points to the code or to a divergence. The alternative, a workshop-style rule catalogue written from the original statement, would describe what was asked, not what the code does, and the model is declared "as-is".

## Derived from

- `docs/diagnosis.md` (issue #1).
- The four processes of `docs/process.md` and the lanes and pools of `docs/process/build.mjs`.
- The code, for the line of each rule.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | Every code reference exists | `node docs/issues/001-diagnosis/check-references.mjs docs/process.md` | 0 broken |
| 2 | The cited line says what the rule says | Read the output of check 1 against the table | No mismatch |
| 3 | Every rule points to code or to a divergence | Count of rules with neither | 0 |
| 4 | Every lane and pool of the diagrams is a listed actor, and every actor is in a process | Names in the model of the diagrams against the table of actors | Same set |
| 5 | The counts of the traceability table match the content | Counts by command | 22 rules, 3 not applied, 10 divergences |
