# Milestone 2: Full stack and differentiators

When this milestone starts, the `NNN-short-name` folder of each of its issues, and the pages that belong to one of them, go here (see "Issue folder" of [CLAUDE.md](../../CLAUDE.md#issue-folder)). The pages of the whole project stay in [docs/](../).

The state of each issue is in [the milestone on GitHub](https://github.com/Algorithimo/moto-rental-platform/milestone/3).

The progress of the milestone, where a session resumes from, is in [roadmap-andamento.md](roadmap-andamento.md). Read the [threat model](../threat-model.md) before planning the sign-in (#26 to #29).

## Issues

#30 and #40, the published environment, were moved on 2026-12-29 to [Milestone 5: Migration to Azure](https://github.com/Algorithimo/moto-rental-platform/milestone/6).

- [#26](https://github.com/Algorithimo/moto-rental-platform/issues/26) ADR-0003: identity provider
- [#27](https://github.com/Algorithimo/moto-rental-platform/issues/27) Local identity provider in Compose with seeded admin and driver users
- [#28](https://github.com/Algorithimo/moto-rental-platform/issues/28) Protect the API with OIDC JWT validation and role policies
- [#29](https://github.com/Algorithimo/moto-rental-platform/issues/29) Bind the driver identity to the token
- [#303](https://github.com/Algorithimo/moto-rental-platform/issues/303) Decide who confirms a return, and what a return registered before its day charges
- [#302](https://github.com/Algorithimo/moto-rental-platform/issues/302) Audit the .NET tools and the base images for known vulnerabilities
- [#305](https://github.com/Algorithimo/moto-rental-platform/issues/305) Accept or treat three security limits the register already names
- [#31](https://github.com/Algorithimo/moto-rental-platform/issues/31) Angular 21 skeleton: standalone, signals, CI build and published
- [#32](https://github.com/Algorithimo/moto-rental-platform/issues/32) Angular login (OIDC) and role guards
- [#350](https://github.com/Algorithimo/moto-rental-platform/issues/350) Keep failed sends out of the motorcycle trace, and find the charge call by the rental id
- [#337](https://github.com/Algorithimo/moto-rental-platform/issues/337) Find why the event queue test with a silent database sometimes never sees the fourth failure, and correct the cause
- [#33](https://github.com/Algorithimo/moto-rental-platform/issues/33) Admin screen: motorcycle list and registration
- [#34](https://github.com/Algorithimo/moto-rental-platform/issues/34) Admin screen: notifications list
- [#35](https://github.com/Algorithimo/moto-rental-platform/issues/35) Driver screen: sign-up with CNH upload
- [#36](https://github.com/Algorithimo/moto-rental-platform/issues/36) Driver screen: available motorcycles, plan choice and start rental
- [#37](https://github.com/Algorithimo/moto-rental-platform/issues/37) Driver screen: return with simulated and final amount
- [#38](https://github.com/Algorithimo/moto-rental-platform/issues/38) End-to-end happy path test in the pipeline
- [#312](https://github.com/Algorithimo/moto-rental-platform/issues/312) List the available motorcycles within 100 ms at 100,000 motorcycles, with an index and a simpler total
- [#327](https://github.com/Algorithimo/moto-rental-platform/issues/327) Send standard security response headers
- [#39](https://github.com/Algorithimo/moto-rental-platform/issues/39) Redis cache for availability and plans with tested invalidation (deferred: [measured first](039-redis-cache/measurement.md), D184)
- [#41](https://github.com/Algorithimo/moto-rental-platform/issues/41) OpenTelemetry traces and metrics for HTTP and database
- [#42](https://github.com/Algorithimo/moto-rental-platform/issues/42) Propagate the trace through broker publish and consume
- [#43](https://github.com/Algorithimo/moto-rental-platform/issues/43) Monitoring view: follow one rental end to end
- [#66](https://github.com/Algorithimo/moto-rental-platform/issues/66) ADR-0005: payment confirmation by webhook and live updates by WebSocket
- [#67](https://github.com/Algorithimo/moto-rental-platform/issues/67) Payment provider simulator that sends signed webhooks
- [#320](https://github.com/Algorithimo/moto-rental-platform/issues/320) Ask the payment provider for the charge when a return is registered
- [#68](https://github.com/Algorithimo/moto-rental-platform/issues/68) Receive payment webhooks: signature check and idempotent processing
- [#69](https://github.com/Algorithimo/moto-rental-platform/issues/69) Live updates over WebSocket: payment confirmed, availability, notifications
- [#70](https://github.com/Algorithimo/moto-rental-platform/issues/70) Angular: live payment status, availability and notifications
- [#84](https://github.com/Algorithimo/moto-rental-platform/issues/84) Architecture overview: components, data model, endpoints and decisions
- [#85](https://github.com/Algorithimo/moto-rental-platform/issues/85) System use cases
- [#86](https://github.com/Algorithimo/moto-rental-platform/issues/86) Functional test cases
- [#87](https://github.com/Algorithimo/moto-rental-platform/issues/87) Executable prototype of the administrator and driver screens
- [#88](https://github.com/Algorithimo/moto-rental-platform/issues/88) UI test cases
- [#323](https://github.com/Algorithimo/moto-rental-platform/issues/323) Write the missing tests of what the API already does
- [#89](https://github.com/Algorithimo/moto-rental-platform/issues/89) Collaborations specification
- [#282](https://github.com/Algorithimo/moto-rental-platform/issues/282) Put the threat model of the system in the repository
