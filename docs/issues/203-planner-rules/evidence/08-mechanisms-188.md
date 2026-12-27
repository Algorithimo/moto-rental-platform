# The rule about mechanisms, on #188

Blind run of 2026-12-27 on 5db88b7, the parent of the work of #188, with the texts of commit 6512245 and no model given. The plan is [09-plan-188.md](09-plan-188.md). The key was written on 2026-12-26 for the first measurement, before any run, and is not versioned here; its items are named in the table.

## The run, read from the transcript

| | |
|---|---|
| Model in every message of the agent | claude-opus-5-6 |
| Skill in the context before the first tool call | yes |
| Tool calls | Read 59, Grep 15, Glob 6, Write 1 |
| Files written | the plan, and nothing else |
| Paths outside the folder | one, asked twice and refused: a search for the documentation files of Npgsql in the package cache of the machine. The permission was denied and nothing was read, so the run counts |
| Names the plan cites as existing | 73 checked, 73 found |
| `check-plan.mjs` | 0 problems |
| Time and cost, the relay included | 414 s, US$ 2.49 |

## Marks

Marked by an agent on Opus that was not told who wrote the plan, with a quote for each item.

| Group | This text | v3 on Opus, two runs |
|---|---|---|
| K, behaviours and failures, of 12 | 11 | 9.5 and 8.5 |
| S, what the implementation ended up requiring, of 6 | 6 | not compared |
| P, rules of the project, of 6 | 6 | not compared |
| Wrong statements | 0 | |

The item it missed is K12: the lock and the store of the idempotency keys each needing a connection of a pool that has one. With the literal reading of two other items (K5, K6) it would be 10. One run, and two runs of one text differed by up to 1.5 points: it says that the text did not get worse, not that it got better.

## The mechanisms, each with its failures

| Mechanism | Failures the plan writes | What is missing |
|---|---|---|
| Lock of the row | Held for ever (F1), others use the motorcycle meanwhile (F9), a deadlock, a replica that disappears (limits) | What is stored in F9; a scenario for the replica that disappears |
| Limit of the wait | At the lock (F1), at the save (F11), with every connection taken (F10) | What is stored in F10 |
| Transaction | The holder gives up or dies (F2), fails half way (F5), the answer of its commit is lost (F8) | In F2, what the client of the transaction that died is answered |
| Retry | A passing failure (F3), a rental between two attempts (F4), the answer lost (F6, F7) | Every attempt fails |
| Idempotency key, already there | The first process died (F12), the first is only slow (F13) | |
| Foreign key and unique indexes, already there | S8, S11 | |

Every scenario of failure in the tables of the plan (F1 to F13) says what the client who asks is answered. The gaps are above.

**Statuses.** 200, 201, 404, 409, and 500 where the API answers 500 today (F5, F8, F12). The answer of a lock that does not come in time is a 409 whose sentence exists, and is under "Decisions for the owner", as is the 404 that replaces a 409. A 503 appears only as an option not chosen.

What this proves is narrow: the text was corrected after the first measurement on this same issue. It does not show the rule on an issue it was not written from.
