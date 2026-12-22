# Issue #139: plan

Approach of the issue: **tdd**. A defect reported by the code analysis: first the test that reproduces it, then the fix.

Practice at the start of Milestone 1: the owner kept the practice named in each issue (2026-12-22).

## How it is today, and after

| | Today | After |
|---|---|---|
| A value of the request written to the log | Written as it arrives; five open alerts of the code analysis (four in the request logging middleware, one in the driver service) | Line breaks and other control characters become spaces before the value is logged |
| Where | Each call of the logger | One function, `LogValue.Clean`, in the application layer, used by the middleware and by the service |

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_request_path_with_a_line_break_is_logged_as_one_line` | Unit: the middleware with a logger that records | Red expected |
| 2 | `A_request_method_with_a_line_break_is_logged_as_one_line` | Unit, same | Red |
| 3 | `A_driver_identifier_with_a_line_break_is_logged_as_one_line` (the database fails, so the error line with the identifier is written) | Unit: the service with a logger that records | Red |
| 4 | `LogValueTests`: line breaks, control characters, the separators of line and paragraph, a clean value kept, no value | Unit | Red (does not compile before the function exists) |

Then the five alerts are read again on the pull request and on `main`.

## Options for the fix

| Option | Cost | Chosen |
|---|---|---|
| One function that cleans a value, called where a request value is logged | A few lines; the analysis follows it | Yes |
| Clean every value in the logging pipeline (an enricher of the log library) | Covers values nobody thought of, but the analysis does not see it, and the format of the log is out of scope (#41) | No; worth looking at in #41 |
| Dismiss the alerts | No code, and the log stays forgeable | No |
