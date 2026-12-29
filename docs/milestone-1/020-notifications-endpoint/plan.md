# Issue #20: plan

Approach of the issue: **bdd+tdd**. Done before #18 by the owner's choice of 2026-12-22 (D64), by an agent in its own copy of the repository; reviewed, run again and documented by the orchestrator.

## Behaviour

1. **Nothing stored.** When the administrator lists with no parameters, then an empty list, page 1, page size 20, total 0.
2. **Newest first.** Given three notifications stored in sequence, then they come from the newest to the oldest, each with its id, motorcycle, year, when it was stored, and the identifier, model and plate kept in the event.
3. **Two pages.** Given five notifications, when pages 1 and 2 of size 3 are asked, then 3 and 2 items, none repeated, total 5 in both.
4. **A page beyond the end.** Then an empty list with the total, even for the largest page number.
5. **The largest size.** A page size of 100 is accepted.
6. **Invalid paging.** Page 0 or negative, size 0, negative or above 100: refused with the messages "Page must be at least 1" and "Page size must be between 1 and 100", in the shape of the other validation errors.
7. **A kept event that cannot be read.** The notification is still listed, without the data of the motorcycle.
8. **Through the broker.** When a motorcycle of the cutoff year is registered, then the worker stores the notification and the endpoint lists it.

## Test plan

| # | Tests | Level | Started |
|---|---|---|---|
| 1 | `ListNotificationsRequestValidatorTests` (11 cases) and `NotificationServiceTests` (6) | Unit, fakes | Red: 14 failed against stubs |
| 2 | `NotificationListingTests` (11: scenarios 1 to 6) | Integration, real database | Red |
| 3 | `NotificationEndpointWithBrokerTests` (scenario 8) | Integration, real broker, worker host | Red |

## Decisions the issue left open

Route `GET /api/admin/notifications`; defaults page 1 and size 20, at most 100; the answer has `items`, `page`, `pageSize` and `total`; "stored at" is the creation time of the row; the order is by that time and then by id; counting, ordering and paging are done by the database.
