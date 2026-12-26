# Moderato.Modules.Identity.AccountMail

Opt-in package of the identity module (ID-D10, ADR-0070), three features, each with its own line: `AddAccountMails()` (forgot password and email change with re-verification, local accounts), [`AddInvitations(…)`](#invitations) (every way to sign in) and [`AddLoginLinks(…)`](#more-logins-per-user). Not referenced = no endpoints, no mail types.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.AccountMail" />`
2. `builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString("Default").AddAccountPage().AddAccountMails())`
3. The mail module for `"identity"`: `builder.AddMailModule(mail => mail.UsedBy("identity")...)` + a provider ([mail](../../dotnet-backend/references/mail.md)); `Moderato:Mail:AppUrl` builds the links.
4. The pages are in the [sign-in bundle](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md): nothing to add. The password page then links to "forgot password", `/my-account` shows "change your email address" to a local account.

## Flow
|Step|Endpoint (`/api/moderato/identity/account`)|Result|
|-|-|-|
|Forgot password|`POST /forgot-password {email}`, anonymous|Always 204, after about 1 second for any address; a local account (enabled, own password) gets `ResetPasswordMail` (link valid 1 hour: own token provider); no other answer reveals who has an account|
|Rules for the page|`GET /reset-password`, anonymous|What a new password must have (`OwnPasswordRules`)|
|Choose a password|`POST /reset-password {userId, token, newPassword}`, anonymous|204; ends every session, clears the one-time password and the lockout; wrong or used token 400 `identity.link-invalid`; a weak password 400 on `newPassword` with the broken rules (`parameters.rules`: `PasswordTooShort`), the link stays valid|
|Ask a new address|`POST /email {newEmail, currentPassword}`, signed in|204; `ConfirmNewEmailMail` goes to the NEW address; the account keeps its address; wrong password 400; an address of another account: 204 without mail|
|Confirm|`POST /email/confirm {userId, newEmail, token}`, anonymous|204; the address changes and is confirmed; a user name equal to the old address changes with it; a token for another address 400|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`AddAccountMails(o => o.ResetPasswordPath)`|`/account/reset-password`|Page that gets `userId` and `token` in the query|
|`o.ConfirmEmailPath`|`/account/confirm-email`|Page that gets `userId`, `newEmail` and `token`|
|`Moderato:Bff:ForgotPasswordPath`|`/account/forgot-password`|Where the password page links to|
|`Moderato:Mail:AppUrl`|none|Base of both links; the tenant of the request stays in it (path, or a subdomain of this address)|

## Rules
- Anonymous endpoints and the address change are rate limited with `ModeratoPolicies.StrictRateLimit`: the host needs `AddModeratoRateLimits` and `UseRateLimiter`.
- Accounts may share an address (provider + local): reset mails every enabled local account; an address change treats any other holder, also of the user name, as taken, also at confirm (400 `identity.link-invalid`).
- A successful reset records `audit.security.password-changed`.
- Provider accounts (`IsEmailFromProvider`), disabled users and accounts without a password never get these mails.
- The mail is queued in the module's outbox and saved with the user (`UpdateAsync`): encrypted, sent by the mail job.
- Texts: `ResetPasswordMail`, `ConfirmNewEmailMail` (en, nl, fr, de); admins rewrite them with [Moderato.Modules.MailTemplates](Moderato.Modules.MailTemplates.md).
- An email change is confirmed with a button, not by opening the link: mail scanners open links.
- A second step stays on after a new password; with `UseMailReset()` of [TwoFactor](Moderato.Modules.Identity.TwoFactor.md) the mailbox alone gives access: the host warns.

## Invitations
An administrator invites an address with roles; the person accepts with one link and is in at once (ADR-0036, `InviteOnly`).
```csharp
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Default").ManageRoles()
    .AddInvitations(InvitationAcceptance.OnlyInvitedAddress, o => o.LinksExpireAfter = TimeSpan.FromDays(7)));   // 7 days is the default
```
1. Choose who can accept; there is no default. `OnlyInvitedAddress` (recommended): a sign-in with that address, verified by the provider (`email_verified`, Entra ID: optional claim `xms_edov`). `AnyoneWithLink`: any account, for people whose sign-in has another address than their mail.
2. Needs `ManageRoles()` or `ManageUsers()`, the mail module for `"identity"` with a provider and `Moderato:Mail:AppUrl` (as above), and rate limits.
3. Give `identity.users.invite` to a role, for the tenant or on a unit; to give roles also `identity.role-assignments.assign`.
4. Screens: `/users/invitations` in `identityFeature`, `/account/accept-invitation` in the sign-in bundle.

|Endpoint (`/api/moderato/identity`)|Result|
|-|-|
|`POST /invitations {email, roles, unitId}`|204 and `InvitationMail`. Roles as for giving a role: nobody invites with more than they may give (422 `identity.permissions-not-held`). 409 `identity.invitation-already-user` (a user of the tenant) or `identity.invitation-already-sent`|
|`GET /invitations` · `/invitations/choices`|Open and expired ones, paged; behind a unit address, or for an administrator of a unit, only of those units · the roles the caller can invite with|
|`POST /invitations/{id}/send-again` · `DELETE /invitations/{id}`|New link and new expiry date, the old link stops · withdraw|
|`POST /account/invitation {token}`, anonymous|The address, the tenant, and `signInPath` (provider) or `passwordRules` (local account). A link that is wrong, used, expired, withdrawn or replaced: always 400 `identity.invitation-invalid`|
|`POST /account/invitation/accept {token, displayName, newPassword}`, anonymous|Local accounts only: makes the account, user name = the invited address|

- Provider: the sign-in that starts on the page accepts, whatever the sign-in policy says; a refused one ends at `/account/accept-invitation?refused=true`. An existing user gets the missing roles.
- One link = one account: user, roles and the end of the link are one transaction, also when two people accept at the same moment.
- The token is after the `#` of the link, so in no request log; the database has only its hash.
- Roles from the provider (`IRoleSource`): invite without roles; the invitation only lets the person in.
- Tenants: the invitation is of the tenant of the administrator. Local accounts belong to no tenant: 422 `identity.invitation-local-in-tenant`. Roles on units need `AddUnitTree` and app users.
- Critical action: `[OnlyInApp]`, no access token, no tool for AI clients. Audit: `audit.identity.invitation-sent`, `-sent-again`, `-withdrawn`, `-accepted`.
- Not yet: copying a link by hand; a tenant by invitation (#276); self-registration (#234).

## More logins per user
`identity.AddLoginLinks()`: users add and remove logins on `/my-account`, administrators remove them. `AddLoginLinks(links => links.AllowMerging())`: two users of one person can also become one. Needs the mail module, as above. What a new login with a known address does: [`WhenEmailIsKnown`](Moderato.AspNetCore.Identity.md#a-new-login-with-the-address-of-a-user).

|Action|How|Result|
|-|-|-|
|Add|`/bff/login/add`|`LoginAddedMail` to the person, saved together with the login|
|Remove an own login|`DELETE /account/logins/{loginId}`|The other own sessions end|
|Remove a login of a user|`DELETE /users/{userId}/logins/{loginId}`, `identity.users.remove-login`|Every session and connected application of the user ends|
|Merge, by the person|`/bff/login/add` with the login of the other user, then a confirmation|The signed-in user stays|
|Merge, by an administrator|`POST /users/{userId}/merge {mergedAppUserId}`, `identity.users.merge`|`userId` stays. Never with the own account (422 `identity.merge-own-account`)|

- The last login of a user without a password stays (422 `identity.last-login`), also when two are removed at the same moment.
- Administrators: the rules of [managing users](Moderato.Modules.Identity.md#manage-roles-in-the-app), for a merge about both users.
- Audit: `audit.identity.login-added`, `-removed`, `audit.identity.users-merged`. Critical actions: `[OnlyInApp]`.

What a merge does, in one transaction and within one tenant; nobody can undo it:

|Of the user that goes|After it|
|-|-|
|Logins|Of the user that stays|
|Roles, also on units|Added to those of the user that stays; more than the limit: refused. Roles from the provider come with the next sign-in|
|Sessions|End; the sign-in history moves|
|Connected applications, personal keys|End: the person connects them again|
|Profile, avatar|Not taken over; the address only when the user that stays has none|
|The user itself|Blocked for good and not in any list; its name stays for old records, its id is never used again|
|Records in your modules|Re-point them on [`AppUsersMergedIntegrationEvent`](Moderato.Modules.Identity.Contracts.md), published once|

Refused: a blocked user, or a user that goes with a password of the app (merge the other way round).
