# Moderato.AspNetCore.Bff: a stronger or more recent sign-in

A role, a permission, a part of the app or an action can need more than a session (ADR-0047). Not met = an extra sign-in step, never a refusal. Several requirements: all must be met, in one extra step. The app sets the minimum in code; a tenant may ask more, never less.

## Use
```csharp
builder.AddModeratoSignInRequirements(requirements => requirements   // after AddModeratoBff()
    .ForRole("teacher", SignInRequirement.SecondStep)                // everything this role does, also a role on one unit
    .ForPermission(SchoolPermissions.GradesEdit, SignInRequirement.SecondStep)   // only the endpoints with that permission
    .LetTenantsRequireMore());                                       // opt-in: the settings screen, below

platform.RequireSignIn(SignInRequirement.With("staff"));             // a group: this sign-in scheme (/bff/schemes)
app.MapDelete("/schools/{schoolId}", …).RequireRecentSignIn(TimeSpan.FromMinutes(5));   // an action
```
|Requirement|Met when|
|-|-|
|`SignInRequirement.SecondStep`|The user proved a second factor at this sign-in|
|`SignInRequirement.Recent(maxAge)` = `RequireRecentSignIn(maxAge)`|The credentials were given less than `maxAge` ago|
|`SignInRequirement.With(scheme)`|The session is of that sign-in scheme|

- A permission that only a handler checks is not seen: put `RequireSignIn` on that endpoint.
- Checked at every request, after the permission: who may not do it at all gets the 403 first. `/bff/user` and anonymous endpoints are never asked.

## What a sign-in proves
|Sign-in|Second step|How recent|
|-|-|-|
|OpenID Connect|`amr` contains `mfa`, or `acr` is one of `Moderato:Bff:SecondStepAcrValues` (also asked for as `acr_values`)|`auth_time`|
|`local`|The code or passkey of [TwoFactor](Moderato.Modules.Identity.TwoFactor.md); who has none yet sets it up at the sign-in, then goes on. Required: `AddTwoFactor`|The sign-in|
|`persona` (development)|`HasSecondStep` in `personas.json`|The sign-in|
|`windows`|Reports nothing|Reports nothing|

The provider reports nothing: not met, with the reason (`bff.sign-in-not-reported`). Many say when only if asked: the extra step asks (`max_age`), so the first `RequireRecentSignIn` action of a session always asks. Entra ID: `amr` and `auth_time` are optional claims of the app registration; its own way to ask for a step (claims challenge) is not built (#174).

## Answer
401 Problem Details; the shell shows the dialog `step-up` over the page, signs in again in a new tab, and the user goes on where they were.
|Code|Why|
|-|-|
|`bff.second-step-required` · `bff.recent-sign-in-required` · `bff.other-sign-in-required`|Second step missing · too long ago · another scheme needed|
|`bff.sign-in-not-reported`|The provider does not say how the user signed in|
|`bff.sign-in-in-app-required` (403)|An access token (API, MCP client): it proves no sign-in, so it never meets one; also not a permission or role with a requirement. An MCP client does not see such a tool; its call is refused with this code. A login on the user's own device: #520|

`parameters.stepUp` (and `scheme`) go back in the address: `/bff/login?scheme=<scheme>&returnUrl=/bff/signed-in?step-up=<stepUp>`. The credentials are asked again (`prompt=login`, `max_age`); the address grants nothing, every request checks again.

## Tenants ask more
`LetTenantsRequireMore()` needs the [settings module](Moderato.Modules.Settings.md) and the [identity module](Moderato.Modules.Identity.md) with `ManageRoles`. Screen: `signInRequirementsSettingsSection` of `@moderato-dev/module-identity` in `tenantSettings([…])`, without tenants in `platformSettings([…])`; permission `bff.settings.manage-tenant` (`-platform`).
- `GET` · `PUT /api/moderato/identity/sign-in-requirements` `{ secondStepRoles }`. Roles of the app stay: leaving one out is 422 `identity.sign-in-requirement-fixed`. Counts at the next request, also of open sessions.
- Who changes it did a second step at this sign-in: so the last administrator is never locked out.
- For every tenant without a release: `Moderato:Bff:SignInRequirements:SecondStepRoles`; it only adds too.
