# Issue #180: result

## What was done

- The day of the business comes from the setting `Business:TimeZone` (IANA name, `America/Sao_Paulo` in the versioned settings), not from the machine. `BusinessClock` is a `TimeProvider` whose local zone is the zone of the business; the API registers it at its start, and `Today()` stays the one place that asks the day. An unknown or empty zone stops the start with a message that names the setting.
- A second place had the same defect and was not in the issue: a date sent with an offset (`...T22:00:00-03:00`) was converted by the framework to the zone of the machine, so in a container a return at 22:00 of the last day was charged as late. A date with an offset is now read as its day in the zone of the business (`Api/Requests/SentDateConverter.cs`). A date ending in `Z` is the day as written; a date with no hour is itself.
- The characterization counts its dates in the day of the business (`docs/issues/004-dotnet10/business-day.mjs`).
- The cause: commit 59f0da2 (#6) put "today" in one place and kept the local day of the machine, which was right while the API ran only in Brasilia. Recorded in the risk register as RK-22, a foreseen risk that happened.

## Proof

| Criterion | Proof |
|---|---|
| Machine in UTC at 23:30 of Brasilia: the rental starts on the next day of Brasilia | `BusinessDayTests` (unit): `A_rental_created_at_21_30_of_Brasilia_on_a_machine_in_UTC_starts_on_the_next_day_of_Brasilia` and the case at 02:30Z; the red before the fix in `evidence/01-red.txt` (expected the 25th, got the 26th) |
| The rule does not depend on the zone of the machine | The same table with the machine in UTC, Brasilia and Tokyo; through the API, two zones of business at one instant; the unit tests also ran in a Linux container with `TZ` in three zones; the image of the API ran in three zones (`evidence/04-container.txt`) |
| The characterization gives the same answers on each side of 21:00 local | The date function proven alone for instants on each side, in three zones (`evidence/05-scenario-day.txt`, repeated by the reviewer); before and after identical on one side (`evidence/07-characterization.txt`), and identical again in the run of the orchestrator. No run was made after 21:00 local |
| Verified at the public URL | `evidence/09-public-url.txt`, after the deploy |

Whole suite, run by the orchestrator: 338 unit and 240 integration pass (baseline 319 and 221).

## Review

Rejected once, approved at the second reading. The first reading found that the rule of a date ending in `Z` had no test (with the line changed, the whole suite stayed green), that the rule was written only in the plan, and that two answers had changed on a machine in Brasilia without being declared. The coding agent added the tests, each seen red (`evidence/08-review-red.txt`), and wrote the rule in the README and in the guide of the API; no production code changed in the correction.

## Differences from the plan

- The reading of a date with an offset was not in the issue; it is the same defect in another place.
- Three answers change on a machine in Brasilia, all for a date sent with an offset: the simulation and the return answer the day, not the date with its hour and offset; a birth date with an offset and an hour on the 18th birthday is accepted. Each is held by a test.
- The worker does not receive the setting: nothing in it asks the day.

## Found and not changed

A birth date sent with an hour and no offset on the 18th birthday (`2008-12-25T10:00:00`) passes the validator and is refused by `Driver.SetBirthDate`, which compares with the hour. It exists on `main` before this issue; reproduced by the reviewer with a throwaway test. Proposed as an issue of its own (open point PA-30).

## Open points for the owner

In `docs/roadmap-andamento.md`: PA-29 (the setting, and a date ending in `Z`), PA-30 (the older defect of the birth date).
