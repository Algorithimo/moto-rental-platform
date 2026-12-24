# Issue #159: result

## What was done

- CORS allows only the origins of the setting `Cors:AllowedOrigins` (`Api/Cors/CorsSettings.cs`, one named policy in `Program.cs`). The versioned `appsettings.json` lists none; `appsettings.Development.json` lists `http://localhost:4200`, the local address of the front end of #31. Blank entries are ignored.
- The README lists the setting in its table; RK-01 in `docs/risk-analysis.md` records that a browser on another origin can no longer call the API, while the risk itself (no login) stays with #26 to #30. References to `Program.cs` in `docs/diagnosis.md` follow the moved lines.
- `infra/api.json` sets nothing: the published API keeps the empty default.

## Proof

| Criterion | Proof |
|---|---|
| With the versioned settings, no answer carries `Access-Control-Allow-Origin` | `A_preflight_from_an_unknown_origin_gets_no_allow_header`, `A_simple_request_from_any_origin_gets_no_allow_header_by_default` (integration); red first in `evidence/01-red.txt`; `VersionedSettingsTests` checks the versioned file lists no origin |
| An origin named in the setting is allowed, and only it | `A_listed_origin_is_allowed_and_only_it` (integration, its own host) and `CorsSettingsTests` (unit) |
| Verified at the public URL | `evidence/04-public-url.txt`, after the deploy |

Whole suite on the branch, run by the architect: 176 unit and 73 integration pass. The deliberate break (`AllowAnyOrigin` back) was being run by the coding agent when the machine shut down; the architect found it uncommitted in the worktree and discarded it. The characterization against `main` is identical (`evidence/03-characterization.txt`).

## Differences from the plan

None.

## What was learned about the practice

TDD of a setting read before the host is built: the default is proven with the host of the tests, the listed origin with a host of its own (`ApiFixture.NewHost` with `UseSetting`), so one test cannot leak its setting into another.
