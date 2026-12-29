# Use case points

This is the estimate of 2026-12-22: the state of the code it tells is that of that day, and the state of today is in the [business use cases](business-use-cases.md).

Version 1.3, 2026-12-29 (1.3 tells the recount with the system use cases, #85, in a note of section 8; no total changes. 1.2 says so here, dates the column of the state, counts UC-15 as partial on that day and adds a note to T2, #281; 1.1 counts the third exception of UC-11, added by #206; 6 transactions are still average, so no total changes). 1.0 of 2026-12-22. Step 6 of the method ([scope.md](scope.md)). Derived from the [business use cases](business-use-cases.md) v1.0. Accepted under the owner's standing instruction; confirmed by the owner with the go of the LCO gate on 2026-12-22.

## Result

**128.6 use case points.** This is an estimate of functional size, not a measurement and not a forecast of hours. Every weight is a table value of the method; every rating from 0 to 5 is a judgement of the assistant, with its reason beside it, and the owner may change any of them.

| | Value |
|---|---|
| Actors (UAW) | 11 |
| Use cases (UUCW) | 130 |
| Unadjusted points (UAW + UUCW) | 141 |
| Technical factor (TCF) | 0.96 |
| Environment factor (ECF) | 0.95 |
| **Use case points (UUCP × TCF × ECF)** | **128.6** |

## 1. Method

Use case points, as proposed by Gustav Karner in 1993: actors and use cases are weighted by complexity, and the sum is adjusted by thirteen technical factors and eight environment factors.

- Actor: simple 1 (another system through a defined interface), average 2 (another system through a protocol, or a person at a text interface), complex 3 (a person at a graphical interface).
- Use case: simple 5 (up to 3 transactions), average 10 (4 to 7), complex 15 (more than 7). Here a transaction is a step of the main flow or an exception of the use case, as counted in the business use cases.
- TCF = 0.6 + 0.01 × the sum of weight × rating. ECF = 1.4 − 0.03 × the sum of weight × rating.

## 2. Actors (UAW)

| Actor | Complexity | Weight | Why |
|---|---|---|---|
| Administrator | Complex | 3 | A person using screens (the administrator screens of Milestone 2) |
| Driver | Complex | 3 | A person using screens |
| Operator | Complex | 3 | A person using the monitoring panel |
| Identity provider | Simple | 1 | Another system reached through a defined interface (OIDC) |
| Payment provider | Simple | 1 | Another system that calls a defined interface (webhook); simulated in this project |
| **Total** | | **11** | |

The notification consumer is an actor of the business use cases and is not counted here: it is a part of the system being sized, not something outside it. The message broker, the database and the file storage are infrastructure, counted in factor T1.

## 3. Use cases (UUCW)

| Use case | Name | Steps | Exceptions | Transactions | Complexity | Weight | On 2026-12-22 |
|---|---|---|---|---|---|---|---|
| UC-01 | Register a motorcycle | 3 | 2 | 5 | Average | 10 | Exists |
| UC-02 | Consult the fleet | 2 | 1 | 3 | Simple | 5 | Exists |
| UC-03 | Correct a plate | 3 | 2 | 5 | Average | 10 | Exists |
| UC-04 | Remove a motorcycle | 3 | 1 | 4 | Average | 10 | Exists |
| UC-05 | Consult notifications | 2 | 1 | 3 | Simple | 5 | Planned |
| UC-06 | Sign up as a driver | 3 | 2 | 5 | Average | 10 | Exists |
| UC-07 | Send the licence photo | 3 | 1 | 4 | Average | 10 | Partial |
| UC-08 | See available motorcycles and plans | 2 | 1 | 3 | Simple | 5 | Planned |
| UC-09 | Rent a motorcycle | 3 | 4 | 7 | Average | 10 | Partial |
| UC-10 | Simulate a return | 2 | 2 | 4 | Average | 10 | Partial |
| UC-11 | Return a motorcycle | 3 | 3 | 6 | Average | 10 | Partial |
| UC-12 | Pay the amount due | 3 | 2 | 5 | Average | 10 | Planned |
| UC-13 | Sign in | 3 | 2 | 5 | Average | 10 | Planned |
| UC-14 | Follow a rental end to end | 2 | 1 | 3 | Simple | 5 | Planned |
| UC-15 | Store a notification | 3 | 2 | 5 | Average | 10 | Partial |
| **Total** | | | | | | **130** | |

## 4. Technical complexity (TCF)

| Factor | What it asks | Weight | Rating | Reason |
|---|---|---|---|---|
| T1 | Distributed system | 2 | 4 | API, worker, broker, database, file storage and a front end, in the cloud |
| T2 | Response time or throughput objectives | 1 | 2 | No target is stated; a cache is planned for the most read query (note of 2026-12-29: NFR-16 states a target since the LCO gate; the factor was not rated again) |
| T3 | End-user efficiency | 1 | 2 | Few screens, short flows |
| T4 | Complex internal processing | 1 | 2 | The pricing of a return is the only calculation |
| T5 | Reusable code | 1 | 1 | Nothing is built to be reused elsewhere |
| T6 | Easy to install | 0.5 | 3 | One command locally, deploy by pipeline, one command to tear down |
| T7 | Easy to use | 0.5 | 3 | A visitor must walk the happy path without help |
| T8 | Portable | 2 | 2 | Two brokers and two file storages behind interfaces (local and cloud) |
| T9 | Easy to change | 1 | 3 | Layers enforced by architecture tests |
| T10 | Concurrent | 1 | 4 | Simultaneous rentals and returns, repeated requests, repeated webhooks |
| T11 | Security features | 1 | 4 | Sign-in with roles, data bound to the person, signed webhooks, no secret in the repository |
| T12 | Direct access for third parties | 1 | 3 | The payment provider calls the platform; the identity provider is called |
| T13 | Special user training | 1 | 0 | None |

Sum of weight × rating: 36. TCF = 0.6 + 0.01 × 36 = 0.96.

## 5. Environment (ECF)

| Factor | What it asks | Weight | Rating | Reason |
|---|---|---|---|---|
| E1 | Familiarity with the process | 1.5 | 2 | The method was adopted this week and is being learned |
| E2 | Application experience | 0.5 | 3 | The domain is small and its code already exists |
| E3 | Object-oriented experience | 1 | 4 | The main language of the owner |
| E4 | Lead analyst capability | 0.5 | 3 | One person with an assistant; no dedicated analyst |
| E5 | Motivation | 1 | 5 | A portfolio project of the owner |
| E6 | Stable requirements | 2 | 3 | The backlog is approved, but stories were added twice in three days |
| E7 | Part-time staff | -1 | 4 | One person, outside working hours |
| E8 | Difficult programming language | -1 | 2 | .NET is known; Angular and the cloud services are being learned |

Sum of weight × rating: 15. ECF = 1.4 − 0.03 × 15 = 0.95.

## 6. Calculation

UUCP = 11 + 130 = 141. UCP = 141 × 0.96 × 0.95 = 128.6.

## 7. Next to the backlog

The backlog adds up to at most 189 hours (the sum of the upper bounds of its 76 issues on 2026-12-22: 45, 43, 81, 15 and 5 per milestone). Karner's proposal of 20 hours per point would give 2,572 hours for 128.6 points. The backlog is about 1.5 hours per point.

The two numbers do not measure the same thing, and neither is corrected by the other:

- The 20 hours per point came from teams of people building a system from nothing, with their meetings, management and rework inside the figure. Here one person works with an AI assistant that writes most of the text and code.
- Part of the size is already built: of the 130 use case points, 45 belong to the 5 use cases the code already does, and 5 more use cases are partly done.
- The hours of the backlog are upper bounds of small issues, not a forecast, and no issue of code has been done yet to compare a bound with a real time.
- The artifacts are written in a reduced form (see [scope.md](scope.md)).

What the estimate is for in this project: it gives a size that does not depend on how the backlog was cut, so that at the end of each milestone the hours actually spent can be set against it. No productivity figure is claimed before that.

## 8. Premises and limits

- The count uses business use cases, which are coarser than system use cases; the method is usually applied to the latter. It will be recounted when the system use cases exist (#85) if their transactions change a weight.
- Note of 2026-12-29 (#85): the recount was made by the script of #85 over the [system use cases](system-use-cases.md), for each business use case whose system use cases are all detailed, counting the steps of the main flow, the alternative flows and the exceptions; a system use case of several business use cases counts in each. The transactions are: UC-01 8, UC-02 8, UC-05 11, UC-06 16, UC-07 10, UC-08 13, UC-09 26, UC-10 12, UC-11 25, UC-12 21 and UC-13 12. All eleven would be complex (15): UC-02, UC-05 and UC-08 would go from 5 to 15, and UC-01, UC-06, UC-07, UC-09, UC-10, UC-11, UC-12 and UC-13 from 10 to 15. UC-03, UC-04, UC-14 and UC-15 are not detailed and keep theirs. The table and the total stay as estimated (D192): the number grew with the detail of the writing, and with the alternative flows, which the count of section 1 leaves out.
- Ratings are judgements. Changing one rating by one point moves the result by at most 2.7 points (a technical factor of weight 2) or 8.1 points (an environment factor of weight 2).
- The technical and commercial proposal (steps 7 and 8 of the method) is not applicable: there is no external client and nothing is sold. Recorded in [scope.md](scope.md) and as decision D2 in [milestones.md](milestones.md).

## 9. Traceability

| From | To | Result |
|---|---|---|
| Use cases counted | [Business use cases](business-use-cases.md) | 15 of 15; steps and exceptions equal the ones in that page |
| Actors counted | Actors of the business use cases and of the goal | 5: 3 people and 2 outside systems; the notification consumer left out with the reason |
| Hours of the backlog | Issue sizes on GitHub | 189 hours, the sum that [roadmap.md](roadmap.md) showed on 2026-12-22 |
