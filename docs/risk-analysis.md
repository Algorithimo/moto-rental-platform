# Risk analysis

Version 1.11, 2026-12-27 (1.11 adds RK-35, not foreseen, found by the security audit of Milestone 1 and fixed in #208; 1.10 adds RK-32, not foreseen, found by the security audit of Milestone 1 and fixed in #206; 1.9 notes on RK-01 that the two health addresses that ask the database count against the limit of requests, #209; 1.8 notes on RK-05 and RK-19 that the delay of the outbox can now be seen, #194; 1.7 adds RK-31, not foreseen, found by the review of #181 and fixed in #188; 1.6 notes on RK-30 that it happened again, #189; 1.5 notes on RK-27 that the measurement exists and that the risk happened, #138; 1.4 adds RK-30, not foreseen, found by the review of #180 and fixed in #185; 1.3 re-rates RK-06 and RK-07 and closes RK-26 at the review of Milestone 0; 1.0 accepted at the LCO gate; 1.1 adds RK-27 for the response-time target; 1.2 adds RK-28, not foreseen and found by the exploratory session of #59). Steps 11 and 12 of the method, the first of the test process ([scope.md](scope.md)). Derived from the [requirements specification](requirements-specification.md) v1.0. Accepted under the owner's standing instruction; to be confirmed at the LCO gate.

Testing in this project is ordered by risk: what is most likely to go wrong, and costs most when it does, is tested first and deepest. This register is the input of the [test plan](test-plan.md).

## 1. Method

Each risk has a probability and an impact from 1 to 3; the exposure is their product.

| | 1 | 2 | 3 |
|---|---|---|---|
| **Probability** | Needs an unusual situation | Happens in normal use sooner or later | True today, or certain without the mitigation |
| **Impact** | Something is untidy; no step of the happy path is affected | A step of the happy path gives a wrong result or stops | Money, security, or the public link itself |

Exposure 6 to 9 is **high**, 3 to 4 **medium**, 1 to 2 **low**. The values are judgements of the assistant from the diagnosis, not measurements; the owner may change any of them.

## 2. Distribution

| Level | Risks |
|---|---|
| High | 17 |
| Medium | 13 |
| Low | 3 |

By category: Security 6, Product 17, Delivery 5, Cost 1, Reputation 1, Project 1, Process 2.

## 3. Register

Ordered by exposure; RK-27 was added after the first version and sits with its level. "Divergence" is the number in the [process model](process.md).

| # | Risk | Category | P | I | Exposure | Requirement | Mitigation | Divergence |
|---|---|---|---|---|---|---|---|---|
| RK-01 | Anyone who reaches the API acts as the administrator or as any driver | Security | 3 | 3 | 9 High | FR-30, FR-31 | #26 to #30. #161 (2026-12-24): each client address has a limit of requests per minute and a request has a limit of size; neither asks who the caller is | 7 |
| RK-02 | A pricing rule changes by mistake and nobody notices, because no test covers the calculation | Product | 3 | 3 | 9 High | FR-23, FR-24, NFR-05 | #5, #6 | – |
| RK-03 | Licence photos are lost when the container restarts, and a file is accepted by its name alone | Security | 3 | 3 | 9 High | FR-13, NFR-09 | #24 | 9 |
| RK-04 | The API does not stay up in the cloud: it needs the broker at start, and its documentation page and schema depend on the Development environment | Delivery | 3 | 3 | 9 High | NFR-07 | #11, done on 2026-12-22: the image exists and a smoke test in the pipeline registers a motorcycle through it; it showed that `/health` answers 200 with no database and no broker, so a health check alone does not see this risk. Open until #15 | – |
| RK-05 | A registered motorcycle never produces its notification, because the event is published after the commit and can be lost | Product | 2 | 3 | 6 High | FR-06 | #56. #160 (2026-12-24): the event is built once, before the first attempt to publish, so every attempt carries the same id and a publish repeated by the retry is recognised by the consumer, which checks the id; the publish still happens after the commit until #56. #56 (2026-12-24): the event is stored in the same transaction as the motorcycle and sent by the worker until the broker confirms that it is in a queue; kept by a test with the broker stopped. To re-rate at the review of the milestone. What is left: an event waits for as long as no worker runs, which is the published environment until #23, and one that keeps failing holds the ones after it (`Attempts` and `LastError` of its row, and a warning in the log). #194 (2026-12-27): how long the first waiting event has waited, and how many times it was tried, is answered at `/health/outbox` with or without a worker; nothing alerts on it. Rating not changed | 1 |
| RK-08 | A return dated before the start is accepted and the amount is calculated on negative days | Product | 2 | 3 | 6 High | FR-25 | #5 | 3 |
| RK-09 | A rental starts on a date chosen by the client, not on the day after it is created | Product | 3 | 2 | 6 High | FR-18 | #5 | 2 |
| RK-10 | A driver rents without having sent the licence photo | Product | 3 | 2 | 6 High | FR-20 | #57 | 4 |
| RK-11 | User names and passwords stay in versioned settings and reach the public environment | Security | 2 | 3 | 6 High | NFR-03 | #10, #15 (done on 2026-12-22: no password in the settings files or in the Compose file, kept by a test; to re-rate at the review of the milestone) | – |
| RK-12 | The cloud account produces a bill nobody expected | Cost | 2 | 3 | 6 High | NFR-02 | #12 (done: ADR 0002) and #13 (done on 2026-12-22: budget with alerts and a teardown command, both run). The budget only warns. #16 (2026-12-22): the subscription is a free trial with the spending limit on; the meter of the environment is still to be read in the cost analysis. #18 (2026-12-23): the free trial restricts regions for some services; the environment moved to North Central US at the same prices. #161 (2026-12-24): the rate of each client address and the size of a request are limited at the public URL, which bounds what one client can make the platform do and store; it is no cap on the bill, because many addresses have a limit each | – |
| RK-13 | The runtime is out of support and stops receiving security fixes | Delivery | 3 | 2 | 6 High | NFR-04 | #4 | – |
| RK-14 | A payment confirmation is forged, or the same one is processed twice | Security | 2 | 3 | 6 High | FR-28 | #67, #68 | – |
| RK-15 | Public text claims what the code does not do | Reputation | 3 | 2 | 6 High | NFR-12 | #3, #50 | – |
| RK-16 | The plan is larger than one person finishes, and the public link never arrives | Project | 3 | 2 | 6 High | NFR-01 | The order of work puts the first public URL before everything else (#16); Milestone 3 is optional | – |
| RK-27 | An endpoint answers slower than the target of 100 ms, and the first request after a scale to zero is slower still | Delivery | 3 | 2 | 6 High | NFR-16 | Measurement against the target in the pipeline (#138); the cold start measured and reported apart. #138 (2026-12-26): the check exists and runs on demand. Foreseen and happened: in its first runs on `main` the creation of a rental answered 100.5 ms and 114.4 ms at the 95th percentile, and after a start from zero registration and sign-up were above 100 ms too; the cold start took 23.8 s (`docs/issues/138-response-time/result.md`). #192 (2026-12-27): the creation of a rental went from 7 trips to the database to 2 and answered 85.7 ms and 42.4 ms; every endpoint met the target with the process up for some minutes, and the return answered 109.4 ms in the first minutes after a deploy (`docs/issues/192-rental-creation-time/result.md`). Rating not changed until the end of the milestone | – |
| RK-28 | Input that no validator covers is accepted with a meaning nobody chose: a sign-up without a licence category is stored as category A, a return with no date is answered as a date before the start, and the parts of a late-return quote do not add up to its total | Product | 3 | 2 | 6 High | FR-10, FR-23, FR-24 | Not foreseen; found by the client agent on 2026-12-22 (#59). #129, #130 and #131 (done on 2026-12-22: reproduced and fixed), each starting with the test that reproduces it. A return dated in the future is accepted by decision (D47). Note of 2026-12-24 (#163): a value that only the database refuses (a NUL character in a text, a return date so far that the amount does not fit its column) was answered 400 with a generic sentence by the catch-all of the services and is now answered 500, because no validator covers it; since #132 (2026-12-24) it is answered 400 with the name of the field, proven by `ValuesTheDatabaseRefusesTests`. A motorcycle deleted and rented at the same moment had the same generic 400 and is not in this case: the foreign key is translated to the answer of the check in turn (400 for the delete, 404 for the rental). The session is repeated before a milestone closes | – |
| RK-32 | A late return declared with an earlier date is charged less than the days the motorcycle was out, because the date the driver declares is the only thing the amount depends on | Product | 3 | 2 | 6 High | FR-25 | Not foreseen; found by the security audit of Milestone 1 (commit 3e5d888) and there since the first version of the code. #206 (2026-12-27): reproduced and fixed; a return dated before the day it is registered is refused, kept by `ReturnDateFloorTests` (unit and integration). A date after today stays accepted (D47), and a motorcycle handed back on one day and registered on the next is charged for the next day. Probability 3 because it was simply true of the code; to re-rate at the review of the milestone | – |
| RK-17 | The same notification is stored twice when the broker delivers an event twice | Product | 2 | 2 | 4 Medium | FR-08 | #56. #160 (2026-12-24): the retry no longer makes a new event for each attempt to publish (three attempts carried three ids); all attempts carry one id, so the consumer, which checks the id and is guarded by a unique index, stores one notification. #56 (2026-12-24): publishing twice is now part of the design (a worker that dies between sending and marking sends again), and a test does it and finds one notification. To re-rate at the review of the milestone | – |
| RK-18 | A request sent twice by a client that got no answer has its effect twice | Product | 2 | 2 | 4 Medium | FR-22 | #73 (2026-12-24): a request that carries `Idempotency-Key` gets the answer of the first one and has one effect, kept by `IdempotencyTests`; without the key the rules of #64 still refuse the second. An edge stays: a process that dies between saving and keeping the answer ([ADR 0009](adr/0009-idempotency-key.md)). To re-rate at the review of the milestone | – |
| RK-19 | With scale to zero, the consumer does not wake on a message or a live connection is dropped | Delivery | 2 | 2 | 4 Medium | FR-29, NFR-08 | #22 (done on 2026-12-22: the consumer is a process of its own), #23, #66. #56 (2026-12-24): the worker also sends the events, so waking it by the length of the queue alone would never start: nothing enters the queue while it sleeps. #23 has to wake it by the outbox too, or keep one replica. #194 (2026-12-27): a consumer or sender that did not wake now shows as a growing age with no attempts at `/health/outbox`, answered by the API; rating not changed | – |
| RK-20 | A free allowance of the cloud ends and the public link stops answering | Delivery | 2 | 2 | 4 Medium | NFR-01, NFR-15 | #12 records the limits; #13 the alert | – |
| RK-21 | A dependency has a known vulnerability | Security | 2 | 2 | 4 Medium | NFR-06 | #10 | – |
| RK-22 | A conclusion reached by reading the code is wrong when the code runs | Process | 2 | 2 | 4 Medium | NFR-05 | #11 and #15 observe the start; #64 reproduces the races before fixing. Happened once, in #5 (2026-12-22): unit tests were green and the answer of the API had changed (a date with a time zone); caught by the characterization run before the merge. Happened again in #7 (2026-12-22): the solution built and the API ran, and a second host of the same code could not load a library whose version only the API declared; caught by the first run of the integration suite. And in #59 (2026-12-22): the sandbox was checked with `curl` and the agent itself refused the certificate chain; caught by the first real session. And in #180 (found on 2026-12-24, fixed on 2026-12-26): "today" was read as right because it asks the clock, and in a container, which runs in UTC, it was already the next day from 21:00 of Brasilia; caught by two runs of the characterization on each side of that hour | – |
| RK-23 | A check of the artifacts passes on the first pages and gives a wrong answer on a later one | Process | 2 | 2 | 4 Medium | NFR-12 | Tests of the checker; each check is seen failing once (found in #79) | – |
| RK-06 | One motorcycle is rented twice, or one driver holds two rentals, when requests arrive at the same moment | Product | 1 | 3 | 3 Medium | FR-21 | #64, done on 2026-12-22: reproduced (12 rentals from 12 requests) and closed by two partial unique indexes; kept by `ConcurrencyTests`. Re-rated at the review of Milestone 0 (2026-12-22): probability 2 to 1, because the protection is in the database and a test keeps it | 10 |
| RK-07 | One rental is returned twice at the same moment | Product | 1 | 3 | 3 Medium | FR-26 | #64, done on 2026-12-22: reproduced (12 returns accepted) and closed by the version of the row; kept by `ConcurrencyTests`. Re-rated at the review of Milestone 0 (2026-12-22): probability 2 to 1, because the protection is in the database and a test keeps it | 10 |
| RK-24 | The end date of a rental is never recorded | Product | 3 | 1 | 3 Medium | FR-24, DR-03 | #5 | 5 |
| RK-25 | The cutoff year is fixed in code and cannot follow the business | Product | 3 | 1 | 3 Medium | FR-07 | #21, done on 2026-12-22: the year is a setting. To re-rate at the review of the milestone | 8 |
| RK-29 | The published database is reached by someone who is not the platform: its firewall admits every address of Azure, and the migration job carries an identity that administers the database and can change every resource of the group | Security | 1 | 3 | 3 Medium | NFR-03 | #18 (2026-12-23): no password exists, the server accepts tokens of two identities only and the certificate of the server is verified. To evaluate before a beta version, as the owner asked: a private network, an identity of its own for the job, a role that owns the schema without administering the server (list in [milestones](milestones.md), under IOC). #162 (2026-12-24): the job signs in with an identity of its own that has no role on any resource, the identity of the pipeline is no longer an administrator, and the tables belong to a role with no login. Left: the private network; and the pipeline, as Contributor, can still change the job or the administrators of the server. Rating not changed | – |
| RK-35 | One document belongs to more than one driver: the company number or the licence number written in the digits of another script is stored as another value, so the check and the unique index see two numbers | Product | 1 | 3 | 3 Medium | FR-11 | Not foreseen; found by the security audit of Milestone 1 and there since the first version of the code. #208 (2026-12-27): reproduced and fixed; only the digits 0 to 9 count, one cleaning is used by the validator, the value objects and the search, kept by `DriverDocumentTests` and `DriverSignUpTests`. What is left: a driver stored before with other digits is kept and read as stored, and the same number in 0 to 9 can still be signed up once. Probability 1 because the cleaning is one and tests keep it | – |
| RK-26 | Two registrations of one plate at the same moment end in an unhandled error instead of a refusal | Product | 1 | 2 | 2 Low | FR-02 | #64, done on 2026-12-22: the violation of the unique index is answered as a refusal. Closed at the review of Milestone 0 (2026-12-22): delivered and kept by a test | 10 |
| RK-30 | One rule is written in two places that answer differently for the same input, so a valid request is refused: a birth date with an hour on the 18th birthday passed the validator and was refused by the entity | Product | 1 | 2 | 2 Low | FR-10 | Not foreseen; found by the review of #180 (2026-12-26) and there since the first commit. #185 (2026-12-26): reproduced and fixed; a test asks the validator and the entity about the same dates and requires one verdict. Probability 1 because that test keeps the birth date. Happened again in #189 (2026-12-26), with another effect: that a return date is a day was kept by the type of the column and not by the entity, so the answer of a return said the hour sent and the later read said the day; nothing was refused and no amount was wrong. Fixed in the entity; a test compares the answer of the return with the later read | – |
| RK-31 | A rule about a motorcycle and its rentals does not hold when requests arrive at the same moment: the plate changes while a rental is created, and the motorcycle ends rented with another plate | Product | 1 | 2 | 2 Low | FR-04 | Not foreseen; found by the review of #181 (2026-12-26) and there since the first version of the code. RK-06 is about two rentals, and its guards (unique indexes) do not see a change of plate. #188 (2026-12-26): reproduced and fixed; the change of plate, the delete and the creation of a rental lock the row of the motorcycle ([ADR 0011](adr/0011-motorcycle-row-lock.md)), kept by `PlateChangeRaceTests`. The delete had no such gap: the foreign key refused it | – |

## 4. The four highest, in plain words

- **RK-01.** Anyone who reaches the API acts as the administrator or as any driver. Today this is simply true of the code, and it touches security. Since #159 a browser on another origin is not allowed to call the API (CORS allows no origin by default, and the list is a setting), but that does not stop a client that is not a browser. Since #161 (2026-12-24) the requests of one address and their size are limited, which slows abuse and does not identify anyone. Since #209 (2026-12-27) `/health/ready` and `/health/outbox`, which ask the database, count against that limit too; of the health addresses, only `/health` is outside it. Mitigation: #26 to #30.
- **RK-02.** A pricing rule changes by mistake and nobody notices, because no test covers the calculation. Today this is simply true of the code, and it touches what a driver is charged. Mitigation: #5, #6.
- **RK-03.** Licence photos are lost when the container restarts, and a file is accepted by its name alone. Today this is simply true of the code, and it touches security. Since #158 (2026-12-24) the name of the stored file is made by the server, so a name sent by the client cannot write outside the storage folder. Mitigation of the rest: #24.
- **RK-04.** The API does not stay up in the cloud: it needs the broker at start, and its documentation page and schema depend on the Development environment. Today this is simply true of the code, and it touches the public link. Mitigation: #11, #15.

None of the four needs a new issue. Two are dealt with before the first public URL (#16): the pricing tests (#5) and the start in the cloud (#11, #15). The other two come after it: authentication (#26 to #30) and file storage (#24). Between #16 and those issues the public API is open to anyone and keeps files in a folder that disappears. At the LCO gate of 2026-12-22 the owner accepted this for that interval, because no real person or real data is involved; the README says so while it lasts (NFR-12).

## 5. Divergences of the process model

Every divergence is a risk here, or is explained.

| Divergence | Risk |
|---|---|
| 1 | RK-05 |
| 2 | RK-09 |
| 3 | RK-08 |
| 4 | RK-10 |
| 5 | RK-24 |
| 6 | Not a risk: a status that nothing sets cannot go wrong; it is dead code for #3 |
| 7 | RK-01 |
| 8 | RK-25 |
| 9 | RK-03 |
| 10 | RK-06, RK-07, RK-26 |

## 6. How the register is kept

- At the end of each GitHub milestone the risks are rated again: a mitigation that was delivered and tested lowers the probability, and the change is recorded with the date.
- A defect found is compared with this register in the same pull request: either a risk foreseen happened (its row gains the reference), or nobody foresaw it and a row is added. The share of defects that nobody foresaw is the honest measure of this analysis; no such figure exists yet.
- First entry of that kind: the defect of the artifact checker found in #79 was not foreseen. It is RK-23, added here.
- 2026-12-22, #5: a date of a new rental was returned with a time zone offset. Foreseen as RK-22; the row carries the reference.
- 2026-12-22, review of Milestone 0, approved by the owner: RK-06 and RK-07 go from high to medium (the mitigation of #64 was delivered and is kept by `ConcurrencyTests`); RK-26 is closed; RK-28 stays high, because the cases sent to #132 are open; RK-22 stays medium, because it happened a third time (#59). Defects of the milestone that nobody foresaw: the three cases of RK-28 and the one of RK-23.

- 2026-12-23, #18: the first deploy with the database failed because the runner of the pipeline could not reach it. Not foreseen. No row of its own: nothing was exposed, the deploy stopped. What it showed about the path to the database is RK-29, added here at the request of the owner.
- 2026-12-24, #162: the identity of the migration job in RK-29 is separated from the one of the pipeline. The row carries the note; it is rated again at the end of the milestone.
- 2026-12-24, #56: the publisher took a message as sent before the broker had it, and a message that no queue received was dropped in silence. Foreseen as RK-05, whose row carries the reference; found while designing the outbox, by a test that was red.
- 2026-12-24, #73: foreseen as RK-18, whose row carries the note. While building it, an answer cut because the client had left was stored and replayed as an empty success; found by its own test before it was delivered.
- 2026-12-26, #180: the day of the business was the day of the machine, so in the published environment a rental created after 21:00 of Brasilia started two days later, and a return sent with the offset of Brasilia at 22:00 of the last day was charged as late. Foreseen as RK-22, whose row carries the reference. Its effect is the one of RK-09 (a rental that does not start on the day after it is created), from another cause.
- 2026-12-26, #185: a birth date sent with an hour on the 18th birthday was accepted by the validator and refused by the entity. Not foreseen: no row described two places that keep one rule and disagree. RK-28 is input that no validator covers, and this input was covered and refused; RK-22 is a conclusion drawn by reading the code, and none was recorded about this rule. Added as RK-30.
- 2026-12-26, #189: the answer of a return, and of its simulation, carried the hour of the date sent, and the later read of the rental answered the day. It is there since the first commit; found by the work on #185. Taken as RK-30 happening again, whose row carries the reference: one rule, that a date of the domain is a day, kept in one place (the column) and not in the other (the entity).
- 2026-12-26, #188: a plate changed while a rental of the motorcycle was created. Not foreseen: #64 listed the rules that break under concurrent requests and missed this one, because it is about two tables. A row was added, RK-31.
- 2026-12-27, #206: a late return declared with a past date was charged by the date declared. Not foreseen: RK-28 is input that no validator covers, and here the input is valid and the rule did not exist; RK-08 is the date before the start, closed by #5. A row was added, RK-32.
- 2026-12-27, #208: a company number or a licence number written in other digits was accepted as another number. Not foreseen: RK-28 is input that no validator covers, and this input passed the validator, the value object and the unique index, which all agreed; RK-30 is two places that disagree. A row was added, RK-35.

## 7. Traceability

Counts by identifier: RK 33

| From | To | Result |
|---|---|---|
| Risks | Requirements | 33 of 33 point to a requirement |
| Risks | Mitigation | 33 of 33 have one, and each names an issue |
| Divergences | Risks | 9 of 10 are risks; divergence 6 is explained |
| Levels | Register | 17 high, 13 medium, 3 low |
