# Moderato.AspNetCore.Bff

The server side of the cookie BFF of `@moderato-dev/shell` (`auth.ts`): OpenID Connect code flow + PKCE against any standards-compliant identity provider (the fake OIDC provider locally, Entra ID in Azure), a small `__Host-` session cookie that authenticates the API on the same host, `/bff/login`, `/bff/logout`, `/bff/user`, `/bff/schemes`, and the `X-CSRF: 1` rule. Several sign-in schemes end in the one session cookie (ADR-0036); with [`Moderato.AspNetCore.Identity`](Moderato.AspNetCore.Identity.md) the session's `sub` is the app user id and permissions come from its role providers. ASP.NET Core's cookie, OIDC and Negotiate handlers and ASP.NET Core Identity's `SignInManager` only (ADR-0006: no Duende).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Bff" />` in the host (opt-in, not in `Moderato.Layer.Host`: JWT-bearer-only hosts don't need the OIDC handler).
2. `builder.AddModeratoBff()` (binds `Moderato:Bff`) and a session store: `builder.AddModeratoBffSqlServerSessionStore("Default")` ([package](Moderato.AspNetCore.Bff.SqlServer.md); the Migrator creates the table), `app.UseModerato()` ([Moderato.Hosting](Moderato.Hosting.md)) then adds `app.UseModeratoBff()` after `UseAuthentication()`, `app.MapModeratoBff()` and `RequireBffCsrfHeader()` on the group of the module endpoints (`ISignInPipeline`); an ejected pipeline makes those calls itself.
3. Windows sign-in (`--auth windows`): `builder.AddModeratoBffWindowsSignIn()` after `AddModeratoBff()` adds the `windows` scheme (`AddNegotiate`: Kerberos/NTLM). Windows hosts only (IIS, HTTP.sys, Kestrel on Windows); Linux (Kerberos keytab) needs objectSid over LDAP: #166. IIS: Windows authentication on and Anonymous authentication enabled; HTTP.sys: `Authentication.AllowAnonymous = true` (`AutomaticAuthentication` is turned off: no Windows user per request, so the login endpoint challenges). `NegotiateOptions` stay ASP.NET Core's. Without `Authority` OpenID Connect is off and `windows` is the only sign-in. With `Moderato.AspNetCore.Identity` not yet: its validator stops the host (every sign-in must be an app user's).
4. Local sign-in (`--auth local`, in-app accounts): register ASP.NET Core Identity and a store (`AddIdentityCore<TUser>().AddSignInManager()` + a store; the identity module's EF Core store: [`Moderato.Modules.Identity`](Moderato.Modules.Identity.md)), then `builder.AddModeratoBffLocalSignIn<TUser>()` (with `AddDefaultTokenProviders()`) adds the `local` scheme on the [sign-in pages](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md). Identity's options apply (password rules, lockout: 5 failures → 5 min by default, `RequireConfirmedAccount`); Identity's own cookies are never used. Without `Authority` `local` is the only sign-in. Not with `Moderato.AspNetCore.Identity` yet (#123), like `windows`. The password check limits its attempts itself, with or without `UseRateLimiter()` or `RateLimiting.IsEnabled`: strict per client IP + user name, wide per client IP (`LocalSignInRateLimit`, per host instance). Behind a proxy: `UseForwardedHeaders` first, else everyone shares the wide limit. Every refusal hashes the password once (also an unknown, locked or passwordless account), so the time does not show which accounts exist; accounts with two-factor enabled get the second step of [Identity.TwoFactor](Moderato.Modules.Identity.TwoFactor.md); without that package they are refused (`two-factor-unsupported` in the log). Register and password reset are the app's endpoints on Identity's `UserManager<TUser>` (`CreateAsync`, `GeneratePasswordResetTokenAsync` + `ResetPasswordAsync`, an `IEmailSender<TUser>` for the link): no UI in the framework yet. A password someone else chose (invited user, first admin): set `HasOneTimePassword` of the account (`IOneTimePasswordAccount`, on `IdentityModuleUser`); the user then chooses an own one before there is a session, and the flag goes off. The session does not follow a password change until it expires (no security-stamp re-validation yet: #123).

## Use
```csharp
// Host (templates/app/src/ModeratoApp.Host/Setup: Platform.cs, SignIn.cs)
builder.AddModeratoDefaults(HostSettings.Cultures);
builder.AddModeratoMultiTenancy(tenants => tenants.UseSessionChoice());   // or UsePath, UseSubdomain, ...
builder.AddModeratoBff();            // the cookie BFF; bearer tokens instead: builder.AddModeratoBearer()
var app = builder.Build();
app.UseModerato();                   // UseModeratoBff() after authentication, MapModeratoBff(), the module group with RequireBffCsrfHeader()
```
```json
"Moderato": { "Bff": {
  "Authority": "http://localhost:8080/realms/app", "ClientId": "app-bff",   // public client; confidential: ClientSecret from user secrets / Key Vault
  "RoleClaimType": "realm_access.roles",
  "RolePermissions": { "teller": [ "accounts.read", "accounts.open" ], "auditor": [ "accounts.read" ] } } }
```
From a script (curl): the sign-in is a `form_post` hop: after the login form the provider answers an auto-submit form to `/bff/signin-oidc`; post its `code`, `iss`, `state` and `session_state` there with the same cookie jar.

Register at the identity provider: redirect URI `https://<host>/bff/signin-oidc`, post-logout redirect URI `https://<host>/bff/signout-callback-oidc`. The same two for every tenant path; with subdomains two per tenant until #246. Also let this client have refresh tokens (`offline_access`: [asked again](#asked-again-at-the-provider)), and for a sign-out at the provider either the back-channel logout URI `https://<host>/bff/backchannel-logout` (token type `logout+jwt`; the provider must reach the app) or, for Entra ID, the front-channel logout URL `https://<host>/bff/frontchannel-logout`, both with the session ID (`sid`) on.

## Contract (`auth.ts`)
|Request|Answer|
|-|-|
|`GET /bff/login?returnUrl=/x`|302 to the authorize endpoint (`response_type=code`, S256 `code_challenge`, `state`, `nonce`); signed in: 302 to `/x`|
|`GET /bff/login?scheme=<name>&returnUrl=/x`|Challenges that sign-in scheme (one of `/bff/schemes`); other names 400 `bff.unknown-sign-in-scheme`|
|`GET /bff/login?scheme=windows&returnUrl=/x`|401 `WWW-Authenticate: Negotiate`; the browser repeats the request with its token: session cookie (only the mapped claims, `sub` = SID), 302 to `/x`. No SID: 302 to `/sign-in-refused`, a warning log, no session. Negotiate only here, never per request|
|`GET /bff/login?scheme=local&returnUrl=/x`, and `/bff/login` when there is a choice (more schemes with a display name, or `local`)|302 to the sign-in page `/account?returnUrl=/x`. One provider only: straight to it|
|`/bff/sign-in…`|The sign-in page's own API ([below](#sign-in-flow))|
|`GET /sign-in-refused`|Where a sign-in ends that the provider or the app refused (access denied, sign-in policy); a page of the web app. `?reason=failed`: the answer of the provider could not be used (old or repeated, provider error), logged as a warning; the user starts again|
|`POST /bff/backchannel-logout` (`logout_token`)|The provider ends its session (`sid`) or all of the user (`sub`): 200; an invalid, old or unsigned token: 400 `{ "error": "invalid_request" }`, nothing ends. No cookie, no `X-CSRF`|
|`GET /bff/frontchannel-logout?iss=&sid=`|The same for one session, from a frame at the provider: 200; another issuer or no `sid`: 400|
|`GET /bff/login?tenant=<tenant id>&returnUrl=/x`|Asks for that tenant (also: the tenant the request names itself, `/t/acme/bff/login`; both and different: 400 `tenancy.tenant-conflict`). With `UsePath` a sign-in returns under the path of its tenant. Signed in there: 302 to `/x`; else a sign-in, which ends on `/bff/tenant-no-access` without a session when the user does not belong to it (persona: 403). An ID token without any tenant: `ITenantMembership` decides, which `AddModeratoIdentity` fills from its stored users; without it nobody belongs|
|`GET /bff/login` without `Authority`|Challenges the first additional sign-in scheme (`windows`, `local`)|
|`GET /bff/schemes` + `X-CSRF: 1`|200 `{ schemes: [{ name, displayName }] }`: OpenID Connect first (when `Authority` is set), then `AdditionalSignInSchemes` (`no-store`)|
|`GET /bff/signed-in`|The page the shell's session-expired dialog signs in to (`/bff/login?returnUrl=/bff/signed-in`, a new tab): posts `signed-in` on `BroadcastChannel('moderato-session')` and closes itself; static, `no-store`, CSP allows only its own script by hash (ADR-0047)|
|`GET /bff/signed-in?unlock=true` as `returnUrl` of a login|Opens a locked screen: the credentials are asked again (`prompt=login`), also with a session. The same user keeps the other sessions of the browser; another user ends them all. `&to=/x`: redirects there instead of closing|
|`GET /bff/signed-in?step-up=<what>` as `returnUrl` of a login|The extra step of a [sign-in requirement](Moderato.AspNetCore.Bff.SignInRequirements.md): asks the credentials again, also with a session. `&to=/x` as above|
|`GET /bff/sessions` + `X-CSRF: 1`|The user's own sessions and sign-ins, last first: `{ sessions: [{ id, scheme, signedInAt, lastSeenAt, isOpen, isCurrent, userAgent?, ipAddress? }] }`. From every `IUserSessions`|
|`DELETE /bff/sessions/{id}` · `DELETE /bff/sessions?keepCurrent=true`|204: ends one own session, or all (the others with `keepCurrent`), in every browser, in the tenant of the request|
|Callback `POST /bff/signin-oidc`|Session cookie, 302 to `returnUrl`; not a local path (`//host`, `/\host`, absolute, control characters) → `/`|
|`GET /bff/user` + `X-CSRF: 1`|200 `{ sub, name, email?, tenantId?, tenantSlug?, permissions[], logoutUrl, isTenantMissing?, signedInSecondsAgo, lockAfterSeconds? }` (`no-store`); no session 401. `isTenantMissing: true`: the app has tenants, this user has none and the address names none; without permissions the shell shows a page that says so. `sub` = `ICurrentUser.UserId` = the shell's `useAuth().user.id` (with identity: the app user id, #107)|
|`GET /bff/tenant-suspended`|The page a sign-in to a suspended tenant ends on (every provider; texts en, nl, fr, de); an open session of that tenant ends at its next request (401)|
|`GET /bff/tenant-no-access`|The page a sign-in ends on as a user outside the requested tenant (texts en, nl, fr, de)|
|`GET /bff/logout?sid=<id>&returnUrl=/x`|Ends the session of this tenant (app without tenants: also clears the cookie), 302 to `end_session_endpoint` (`id_token_hint`, `client_id`, `post_logout_redirect_uri`), then to `/x`. Signs out the current login's scheme only (`bff_scheme` claim, default OpenID Connect), and only when it can sign out (a persona: cookie only, 302 to `/x`)|
|`GET /bff/logout?sid=<id>&everywhere=true&returnUrl=/x`|Same, for every session of this browser, and clears the cookie|
|Logout with a missing or other `sid`|400 `bff.logout-session-mismatch`, session kept; without a session: 302 to `returnUrl`|
|Endpoint with `RequireBffCsrfHeader()`, cookie present, no `X-CSRF: 1`|400 `bff.csrf-header-required`, any method (GET and `QUERY` too)|
|`GET` with `OpenedByBrowserMetadata` (file download, preview), cookie present, no `X-CSRF: 1`|Passes with `Sec-Fetch-Site: same-origin` or `none` (address bar), which only the browser sets; else the same 400|
|Same, no cookie (bearer client, test sign-in, webhook)|Passes: no ambient credential to abuse|
|API without session / without permission|401 / 403 Problem Details, never a redirect|

Security events: with an `ISecurityEventRecorder` ([`Moderato.Modules.Identity`](Moderato.Modules.Identity.md)) every sign-in, own password chosen, own sessions ended (their number), sign-out (`everywhere=true`: once, in the tenant of the request) and refused sign-in is recorded: a refused password, a user outside the requested tenant (`other-tenant`) and a suspended tenant (`tenant-suspended`), the last two in that tenant; a failure to record fails the sign-in. Not a sign-out: a session that expired or was ended by the server. Not recorded: rate-limited attempts (logged only, else an attacker fills the audit log) and failures at the identity provider (it has its own log).

## Sign-in flow
The server owns it (ADR-0069): every answer is the state to show, `{ step, methods, hasLocalAccounts, continueAs?, userName?, forgotPasswordUrl?, data?, url? }`. The cookie `__Host-bff-sign-in` holds only an id, new at every step; the flow lies encrypted in the session store for 15 minutes. Leaving halfway = not signed in. Every call needs `X-CSRF: 1`, also without a session.

|Request|Answer|
|-|-|
|`GET /bff/sign-in?returnUrl=/x&tenant=<id>`|The step now. First `identifier`: `methods` = the schemes with a display name; `continueAs` = the signed-in user, else who signed in last through a provider (cookie `__Host-bff-user`, 30 days, gone after a sign-out)|
|`POST /bff/sign-in/identifier` `{ userName, returnUrl, tenant }`|`password`, the same for an unknown user|
|`POST /bff/sign-in/password` `{ password }`|The first step still needed, else `done` with `url` and the session cookie. Wrong password, unknown user, locked out: 400 `bff.credentials-refused` (one answer; the log has the reason, never a name or password). Over a limit: 429 `bff.sign-in-rate-limited` + `Retry-After`, password not checked|
|`POST /bff/sign-in/passkey/options` `{ returnUrl, tenant }` · `/passkey` `{ credential }`|Only with [passkeys](Moderato.Modules.Identity.Passkeys.md) as a sign-in (`hasPasskeys` in the state): `data.options` for `navigator.credentials.get` · the first step still needed, else `done`; refused: 400 `bff.passkey-refused`|
|`POST /bff/sign-in/steps/<name>?returnUrl=/x`|Completes that step. `change-password` (`HasOneTimePassword`): `{ newPassword }`; refused: 400 `bff.password-refused` with `reasons`. A step can take more than one answer (`two-factor`, `set-up-two-factor`): the same step again, with new `data`|
|`POST /bff/sign-in/restart`|Forgets the flow: `identifier`|
|A step that is not the one now|409 `bff.sign-in-step-mismatch`: no step can be skipped|

The order of the steps is the framework's (`ISignInStep`, internal). A client that connects ([authorization server](Moderato.Modules.AuthorizationServer.md)) adds `choose-tenant` and `consent` (`IReturnStep`, internal): asked with or without a session, by the `returnUrl`, so every call to them carries it. Own steps of a client app: not yet.

## Session
|Aspect|Choice|
|-|-|
|Cookie|`__Host-bff`, `HttpOnly`, `Secure`, `SameSite=Strict`, path `/`, no domain, persistent (`Expires`; ADR-0047). One per browser; it holds only a key, new at every sign-in; the old key is refused|
|Session per tenant (ADR-0064)|Behind the key the server keeps one session per tenant, each with its own app user, permissions and expiry; the tenant the request names picks it, so two tabs in two tenants both work. No session in that tenant: 401, never the session of another. A request that names no tenant gets the last signed-in one with `UseSessionChoice()` or `UseClaim()`, else the session without a tenant (platform). Suspending a tenant, or disabling a user in it, ends only that session. App without tenants: one session|
|Sign-ins at the same moment|From tabs that share the cookie: both sessions stay. The very first sign-in in two tabs at once (no cookie yet): the last one stays, the other tab signs in again|
|Why Strict works with the OIDC redirect|The callback is a cross-site navigation, but it only *sets* the cookie and reads the handler's own correlation/nonce cookies (`SameSite=None`). The SPA's HTML is static; `/bff/user` and API calls are same-site fetches, logout a same-site navigation: they all carry a Strict cookie|
|Claims|`sub`, `name` (`name` → `preferred_username` → `sub`), `email`, tenant (`TenantResolutionOptions.ClaimType`), `permission` per mapped role (`PermissionOptions.ClaimType`), `bff_sid` (random, for logout), `bff_scheme` (the sign-in scheme, every session), `bff_role` (per known role, for sign-in requirements). Nothing else from the ID token. `windows`: `sub` = SID (required: the login's provider key, ADR-0036), `name` = account name (`CONTOSO\alice`), `permission` per mapped group (the identity's role claims: group SIDs). `local`: `sub` = Identity user id (the login's provider key), `name` = user name, `email`, `permission` per mapped role claim of the account (Identity's `IUserClaimsPrincipalFactory`, e.g. `UserManager.AddClaimAsync(user, new(ClaimTypes.Role, "teller"))`)|
|Tokens|In the session only the ID token (for `id_token_hint`: logout without a confirmation prompt). The refresh token has an encrypted entry of its own, only for [asking again](#asked-again-at-the-provider). No access token: same-host API calls need none|
|Lifetime|Sliding `IdleTimeout`, plus `AbsoluteLifetime` from sign-in; the store entry expires with the ticket (ADR-0047). A changed setting also counts for open sessions|
|Ended from outside|`IUserSessions` (port, implemented by [`Moderato.Modules.Identity`](Moderato.Modules.Identity.md)): asked at every request. Several can be registered: the last one that knows the user keeps the session. For users the app does not store (Windows accounts) the [SQL Server store](Moderato.AspNetCore.Bff.SqlServer.md) keeps them: always asked last, in any order of registration. Without any only this browser can end its sessions|
|Screen lock|`LockAfter`: the shell covers the page, the session stays, so background work goes on until `AbsoluteLifetime`; signing in opens it, in any way the app has|
|Store|Server side, always: `BffTicketStore` (`ITicketStore`) over the keyed `IDistributedCache` `BffDefaults.SessionStoreKey`, entries `bff:<key>` (256-bit random, new per sign-in), `bff:b:<browser>` and `bff:s:<browser>:<tenant>`, and `bff:p:…` for the sign-in at the provider (five reads per request), all encrypted with Data Protection (purpose `Moderato.Bff.Session`); the app's own cache never holds sessions. [`Moderato.AspNetCore.Bff.SqlServer`](Moderato.AspNetCore.Bff.SqlServer.md) registers it (table `bff.Sessions`); Redis or own: register another keyed cache. Development and Testing fall back to memory; elsewhere the host refuses to start without a keyed cache|

### Asked again at the provider
After `Session:RecheckInterval` the next request asks whether the user may still sign in, and with which roles:

|Sign-in|Asked|Answer|
|-|-|-|
|OpenID Connect|The provider, with the refresh token|New ID token: its roles and groups are the rights from now on. Refused (`invalid_grant`: blocked, password changed there, access withdrawn), or another tenant: the session ends. The provider named tenants before and now names none: it ends too, unless `ITenantMembership` still knows the user in that tenant|
|Windows|`IWindowsDirectory` (Active Directory on a Windows host; own: register one before)|The groups of now; account gone or disabled: the session ends|
|Any|No answer in 10 seconds|A warning in the log; the session goes on, asked again after a minute, until `AbsoluteLifetime`|

- A working refresh token never makes a session longer than `IdleTimeout` or `AbsoluteLifetime`.
- One request asks at a time. When two instances ask at once and the provider accepts a token only once, the refused one takes the answer of the other.
- No refresh token (the provider does not list `offline_access`, or refuses it): a warning at the sign-in, and only the next sign-in brings other rights.
- Roles from the app itself (`Moderato:Identity:RoleSource` = database): asked too, for the block only.
- A session the provider ended is open in the list of sessions until its next request or its end.

## Configure (`Moderato:Bff`)
|Setting|Default|Meaning|
|-|-|-|
|`Authority`|—|Issuer URL; HTTPS, plain HTTP only on loopback (the local fake OIDC provider). Empty: OpenID Connect is off, only allowed with an additional sign-in scheme (`windows`, `local`)|
|`ClientId`|—|Client at the identity provider; required with `Authority`|
|`ClientSecret`|empty (public client, PKCE only)|Confidential client; configuration only, never code|
|`AuthorityDisplayName`|—|Name on the button of the sign-in page ("Sign in with Contoso"); empty: "your work account"|
|`AdditionalScopes`|—|On top of `openid profile email`|
|`AdditionalSignInSchemes`|—|More sign-in schemes that sign into the BFF cookie (`persona`: added by `AddPersonaSignIn()`, `windows`: by `AddModeratoBffWindowsSignIn()`, `local`: by `AddModeratoBffLocalSignIn<TUser>()`). Each must be a registered authentication scheme (checked at start). `windows` is signed in from the login request's Negotiate result, mapped to the session claims; `local` from the sign-in flow; others are challenged and sign in themselves|
|`RoleClaimType`|`roles`|Claim or JSON path: `roles` (Entra ID app roles), `realm_access.roles`, `resource_access.<client>.roles` (Keycloak)|
|`RolePermissions`|empty|Role (or Windows group, or local account role claim) → permissions; unmapped roles grant nothing. Without identity only; with it: `Moderato:Identity:RolePermissions`|
|`TenantClaimType`|`tenant_id`|ID token claim with the tenant id: the GUID of `Moderato:MultiTenancy:Tenants`, set by the identity provider|
|`Session:IdleTimeout` · `Session:AbsoluteLifetime`|30 days · 90 days|At least a minute. A tenant can only make them shorter|
|`Session:RecheckInterval`|15 min|How soon a block or another group at the provider counts for an open session; at least a minute. A tenant can only make it shorter|
|`Session:LockAfter`|0 = no lock|Time without a key, click or touch before the screen locks; at least a minute. A tenant chooses its own|
|`LocalSignInRateLimit.UserNamePermitLimit` · `UserNameWindow`|10 · 1 min|Local sign-in attempts per client IP (IPv6: per /64) + user name (any spelling Identity treats as the same)|
|`LocalSignInRateLimit.IpPermitLimit` · `IpWindow`|100 · 1 min|Local sign-in attempts per client IP (IPv6: per /64), all user names; raise it for a large office behind one IP. Attempts the strict limit refused do not count|
|`ForgotPasswordPath`|empty = no link|Page for a forgotten password, linked from the password page; [`AddAccountMails()`](Moderato.Modules.Identity.AccountMail.md) sets it|
|`SecondStepAcrValues`|empty|The `acr` values of the provider that mean a second step ([requirements](Moderato.AspNetCore.Bff.SignInRequirements.md))|
|`CookieName`|`__Host-bff`|Must start with `__Host-`; cookies ignore ports: one name per app on localhost|

`Session` is a layered setting (`BffSessionSettings`, ADR-0058): app code (`AddModeratoBff(session: s => …)`) → configuration → platform → tenant. Change it with `ISettingsWriter.ChangeAsync<BffSessionSettings>(layer, …)`; permissions: `BffPermissions`.

Problem codes are translated (en, nl, fr, de). Invalid settings fail at start (`OptionsValidationException`), including a loopback `Authority` outside the Development and Testing environments (a fake provider never reaches production); the build-time OpenAPI run, which skips that validation, builds the pipeline without reading them. Roles, tenant and email must be in the **ID token** (userinfo is not read).

A stronger or more recent sign-in for a role, permission, part or action: [SignInRequirements](Moderato.AspNetCore.Bff.SignInRequirements.md).

## Not built
- Proxy mode (YARP to a separately hosted API, token forwarding): the default app is one host. A page for the own sessions without the identity module (#238). Local sign-in: together with `AddModeratoIdentity`, and the tenant of an account (#165; until then a local user in a multi-tenant app has no tenant, a `tenant_id` claim on the account is not read, and tenant data answers 403), register/reset UI.

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · [Shell](../../../../moderato-react/skills/react-frontend/references/shell.md) · ADR-0006 · ADR-0017 (Keycloak in compose, tests use a fake identity provider)
- Testing: `ModeratoWebApplicationFactory`'s test scheme overrides the BFF; test clients send no cookie, so no `X-CSRF` is needed.
