# Business use cases

Version 1.16, 2027-01-02 (1.16 says that the live channel of the API exists, #69; 1.15 says that UC-12 has its screen, which asks again, #70; 1.14 says that UC-10 and UC-11 have their screen, #37; 1.13 says that UC-08 and UC-09 have their screen, #36; 1.12 says that the charge is found by the id of the rental, #350; 1.11 counts UC-14 as existing, #43; 1.10 says what of UC-14 exists, #42; 1.9 says that UC-05 has its screen, #34; 1.8 counts UC-12 as partial, with the confirmation received and recorded once, #68; 1.7 counts UC-09 as existing, with the licence photo asked before the rental, #57; 1.6 counts UC-07 as existing, with JPEG accepted and the content checked, #24; 1.5 counts UC-05, UC-08 and UC-11 as existing, #281 (D171, confirmed by the owner on 2026-12-29); 1.4 adds to UC-11 the refusal of a date after the expected end, #266; 1.0 accepted at the LCO gate; 1.1 updates the state of UC-09, UC-10 and UC-11 after #5; 1.2 updates UC-09 and UC-11 after #64; 1.3 adds to UC-11 the refusal of a date before the day of the return, #206). Steps 4 and 5 of the method ([scope.md](scope.md)). Derived from the [business process model](process.md) v1.0. Accepted under the owner's standing instruction; confirmed by the owner with the go of the LCO gate on 2026-12-22.

A business use case says what an actor achieves, in the language of the business. It names no screen, endpoint or data format; those belong to the system use cases (#85).

## Conventions

- **Today** says how much of the use case the code already does: *Exists*, *Partial* (it runs, with a known divergence) or *Planned* (no code yet), followed by the issues that complete it. The source is [diagnosis.md](diagnosis.md).
- The main flow describes the use case as the goal needs it. Where the code differs today, "Today" says so.
- Rules are the business rules of the process model (BR-).

## Overview

| # | Use case | Actor | Goal step | Process | Today |
|---|---|---|---|---|---|
| UC-01 | Register a motorcycle | Administrator | 1 | P1 | Exists |
| UC-02 | Consult the fleet | Administrator | 1 | P1 | Exists |
| UC-03 | Correct a plate | Administrator | 1 | P1 | Exists |
| UC-04 | Remove a motorcycle | Administrator | 1 | P1 | Exists |
| UC-05 | Consult notifications | Administrator | 2 | P1 | Exists |
| UC-06 | Sign up as a driver | Driver | 3 | P2 | Exists |
| UC-07 | Send the licence photo | Driver | 3 | P2 | Exists |
| UC-08 | See available motorcycles and plans | Driver | 4 | P3 | Exists |
| UC-09 | Rent a motorcycle | Driver | 4 | P3 | Exists |
| UC-10 | Simulate a return | Driver | 5 | P4 | Exists |
| UC-11 | Return a motorcycle | Driver | 5 | P4 | Exists |
| UC-12 | Pay the amount due | Driver | 5 | – | Partial |
| UC-13 | Sign in | Administrator, Driver | 1 | – | Planned |
| UC-14 | Follow a rental end to end | Operator | 6 | – | Exists |
| UC-15 | Store a notification | Notification consumer | 2 | P1 | Exists |

"Goal step" is the step of the happy path in [roadmap.md](roadmap.md). A use case with no process ("–") has no as-is process because the code does not have it yet; the issue that builds it draws the process.

## Package A: fleet

### UC-01 Register a motorcycle

- **Actor:** Administrator
- **Goal:** Put a motorcycle into the fleet so it can be rented.
- **Main flow:**
  1. The administrator informs identifier, year, model and plate.
  2. The platform checks the data and that no motorcycle has that plate.
  3. The platform records the motorcycle and announces the registration (UC-15).
- **Exceptions:**
  - Invalid year or plate format: refused, nothing recorded.
  - Plate already in the fleet: refused.
- **Rules:** BR-01, BR-02, BR-03, BR-04
- **Today:** Exists. Since #56 the announcement is recorded with the motorcycle and cannot be lost

### UC-02 Consult the fleet

- **Actor:** Administrator
- **Goal:** Find motorcycles, all or by plate.
- **Main flow:**
  1. The administrator asks for the motorcycles, optionally with part of a plate.
  2. The platform shows the motorcycles that match.
- **Exceptions:**
  - No motorcycle matches: an empty list.
- **Rules:** none of the numbered rules
- **Today:** Exists

### UC-03 Correct a plate

- **Actor:** Administrator
- **Goal:** Fix a plate that was registered wrong.
- **Main flow:**
  1. The administrator informs the motorcycle and the new plate.
  2. The platform checks the format, that no other motorcycle has it and that the motorcycle is not rented.
  3. The platform records the new plate.
- **Exceptions:**
  - Motorcycle with an active rental: refused.
  - Plate of another motorcycle: refused.
- **Rules:** BR-01, BR-02, BR-05
- **Today:** Exists

### UC-04 Remove a motorcycle

- **Actor:** Administrator
- **Goal:** Take out of the fleet a motorcycle registered by mistake.
- **Main flow:**
  1. The administrator informs the motorcycle.
  2. The platform checks that it was never rented.
  3. The platform removes it.
- **Exceptions:**
  - Motorcycle with any rental on record: refused.
- **Rules:** BR-06
- **Today:** Exists

### UC-05 Consult notifications

- **Actor:** Administrator
- **Goal:** See which motorcycles of the cutoff year were registered.
- **Main flow:**
  1. The administrator asks for the notifications.
  2. The platform shows the ones stored, newest first.
- **Exceptions:**
  - None stored: an empty list.
- **Rules:** BR-04
- **Today:** Exists. The API lists the stored notifications since #20, and the screen of them since #34

### UC-15 Store a notification

- **Actor:** Notification consumer
- **Goal:** Keep, for later consultation, each registration of a motorcycle of the cutoff year.
- **Main flow:**
  1. The consumer receives the announcement of a registered motorcycle.
  2. It checks the year against the cutoff year.
  3. When it matches, it stores a notification; otherwise it discards the announcement.
- **Exceptions:**
  - The announcement cannot be processed after the attempts allowed: it is set aside, not lost.
  - The same announcement arrives twice: stored once.
- **Rules:** BR-04
- **Today:** Exists. Since #21 the cutoff year is a setting and the same announcement is stored once; since #22 a worker process does it, apart from the API; since #56 an announcement waits when the broker is down and is sent later

## Package B: driver registration

### UC-06 Sign up as a driver

- **Actor:** Driver
- **Goal:** Be registered so a motorcycle can be rented.
- **Main flow:**
  1. The driver informs name, company number, birth date, licence number and category.
  2. The platform checks the data and that no driver has that company or licence number.
  3. The platform records the driver.
- **Exceptions:**
  - Under 18, or invalid company or licence number: refused.
  - Company or licence number already registered: refused.
- **Rules:** BR-07, BR-08, BR-09, BR-10
- **Today:** Exists

### UC-07 Send the licence photo

- **Actor:** Driver
- **Goal:** Prove the licence, so the registration is complete.
- **Main flow:**
  1. The driver sends a photo of the licence.
  2. The platform checks that it is a PNG, BMP or JPEG image.
  3. The platform keeps the file and links it to the driver; a new photo replaces the old one.
- **Exceptions:**
  - File missing or in another format: refused.
- **Rules:** BR-11
- **Today:** Exists. Since #24 the content is checked, the photo is kept in a storage of its own and the one before is removed

## Package C: rental

### UC-08 See available motorcycles and plans

- **Actor:** Driver
- **Goal:** Choose what to rent, knowing the price.
- **Main flow:**
  1. The driver asks what can be rented.
  2. The platform shows the motorcycles with no active rental and the plans with their daily rates.
- **Exceptions:**
  - No motorcycle free: an empty list, plans still shown.
- **Rules:** BR-14, BR-15
- **Today:** Exists. The API answers the plans and the motorcycles available since #19, and the screen shows them since #36

### UC-09 Rent a motorcycle

- **Actor:** Driver
- **Goal:** Have a motorcycle for a number of days at a known total.
- **Main flow:**
  1. The driver chooses a motorcycle and a plan.
  2. The platform checks the licence category and photo, that the driver has no active rental and that the motorcycle is free.
  3. The platform creates the rental starting on the next day, with the daily rate, the expected end and the total.
- **Exceptions:**
  - Category B only: refused.
  - Driver already with an active rental: refused.
  - Motorcycle rented by someone else, even at the same moment: refused.
  - No licence photo: refused.
- **Rules:** BR-12, BR-13, BR-14, BR-15, BR-16, BR-17, BR-18
- **Today:** Exists. The licence photo is asked since #57. The same moment is covered since #64. The screen since #36

### UC-10 Simulate a return

- **Actor:** Driver
- **Goal:** Know what a return on a given date would cost, before deciding.
- **Main flow:**
  1. The driver informs a return date.
  2. The platform shows the days used, the penalty or the extra charge, and the final amount, without changing the rental.
- **Exceptions:**
  - Rental not active: refused.
  - Date before the start of the rental: refused.
- **Rules:** BR-19, BR-20, BR-21
- **Today:** Exists (the refusal of a date before the start since #5; the screen since #37)

### UC-11 Return a motorcycle

- **Actor:** Driver
- **Goal:** End the rental and know the amount due.
- **Main flow:**
  1. The driver informs the return date.
  2. The platform calculates the final amount with the penalty for an early return or the charge for extra days.
  3. The platform closes the rental and records the end date; the motorcycle is free again.
- **Exceptions:**
  - Rental already returned, even at the same moment: refused.
  - Date before the start of the rental: refused.
  - Date before the day the return is registered, or after the expected end when that day is not today: refused.
- **Rules:** BR-19, BR-20, BR-21
- **Today:** Exists (the same moment since #64; a date before today since #206; a date after the last day accepted since #266; the screen since #37)

### UC-12 Pay the amount due

- **Actor:** Driver
- **Goal:** Settle the rental and see that the payment was confirmed.
- **Main flow:**
  1. After the return, a payment provider charges the driver.
  2. The provider tells the platform that the payment was confirmed.
  3. The platform records the payment once and the driver sees the confirmation without refreshing.
- **Exceptions:**
  - The same confirmation arrives twice: recorded once.
  - A confirmation that does not come from the provider: refused.
- **Rules:** none of the numbered rules
- **Today:** Partial. The platform asks the provider for the charge after each return (#320; the provider is a simulator, built by #67; no real money), receives the confirmation, records it once and refuses one that is not of the provider (#68). The driver sees it on a screen with no reload: the screen of the payment reads the state again every 5 s (#70, step 1). The live channel of the API exists (#69); a screen that listens to it is planned: #70, step 2

## Package D: access and operation

### UC-13 Sign in

- **Actor:** Administrator, Driver
- **Goal:** Be recognised, so each person does only what their role allows.
- **Main flow:**
  1. The person signs in at the identity provider.
  2. The platform recognises the role: administrator or driver.
  3. From then on the administrator manages the fleet and the driver acts on their own data only.
- **Exceptions:**
  - Not signed in: nothing but the public pages.
  - Signed in with the wrong role for the action: refused.
- **Rules:** BR-22
- **Today:** Planned. #26 to #30, #32

### UC-14 Follow a rental end to end

- **Actor:** Operator
- **Goal:** See everything that happened to one rental, across the parts of the platform.
- **Main flow:**
  1. The operator takes the id of a rental or of a motorcycle and asks for its traces.
  2. The operator opens one of them in the monitoring panel, which shows the path of that request through the API, the database and the messages.
- **Exceptions:**
  - Nothing is kept about that id: the operator is told so.
- **Rules:** none of the numbered rules
- **Today:** Exists, on the local stack. The operator finds the traces of a rental or of a motorcycle by its id (`MotorcycleRental/follow.sh`, #43) and opens each one in the dashboard of traces (#41, #42), as [the how-to](follow-a-rental.md) says. A rental is several traces, each request for its charge among them (#350)

## Traceability

Steps of the goal to use cases:

| Goal step | Use cases |
|---|---|
| 1 | UC-01, UC-02, UC-03, UC-04, UC-13 |
| 2 | UC-05, UC-15 |
| 3 | UC-06, UC-07 |
| 4 | UC-08, UC-09 |
| 5 | UC-10, UC-11, UC-12 |
| 6 | UC-14 |

Processes to use cases:

| Process | Use cases |
|---|---|
| P1 | UC-01, UC-02, UC-03, UC-04, UC-05, UC-15 |
| P2 | UC-06, UC-07 |
| P3 | UC-08, UC-09 |
| P4 | UC-10, UC-11 |
| No as-is process yet | UC-12, UC-13, UC-14 |

Counts by identifier: UC 15

Counts: 15 use cases (13 exist, 1 partial, 1 planned), 40 steps of main flow, 27 exceptions. Business rules used: 22 of 22; every rule of the process model is applied by at least one use case.

## Decisions taken in this document

- Use cases the code did not have at the first version are included (UC-12, UC-13, UC-14), because the goal needs them; they entered as "Planned" (what each is today is in "Overview") and trace to a step of the goal, not to an as-is process.
- The storing of a notification is its own use case (UC-15) with the consumer as actor, because nobody asks for it: it happens as a consequence of UC-01.
- Paying (UC-12) belongs to step 5 of the goal as the story added on 2026-12-20; the payment provider is simulated and the use case says so.
- Cancelling a rental is not a use case: no rule or step of the goal asks for it.
