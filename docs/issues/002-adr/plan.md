# Issue #2: plan

## Practice

Architecture decision record in MADR format, confirmed by the owner on 2026-12-21. MADR was preferred to the shorter Nygard format because it keeps the discarded options and their good and bad points on the page, and the later decisions (cloud services, identity provider, concurrency) are choices between options.

## Verification list

| # | Check | How | Expected |
|---|---|---|---|
| 1 | The template and ADR-0001 exist | `ls docs/adr` | Both files and an index |
| 2 | ADR-0001 follows the template | Compare the headings of the two files | Same headings, same order |
| 3 | Links of the three pages resolve | Script over relative links | 0 broken |
| 4 | The issue template has "Behaviour (BDD)" and "Test plan (TDD)" before the other sections, with the option for no business scenario | Read the order of headings | Approach, Behaviour, Test plan, then the rest |
| 5 | The issue template is valid for GitHub | Front matter has name and about; after the merge, the community profile of the repository reports an issue template | Reported |
| 6 | The README links the index | `grep` | One link |
