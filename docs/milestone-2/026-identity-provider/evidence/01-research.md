# Research of #26, 34 questions

Asked and answered on 2026-12-29 from the pages linked in each answer; the date of each answer is that day. "Inferred" means that no page says it: it comes from reading code or from reasoning, and nothing was run for the research. The answers were read through a tool that summarises, so the links that the record cites were opened again on the same day ([05-links-opened.txt](05-links-opened.txt)) and sentences of the pages were searched. The review then found a number cited from a page that does not have it (the 50,000 free users, cited from the pricing page, is in the questions page), so each figure of the record was searched again in the page its link points to.

**After the research, the check** ([02-token-check.txt](02-token-check.txt)) proved answers 3, 4, 5, 7, 8 and 9 and showed that the default role must be written as in a file exported by Keycloak ([03-first-form-of-default-role.txt](03-first-form-of-default-role.txt)). One wrong name in the file stopped the start of Keycloak ([04-wrong-realm-file.txt](04-wrong-realm-file.txt)), which answer 10 left open.

**What the second opening changed:** the price of the first paid plan of Auth0 (answer 23) was not found again in the page, so the record does not state it.

## 1. Keycloak: which version, image and licence?

26.8.4, published 2026-12-21; quay.io/keycloak/keycloak:26.8.4 (tag not opened on Quay); Apache 2.0; download page mentions no paid edition (no sentence "none is needed"). https://www.keycloak.org/downloads ; https://github.com/keycloak/keycloak/releases/tag/26.8.4 ; https://github.com/keycloak/keycloak/blob/26.8.4/LICENSE.txt

## 2. Does a role reach the access token by default, and where?

Yes: scope `roles` writes realm_access.roles to the access token, not the ID token. No default top-level `roles` (inferred). https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/OIDCLoginProtocolFactory.java

## 3. Can the role be written in a top-level list called roles?

Yes, claim.name=roles, multivalued="true" (else only the first role is written). https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/UserRealmRoleMappingMapper.java ; same folder OIDCAttributeMapperHelper.java, AbstractUserRoleMappingMapper.java ; https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/utils/RoleResolveUtil.java ; https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/TokenManager.java ; https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/utils/KeycloakModelUtils.java ; deprecation https://github.com/keycloak/keycloak/blob/26.8.4/docs/documentation/upgrading/topics/changes/changes-26_8_0.adoc

## 4. Is the API in aud, and can it be added?

Yes to both: API not in aud by default; Audience mapper adds any custom value. included.client.audience with a missing/disabled client is silently not added; included.custom.audience needs no client. https://www.keycloak.org/docs/latest/server_admin/index.html#audience-support ; https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/AudienceProtocolMapper.java ; https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/AccountRoles.java

## 5. Is sub in the token?

`sub` by default yes, from scope `basic` since version 25. File need not name `basic` if no `clientScopes` list and the client has neither defaultClientScopes nor optionalClientScopes (inferred; K1 proves). https://github.com/keycloak/keycloak/blob/26.8.4/docs/documentation/upgrading/topics/changes/changes-25_0_0.adoc ; https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/services/managers/RealmManager.java ; https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/utils/RepresentationToModel.java

## 6. How long do the token and the session last by default?

Access token 300 s; idle session 1800 s; longest 36000 s (cite the code; the guide states no defaults). https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/Constants.java ; https://github.com/keycloak/keycloak/blob/26.8.4/model/storage-private/src/main/java/org/keycloak/storage/datastore/DefaultExportImportManager.java ; https://github.com/keycloak/keycloak/blob/26.8.4/docs/documentation/server_admin/topics/sessions/timeouts.adoc

## 7. Does a renewed token lose a role that was taken away?

Yes, inferred (roles loaded from current mappings); K4 is the proof. https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/services/util/DefaultClientSessionContext.java

## 8. Can a person sign up alone, with no mail server?

Yes, self-registration; "no mail server with Verify email off" inferred. Keep verifyEmail false locally. https://www.keycloak.org/docs/latest/server_admin/index.html#con-user-registration_server_administration_guide

## 9. Which roles does a new account get, and a person of the file?

New accounts get default-roles-<realm>; `driver` can be put inside. People in the file: NO. https://github.com/keycloak/keycloak/blob/26.8.4/model/storage-private/.../DefaultExportImportManager.java (createUser) ; https://github.com/keycloak/keycloak/blob/26.8.4/model/jpa/src/main/java/org/keycloak/models/jpa/JpaUserProvider.java (addUser)

## 10. How is a realm file read at start?

Reads /opt/keycloak/data/import: yes, only .json, no sub-folders, name <realm>-realm.json; skips an existing realm. Wrong file stops the start: docs do not say; likely (inferred), #27 sees it. A name not ending in .json is ignored with a debug line only. https://www.keycloak.org/server/importExport ; https://www.keycloak.org/server/containers

## 11. Can the file take a value from a variable?

${NAME}: yes, "for any realm configuration"; password covered (inferred). Value goes in raw: letters and digits only. Missing variable: not found. https://www.keycloak.org/server/importExport

## 12. Can the file fix the sub of a person?

`id` in the file becomes `sub`: yes, by code. https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/mappers/SubMapper.java

## 13. Can a person add a field to their profile that becomes a claim?

Undeclared profile field: no by default, ignored; and the mapper reads roles, not attributes. https://github.com/keycloak/keycloak/blob/26.8.4/docs/documentation/server_admin/topics/users/user-profile.adoc

## 14. Where are the accounts kept?

Default dev-file (H2) under data/h2, not for production, goes with the container. PostgreSQL 16 supported (14 to 18). https://www.keycloak.org/server/db

## 15. How much memory?

Container limit at least 750 MB; 2 GB recommended for smaller production. https://www.keycloak.org/server/containers

## 16. Can the browser and the API use two addresses with one issuer?

Yes: KC_HOSTNAME full URL + KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true. By code issuer and authorization endpoint use the public address, token endpoint and keys the internal one. https://www.keycloak.org/server/hostname ; https://www.keycloak.org/server/all-config ; https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/OIDCWellKnownProvider.java

## 17. Does a token survive signing out?

Yes, inferred: local validation learns nothing of a sign-out. https://www.keycloak.org/securing-apps/oidc-layers ; https://github.com/keycloak/keycloak/blob/26.8.4/docs/documentation/server_admin/topics/threat/compromised-tokens.adoc

## 18. Is Azure AD B2C still sold?

Azure AD B2C closed to new customers since 2025-05-01; existing supported until at least May 2030; External ID presented as next generation.

https://learn.microsoft.com/azure/active-directory-b2c/faq ; https://learn.microsoft.com/entra/external-id/customers/faq-customers

## 19. What does Entra External ID cost?

Entra External ID: first 50,000 monthly active users free; add-ons have no free tier. Next user USD 0.03 per the GA announcement (launch price 0.01625 until May 2025). TODAY'S PRICE NOT CONFIRMED (pricing page returned "$-"). Azure subscription required for billing; 30-day trial tenant needs none.

https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing ; https://azure.microsoft.com/en-us/pricing/details/microsoft-entra-external-id/ ; https://techcommunity.microsoft.com/blog/microsoft-entra-blog/announcing-general-availability-of-microsoft-entra-external-id/3974961 ; https://learn.microsoft.com/entra/external-id/customers/how-to-create-external-tenant-portal

## 20. Is there a way to run Entra External ID with no internet?

Offline/emulator: not found (one Learn search, only cloud tenants). Write "no official emulator found", not "does not exist".

## 21. How do roles work in Entra External ID?

Entra: assigned app roles arrive in claim `roles` of the token (page says "security token", not "access token"). Automatic role at sign-up: not found; documented ways: admin center or Microsoft Graph. A custom authentication extension (REST API you host) can add claims at token issue; not confirmed that it may write `roles`.

https://learn.microsoft.com/entra/external-id/customers/how-to-use-app-roles-customers ; https://learn.microsoft.com/entra/external-id/customers/reference-group-app-roles-support ; https://learn.microsoft.com/entra/identity-platform/custom-extension-overview

## 22. What are sub and the token life in Entra?

Entra: `sub` differs per application; `oid` is the same across applications of a tenant (needs scope profile). Access token life can be set, also in external tenants: MINIMUM 10 MINUTES, max 23:59:59, default random 60-90 min. So the five minutes of D183 cannot be kept there. Registering the API again would change every `sub` (inference).

https://learn.microsoft.com/entra/identity-platform/access-token-claims-reference ; https://learn.microsoft.com/entra/identity-platform/configurable-token-lifetimes ; https://learn.microsoft.com/entra/external-id/customers/concept-supported-features-customers

## 23. What does Auth0 cost, and does the free plan allow roles?

Auth0 Free: up to 25,000 MAU, 5 Actions + Forms; row "Role Management" says not available on Free. First paid (B2C Essentials) from USD 35/month at 500 MAU. Not settled whether Free blocks user roles completely (limits page: 1,000 roles per tenant, no exception by plan).

https://auth0.com/pricing ; https://auth0.com/docs/troubleshoot/customer-support/operational-policies/entity-limit-policy

## 24. Can Auth0 write a claim called roles?

Auth0: an Action is the documented way to put roles in the token; built-in RBAC adds only `permissions`. `roles` is on the RESTRICTED list: a claim with that name is dropped without failing the sign-in, so in practice a namespaced (URL) name is needed. So D182's top-level `roles` cannot be written there: the API needs the claim NAME as a setting for section 8 item 10 ("no code") to stay true. Offline: three deployment options, all managed; none self-hosted listed.

https://auth0.com/docs/secure/tokens/json-web-tokens/create-custom-claims ; https://auth0.com/docs/manage-users/access-control/sample-use-cases-actions-with-authorization ; https://auth0.com/docs/get-started/apis/enable-role-based-access-control-for-apis ; https://auth0.com/docs/deploy-monitor/deployment-options

## 25. What does OpenIddict cover?

OpenIddict: Apache-2.0; stable 7.10.1 includes net10.0; covers only the protocol, user authentication left to the implementer (sign-up pages too: inference).

https://www.nuget.org/packages/OpenIddict.AspNetCore ; https://documentation.openiddict.com/introduction

## 26. Are the endpoints of ASP.NET Core Identity a provider?

ASP.NET Core Identity endpoints: tokens proprietary, not JWT; page says not meant to be an identity provider or token server ("not OpenID Connect": inference). Text from the 11.0 view, applies to net8.0 or later.

https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization

## 27. What does Duende IdentityServer cost?

Duende: production needs a licence; cheapest paid (Lite) USD 480/month billed yearly. Community Edition free in production after approval (company < USD 1M revenue and < USD 3M capital, or non-profit budget < USD 1M; own use only). Development, tests and PERSONAL PROJECTS need no licence: so "paid" is not by itself the reason to leave it out.

https://duendesoftware.com/pricing ; https://duendesoftware.com/products/communityedition

## 28. Which Terraform providers exist?

Terraform: keycloak/keycloak 5.12.0 (2026-12-23, community tier, source in the Keycloak organisation); hashicorp/azuread 3.10.0 (2026-09-24, official; coverage of External ID NOT CONFIRMED); auth0/auth0 1.66.0 (2026-12-21, partner). Also microsoft/msgraph 0.6.0 (2026-10-01, partner; not checked for External ID).

https://registry.terraform.io/v1/providers/keycloak/keycloak ; .../hashicorp/azuread ; .../auth0/auth0 ; .../microsoft/msgraph ; https://raw.githubusercontent.com/hashicorp/terraform-provider-azuread/main/CHANGELOG.md

## 29. What does the .NET library check in a token by default?

AddJwtBearer checks signature, issuer, audience, expiry by default: yes. ClockSkew 300 s: a five-minute token works for about ten. ValidateIssuerSigningKey false by default (about the key itself, not the signature). An http:// authority throws InvalidOperationException unless RequireHttpsMetadata = false (matters for Keycloak over HTTP in Compose, #27/#28).

https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/TokenValidationParameters.cs ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/ValidatorUtilities.cs ; https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerPostConfigureOptions.cs

## 30. How does .NET read a role claim?

MapInboundClaims true by default (`roles`->ClaimTypes.Role, `sub`->ClaimTypes.NameIdentifier). MapInboundClaims=false AND RoleClaimType="roles": RequireRole reads `roles`. Setting only one of the two breaks it (inference).

https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.jwtbearer.jwtbeareroptions?view=aspnetcore-10.0 ; https://learn.microsoft.com/en-us/aspnet/core/security/authentication/claims?view=aspnetcore-10.0 ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.JsonWebTokens/ClaimTypeMapping.cs ; https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authorization/Core/src/RolesAuthorizationRequirement.cs

## 31. What does the API answer when it cannot read the keys?

CONTRADICTS THE PLAN. Keys cannot be read -> 401 error="invalid_token" by default, no exception (IDX20803 caught, IDX10261 logged, then IDX10500). A client sees "your token is bad" when the provider is down. Either #28 writes code and a test for the 500, or the row says 401. #28 could tell them apart in OnAuthenticationFailed/OnChallenge but would have to ask the configuration manager (inference). With no token: 401, no key read. A public request that CARRIES a token probably waits for the fetch too, if the scheme is the default one (inference).

https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerHandler.cs ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.JsonWebTokens/JsonWebTokenHandler.ValidateToken.cs ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Protocols/Configuration/ConfigurationManager.cs

## 32. How are the keys refreshed, and how long does a request wait?

Keys read again every 12 h plus a small random delay, in the background; if it fails, old keys stay. Unknown key: asks for a refresh in the background, so the first request probably gets 401 (inference). First forced refresh immediate; later ones need 5 min since the last (RefreshInterval): "401 once and accepted when repeated" is NOT guaranteed; an invented key id could use up that refresh (inference). BackchannelTimeout 1 minute per HTTP call; with no keys, each request with a token tries again, one at a time behind a lock, ignoring the caller's cancellation; metadata and keys are separate calls, waits add up (inference): #28 must set BackchannelTimeout.

https://github.com/dotnet/aspnetcore/blob/release/10.0/src/Security/Authentication/JwtBearer/src/JwtBearerOptions.cs ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Tokens/BaseConfigurationManager.cs ; https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Protocols/Configuration/ConfigurationManager.cs

## 33. What do the standards say about the password grant and PKCE?

RFC 9700 (January 2025) 2.4: the password grant "MUST NOT be used" (so "advises against" is too weak). 2.1.1: public clients MUST use PKCE; confidential RECOMMENDED. OAuth 2.1 not published: Internet-Draft 18 of 2026-12-11.

https://www.rfc-editor.org/rfc/rfc9700.html ; https://datatracker.ietf.org/doc/draft-ietf-oauth-v2-1/

## 34. What identifies a person?

RFC 7519 4.1.2: `sub` locally unique in the issuer or globally unique. OIDC Core 2: locally unique, never reassigned within the issuer; 5.7: iss+sub the only stable identifier, e-mail must not be used.

https://www.rfc-editor.org/rfc/rfc7519.html ; https://openid.net/specs/openid-connect-core-1_0.html

# Added after the review

## 35. Where is the number of free users of Entra External ID?

In the questions page: free for the first 50,000 monthly active users. https://learn.microsoft.com/en-us/entra/external-id/customers/faq-customers . The pricing page states the need of an Azure subscription for billing and has no such number. https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing

## 36. What does the import of a realm file give a person written in it?

No default roles: the person is added with `addDefaultRoles` false (https://github.com/keycloak/keycloak/blob/26.8.4/model/storage-private/src/main/java/org/keycloak/storage/datastore/DefaultExportImportManager.java#L1037-L1066); a role of `realmRoles` that does not exist is created (https://github.com/keycloak/keycloak/blob/26.8.4/server-spi-private/src/main/java/org/keycloak/models/utils/RepresentationToModel.java#L934-L947). The default user profile requires e-mail, first name and last name of a user (https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/resources/org/keycloak/userprofile/config/keycloak-default-user-profile.json), and the password grant refuses an account with something left to do. All three seen in step K7 of [the check](02-token-check.txt).

## 37. When does the import not create the scopes of Keycloak?

When the file has a `clientScopes` list (https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/services/managers/RealmManager.java#L703-L705); the scope `basic`, which carries `sub`, is one of them (https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/protocol/oidc/OIDCLoginProtocolFactory.java#L625). Read in the source, not seen running.

## 38. What is Microsoft Entra ID for employees, and how do requests wait for the keys?

A workforce tenant configuration is for employees, https://learn.microsoft.com/en-us/entra/external-id/tenant-configurations . With no keys yet, requests wait on a lock one after the other (inferred from https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/8.19.2/src/Microsoft.IdentityModel.Protocols/Configuration/ConfigurationManager.cs).

