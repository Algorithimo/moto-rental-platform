# Issue #180: plan

Approach of the issue: **bdd+tdd**. A defect: first the test that reproduces it, then the fix.

## The defect

`Today()` was `clock.GetLocalNow().Date`: the day in the time zone of the machine. A container runs in UTC, so from 21:00 to 24:00 of Brasilia the platform was already on the next day. Reproduced with a fixed clock (`evidence/01-red.txt`): at 21:30 of 24 December in Brasilia, on a machine in UTC, a rental started on the 26th and not on the 25th.

**Where it came from.** `git log -S"GetLocalNow" --oneline` gives `3a50f0a` (Read "today" from the clock in one place, #6). The aim of #6 was one place to ask the day, so that the rules could be tested. It kept what `DateTime.Today` did before it, the local day of the machine; the plan of #6 says so ("the day in the time zone of the clock") and its test proves it. Then the API ran only on a machine in Brasilia, where that day is the right one. The image (#11) and the published environment (#16) came after, and nobody asked the question again.

**The same defect in a second place, found while planning.** The issue says the day of a return is counted the same way. A return does not ask what day it is: its day is in the request. But a date sent with an offset (`2027-01-03T22:00:00-03:00`) was converted by the framework to the time zone of the machine. In the container, a return at 22:00 of the last day was charged R$ 50 as late, and the simulation answered a date with an offset (`evidence/04-container.txt`, image "before", machine in UTC). It is fixed here, because the rule still depended on the machine.

## Decision

Taken by the orchestrator in the "recommended" mode of the owner; an open point for the owner to confirm.

| Option | Effect | Cost | Chosen |
|---|---|---|---|
| A setting with the time zone of the business, `Business:TimeZone`, default `America/Sao_Paulo` in the versioned settings | The rule is the same on every machine; an unknown name stops the start | One setting; the system must have the zone data (checked in the image) | Yes |
| The time zone of the containers (`TZ`) | No code | One line in the image and in each deploy; the rule depends on the environment, and a host that forgets the line is wrong in silence | No |

Where the zone lives:

| Option | Cost | Chosen |
|---|---|---|
| A clock of the business (`BusinessClock`, a `TimeProvider`) whose local zone is the one of the setting, registered by the host | One class. Every caller of `Today()`, every constructor and the clock of the tests stay as they are; the domain and the application know no setting (ADR 0005) | Yes |
| The zone as a second argument of `Today()` | Every service and validator that asks the day receives one more thing, and one that forgets it falls back to the machine | No |

- The setting is read by the API (`BusinessTimeZoneSetting`), at its start. The worker does not get it: no code that runs in it asks the day (it uses the clock for instants and waits only). A setting that nothing reads would be a promise nobody keeps.
- Audit timestamps stay in UTC and are not touched. The keys of #73 and the waits of the outbox use instants and timers, which `BusinessClock` passes on.
- A date of a request: one with an offset is a moment, and means the day it is in the time zone of the business. One with no offset is the day as written, as before. One that ends in `Z` is also the day as written, as before (open point below).

**Open point for the owner: a date that ends in `Z`.** `2027-01-02T01:00:00Z` is 22:00 of 1 January in Brasilia and is read as the 2nd, on every machine. Left as it is, because reading it as a moment would make `2027-01-01T00:00:00Z`, which is how many programs write the day 1, become 31 December: an early return, with a penalty. The documented format is `yyyy-MM-dd`, which has no such doubt. Other options: read it as a moment (cost: the case above), or refuse any date with a time (cost: clients that send one break).

## How it is today, and after

| | Before | After |
|---|---|---|
| Rental created at 21:30 of Brasilia, machine in UTC | Starts two days later | Starts on the next day |
| Age of a driver, year of a motorcycle, 21:00 to 24:00 of Brasilia, machine in UTC | Counted on the next day | Counted on the day of Brasilia |
| Return sent as 22:00 of the last day with the offset of Brasilia, machine in UTC | Late, R$ 50 | On time |
| Machine in Brasilia | | The same, except the three rows below, all of a date sent with an offset |
| `returnDate` in the answer of a simulation, sent as `2027-01-03T22:00:00-03:00` | `2027-01-03T22:00:00-03:00` | `2027-01-03T00:00:00`, the day |
| `returnDate` in the answer of a return, sent the same way | `2027-01-03T22:00:00-03:00` | `2027-01-03T00:00:00`; the stored row is the same |
| Birth date sent as `2008-12-25T10:00:00-03:00` on the 18th birthday | Refused by `Driver.SetBirthDate`, which compares the hour too | Accepted: it is read as the day. With an hour and no offset it is still refused, an older defect left to an issue of its own |

## Behaviour

(U) unit, with the instant and the zone of the machine fixed; (I) the API with a real PostgreSQL.

| # | Given | When | Then | Test |
|---|---|---|---|---|
| 1 | a machine in UTC, 21:30 of Brasilia on day D | a rental is created | it starts on D+1 | (U) `A_rental_created_at_21_30_of_Brasilia_on_a_machine_in_UTC_starts_on_the_next_day_of_Brasilia` |
| 2 | a machine in UTC | it is 20:59 and then 21:01 of Brasilia | the same business day | (U) `At_20_59_and_at_21_01_of_Brasilia_a_machine_in_UTC_is_on_the_same_business_day` |
| 3 | a machine in UTC, in Brasilia, in Tokyo | a rental is created at the same instant, on each side of the midnight of each zone | the same start | (U) `The_start_of_a_rental_does_not_depend_on_the_time_zone_of_the_machine` |
| 4 | every minute of two days | | the day changes at 00:00 of Brasilia and at no other minute | (U) `The_day_changes_at_midnight_of_Brasilia_and_only_there` |
| 5 | someone who turns 18 on day D | signs up at 23:50 of D-1 and at 00:10 of D, in Brasilia | refused, then accepted | (U) `A_driver_can_sign_up_from_the_midnight_of_Brasilia_of_the_18th_birthday` |
| 6 | someone born 100 years ago | the same two moments of the day after | accepted, then refused | (U) `The_limit_of_100_years_of_a_birth_date_moves_at_the_midnight_of_Brasilia` |
| 7 | a motorcycle of two years ahead | registered at 23:50 of 31 December and at 00:10 of 1 January | refused, then accepted | (U) `The_year_accepted_for_a_motorcycle_moves_at_the_midnight_of_Brasilia_of_the_new_year` |
| 8 | the last day of the plan, 22:00 | a return and a simulation, as a day, with the offset of Brasilia, with another offset | on time; from midnight on, one day late | (I) `A_return_on_the_last_day_of_the_plan_at_22_00_is_on_time` |
| 8a | the last day of the plan | the date is sent ending in `Z` | the day as written, with no conversion, in a business of Brasilia and of Tokyo | (I) the cases with `Z` of the same test |
| 8b | a return date with an offset | a simulation and a return | the answers and the stored row have the day, with no hour and no offset | (I) `A_return_date_sent_with_an_offset_is_answered_and_stored_as_the_day_it_is` |
| 8c | a birth date with an offset and an hour, on the 18th birthday | a sign-up | accepted, and answered as the day | (I) `A_birth_date_sent_with_an_offset_and_an_hour_on_the_18th_birthday_is_the_day_and_is_accepted` |
| 9 | the setting absent, Brasilia, Tokyo | a rental is created at one instant | the next day of that zone, and the text of the dates has no offset | (I) `A_rental_starts_on_the_next_day_of_the_zone_of_the_business_and_its_dates_have_no_offset` |
| 10 | an unknown or empty zone in the setting | the API starts | it stops, with a message that names the setting | (I) `An_unknown_time_zone_stops_the_start_and_names_the_setting` |
| 11 | a business in Lisbon, the nights when its clocks change | | the day is the one of the calendar there | (U) `In_a_zone_with_daylight_saving_the_day_is_the_one_of_its_calendar_on_the_nights_of_a_change` |
| 12 | code that waits or measures | | the instants and the timers are the ones of the machine | (U) `The_instants_the_timestamps_and_the_timers_are_the_ones_of_the_machine` |
| 13 | the versioned settings | | they state the zone, and it is the default | (U) `The_versioned_settings_state_the_time_zone_of_the_business` |

The callers of `Today()`: `RentalService` (1 to 3), `CreateDriverRequestValidator` (5, 6), `DriverService` (5), `CreateMotorcycleRequestValidator` and `MotorcycleService` (7).

**No test depends on the machine.** The unit tests fix the instant and the zone. Through the API the test takes the zone that the start of the API registered and proves the rule with two zones: were the machine asked, one of the two would fail on any machine. The unit tests also ran in Linux containers in three time zones (`evidence/06-suite.txt`).

## Characterization

`scenario.mjs` counts its dates with `business-day.mjs`: the day of Brasilia, and one instant for the whole run. The function is proven at instants on each side of the boundaries (`check-scenario-day.mjs`, `evidence/05-scenario-day.txt`); the answers before and after the change are compared in `evidence/07-characterization.txt`. What was recorded before is not rewritten.

## Verification

| What | Command | Evidence |
|---|---|---|
| The defect | the tests of the scenarios, before the code | `01-red.txt` |
| The suite | `dotnet test MotorcycleRental/MotorcycleRental.sln` | `06-suite.txt` |
| The three rules of a sent date that the review found with no test | the converter changed on purpose, before and without the rule | `08-review-red.txt` |
| Deliberate breaks | the code changed on purpose, one place at a time | `02-deliberate-breaks.txt` |
| The zone data in the image, and the API on machines in three zones | `bash docs/issues/180-business-day/container-check.sh <image> <zone>` | `04-container.txt` |
| References and artifacts | the two checkers | `03-references-and-artifacts.txt` |

At the public URL: after the deploy, by the orchestrator.
