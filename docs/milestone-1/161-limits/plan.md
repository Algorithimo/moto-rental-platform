# Issue #161: plan

Approach of the issue: **bdd+tdd**. Behaviour a client perceives changes: the scenarios first, then each as a test, red, green, refactor.

Practice: the owner kept the practice named in the issue on 2026-12-24 (BDD and TDD, plus a short local burst).

## How it is today, and after

| | Today | After |
|---|---|---|
| Requests of one client | No limit: 300 in a row were all answered 200 | 100 in a window of one minute for each client address; over it, 429 with `Retry-After` and the envelope of the application |
| Health endpoints | Answer | Unchanged: never limited, and they do not count |
| Body of a request | Only the default of the web server (30 MB) | 65536 bytes; over it, 413 and nothing stored |
| Licence photo | A file of 5 MB of zeros was accepted, and larger ones too | Up to 5242880 bytes; over it, 413, no file written and the driver unchanged |

## The numbers

Chosen by the orchestrator under the owner's instruction to follow the recommended option, open to change: they are settings.

| Setting | Value |
|---|---|
| `RateLimit:PermitsPerMinute` | 100 (fixed window of one minute, per client address; 0 or less turns the limiter off) |
| `RequestLimits:MaxJsonBodyBytes` | 65536 |
| `RequestLimits:MaxPhotoBytes` | 5242880 |

A fourth setting, `RateLimit:WindowSeconds` (default 60, not written in the versioned settings), exists so that a test waits seconds and not a minute: the limiter of the framework reads the real time and takes no `TimeProvider`.

## Options for the client address

Behind the ingress of the platform the connection comes from the ingress, not from the client.

| Option | Cost | Chosen |
|---|---|---|
| The rightmost entry of `X-Forwarded-For`, or the address of the connection with no header | No change of infrastructure; a few lines. Where there is no ingress (local, Compose) a client can write the header and get a new limit at will | Yes |
| `ForwardedHeaders` middleware turned on by an environment variable | Needs a change in `infra/api.json` | No |
| `RemoteIpAddress` only | Every client would share the address of the ingress, and so one limit | No |

## Scenarios

- Given a client under the limit, when it sends a request, then it is served.
- Given a client that spent its limit, when it sends another request, then it gets 429 with `Retry-After`; and when the window ends, then it is served again.
- Given two clients with different `X-Forwarded-For` addresses, when one spends its limit, then the other is served; the rightmost entry is the one that counts.
- Given any number of requests, when the health endpoints are asked, then they answer, and they do not spend the limit.
- Given a JSON body over the limit, when it is sent, then 413 and no row is stored.
- Given a photo over the limit, when it is sent, then 413, no file is written and the driver is unchanged.
- Given a photo of the largest size, when it is sent, then it is accepted.

## Test plan

| Level | Tests | Starts |
|---|---|---|
| Integration (`RequestLimitTests`) | One per scenario; sizes with and without a declared length; a body with no declared length under the limit is still read | Red against `main`; output in `evidence/01-red.txt` |
| Unit | `LimitSettingsTests` (defaults, each setting, a window that is not positive), `ClientAddressTests` (header, repeated header, blank entry, no address), `VersionedSettingsTests.The_versioned_settings_state_the_limits` | Written after the integration tests |

The suite is one client for the limiter, so `ApiFixture` turns it off; the tests of the limiter use their own host with a low limit.

Then the whole suite, a local burst (`evidence/03-burst.txt`), and after the merge the public URL (checked by the orchestrator after the deploy).
