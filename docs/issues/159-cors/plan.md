# Issue #159: plan

Approach of the issue: **tdd**. Code with logic and no business scenario: the test list first, then red, green, refactor.

Practice: the owner kept the practice named in the issue on 2026-12-24 (TDD, with integration tests that read the headers of the answers).

## How it is today, and after

| | Today | After |
|---|---|---|
| Origins allowed to call the API from a browser | Any: one policy, `AllowAll`, with any origin, any method and any header, in every environment. A preflight from an unknown origin asking for `DELETE` gets `Access-Control-Allow-Origin: *` | Only the origins listed in the setting `Cors:AllowedOrigins`; methods and headers stay open, the origin is what is restricted. Blank entries are ignored |
| Versioned settings (`appsettings.json`, used by the published API and by the tests) | Nothing about CORS | `Cors:AllowedOrigins` empty: no answer carries `Access-Control-Allow-Origin` |
| Development settings | Nothing about CORS | `["http://localhost:4200"]`, the local address of the future front end (#31) |
| Where the setting is read | Not a setting | One small reader in the API, `CorsSettings.AllowedOrigins`, like `MessagingProviderSetting` |
| `infra/api.json` | No CORS setting | Unchanged: the published API keeps the empty default |
| README | Table of settings without CORS | One row for `Cors:AllowedOrigins` |

The environment `Testing` of the integration tests has no settings file of its own, so the host of the tests reads the versioned `appsettings.json`: a test with the default host exercises the versioned default.

## Test plan

| # | Test | Level | Starts |
|---|---|---|---|
| 1 | `A_preflight_from_an_unknown_origin_gets_no_allow_header`: `OPTIONS` with `Origin: https://evil.example` and `Access-Control-Request-Method: DELETE`, default settings | Integration (`ApiFixture`) | Red expected against `AllowAll`; output in `evidence/01-red.txt` |
| 2 | `A_simple_request_from_any_origin_gets_no_allow_header_by_default`: `GET /health` with an `Origin` | Integration | Red with `AllowAll` |
| 3 | `A_listed_origin_is_allowed_and_only_it`: a host from `ApiFixture.NewHost` with `Cors:AllowedOrigins:0 = https://app.example`; a preflight from it gets that origin back, one from another origin gets none | Integration | Red after 1 and 2 are green (the empty list allows nobody) |
| 4 | `The_versioned_settings_allow_no_origin`: the versioned `appsettings.json` read by the same reader gives an empty list | Unit, in `VersionedSettingsTests` (the file is already copied next to the unit tests) | Green with the setting written; shown failing by adding an origin to the file |
| 5 | `CorsSettingsTests`: `No_setting_allows_no_origin`, `Blank_origins_in_the_setting_are_ignored` | Unit of the reader | Red (the reader does not exist) |

Then the whole suite, and after the merge the public URL: a preflight from an unknown origin gets no allow header (acceptance criterion 3, checked by the orchestrator after the deploy).

## Options

| Option | Cost | Chosen |
|---|---|---|
| A setting with the list of origins, empty by default | A few lines and one row of the README; the front end of #31 adds its origin by setting | Yes |
| Keep `AllowAll` in Development only | No setting, but the name of the environment would decide behaviour, which the project ruled out (Patterns of `CLAUDE.md`: what the API does at its start is a setting) | No |
| Remove CORS entirely | Smallest change, but #31 needs a browser on another origin to call the API | No |
