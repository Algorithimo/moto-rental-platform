# Issue #161: result

## What was done

- A rate limit for each client address: a fixed window, `RateLimit:PermitsPerMinute` (100), answered 429 with `Retry-After` and the envelope of the application. The address is the rightmost entry of `X-Forwarded-For`, the one the ingress appends, or the address of the connection. The health endpoints are not limited.
- A limit of size: `RequestLimits:MaxJsonBodyBytes` (64 KB) for every endpoint but the upload of the photo, which takes `RequestLimits:MaxPhotoBytes` (5 MB). Over the limit the answer is 413, with or without a declared length, and nothing is stored.
- The settings are in the versioned `appsettings.json` and in the table of the README. RK-01 and RK-12 carry a dated note; ratings unchanged.

## Proof

| Criterion | Proof |
|---|---|
| Over the limit: 429 with `Retry-After`, served again after the window | `A_client_over_the_limit_is_answered_429_with_Retry_After_and_is_served_again_after_the_window`, `Two_clients_do_not_share_a_limit_and_the_rightmost_forwarded_address_is_the_client` (integration); `evidence/03-burst.txt` (local, on Kestrel: 100 answers 200 and 30 answers 429) |
| A JSON body or a photo over its limit: 413 and nothing stored | `A_json_body_over_the_limit_is_answered_413_and_nothing_is_stored`, `A_photo_over_the_limit_is_answered_413_and_nothing_is_stored` (no row, no folder, the driver unchanged), `A_photo_of_the_largest_size_is_accepted` |
| The health endpoints are not limited | `The_health_endpoints_are_never_limited` |
| The limits are settings, listed in the README | `LimitSettingsTests`, `VersionedSettingsTests.The_versioned_settings_state_the_limits`, the README |
| Verified at the public URL | `evidence/06-public-url.txt`, after the deploy |

Red first: `evidence/01-red.txt`. Whole suite on the branch rebased on `main`, run by the orchestrator: 232 unit and 89 integration pass (`evidence/04-suite-merged.txt`; baseline 220 and 77). A reviewing agent approved it and broke three things on purpose, each caught: the limiter on `/health`, the leftmost entry of the header, the limit of the photo ignored. Characterization against `main`: identical.

## Differences from the plan

- `Retry-After` is the whole window (60), not the seconds left: the limiter of the framework tells no more. A client that waits what it was told is served.
- A setting more than planned, `RateLimit:WindowSeconds` (default 60, absent from the versioned settings), because the limiter does not take the clock of the tests.
- The suite turns the limiter off in its shared host (one client sends more than 100 requests a minute); the limiter is proven in hosts of its own.

## Open points for the owner

- **The numbers** (100 a minute, 64 KB, 5 MB) were chosen under the instruction to follow the recommended option. They are settings.
- **A forged address where there is no ingress.** Locally and in Compose a client writes the rightmost entry of `X-Forwarded-For` itself and gets a new allowance each time. At the public URL the rule depends on the ingress appending the address it saw; the burst at the public URL confirms it.
- **A gap in the tests.** Removing only the limit of the photo in the middleware leaves the tests green, because the controller still answers 413: no test proves that an upload of twice the limit is refused without being read whole.
- **The name `PermitsPerMinute`** stops being exact when `WindowSeconds` changes; only the tests change it.

## What was learned about the practice

The scenarios of a limit are about the edge: one under, one over, one exactly at it, each with and without a declared length. The in-memory server of the tests has no limit of its own, so a limit that relies on the web server alone would pass the suite and prove nothing; the short burst on the real server closed that gap.
