# Result of #26: ADR-0003, identity provider

[ADR 0003](../../adr/0003-identity-provider.md): Keycloak is the local identity provider; a role reaches the API in the claim `roles`; the published provider is left to #30. No code of the platform changed, so no request can show this change.

## Acceptance criteria

| Criterion | State | Evidence |
|---|---|---|
| The ADR names the provider for local and for cloud use, with links and consultation date | **Met in part**, by the choice of the owner: local named, published left to #30 (PA-86) | Sections "Decision", "What the published provider has to answer" and "Sources" of the record |
| The ADR states how roles reach the API token | Met | Section "How the role reaches the API token", beside [the check](evidence/02-token-check.txt) |

## The check with Keycloak

`node docs/milestone-2/026-identity-provider/evidence/token-check/check.mjs`, one throwaway container: [the output](evidence/02-token-check.txt) ends with 0 failed in 69 s. K1 to K6 as the plan expected, and K7 added after the review. `roles` held exactly `admin` or exactly `driver`, `account` was not in `aud`, `sub` was there with no `clientScopes` list, and the life was 300 s.

The container, the network and the image were removed at the end.

## What differs from the plan

- **The form of the default role.** With the composites inside `defaultRole`, the file was accepted and a new person got no role, with no message ([run](evidence/03-first-form-of-default-role.txt)). The form that works is the one Keycloak exports: the default role written among the roles of the realm. D183 did not change.
- **A wrong realm file stops the start.** Naming `uma_authorization` among the composites did it ([run](evidence/04-wrong-realm-file.txt)). The plan had this as not confirmed, for #27; one kind of mistake is now seen, and a missing variable is still open.
- **The K6 line of the first run failed** because another session removed a container of its own during the run; the script removes only its two names.
- The script looks at K4 after K5, so that the role it takes away does not reach the other steps.
- The record has one more row in "What the realm file needs", on the wrong composite, and says for each row whether it was seen or only read.
- The price of the first paid plan of Auth0 is not stated: it was not found when the link was opened again.

## Verification

Outputs in [06-verification.txt](evidence/06-verification.txt). V16 (the six checks) is of the pull request.

V15 found that the sequence drawing of section 2 of [architecture-target.md](../../architecture-target.md) did not render on GitHub. The cause was a `;` in a note, which the drawing language reads as the end of a statement; it is now a comma and "e", and the long note is broken in two lines because its end was cut ([before and after](evidence/07-sequence-drawing.txt)). This is one line more than the plan had for that page.

## The review

The first review refused `af4b91e` for sources: a figure cited from a page that does not have it, and facts "read in the source" with no link. Both are corrected, and three of those facts are now seen in step K7 of the check, on a second small realm (`probe-realm.json`), which the plan did not have. The check was run again for it (0 failed, 69 s), so the example token of the record is of that run.

## Left open

- PA-86 and PA-87, in the [progress page](../roadmap-andamento.md).
- D182 and D183 were taken under the standing instruction and wait for the confirmation of the owner.
- The texts for #26, #29 and #30 are in the [plan](plan.md), under "Texts for the issues".
- Not confirmed, with the issue that proves each: the table "Not confirmed" of the plan, minus what the check proved (rows 1 to 4).

## What was learned about the practice

Reading alone had left the claim of the role open, and running one container answered it in a minute and found a mistake in the planned realm file that no page told: a form of the default role that is accepted and does nothing.
