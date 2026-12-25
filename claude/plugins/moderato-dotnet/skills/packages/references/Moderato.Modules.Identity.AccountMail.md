# Moderato.Modules.Identity.AccountMail

Opt-in package of the identity module (ID-D10, ADR-0070): forgot password and email change with re-verification for local accounts. Not referenced = no endpoints, no mail types.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.AccountMail" />`
2. `builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString("Default").AddAccountPage().AddAccountMails())`
3. The mail module for `"identity"`: `builder.AddMailModule(mail => mail.UsedBy("identity")...)` + a provider ([mail](../../dotnet-backend/references/mail.md)); `Moderato:Mail:AppUrl` builds the links.

## Flow
|Step|Endpoint (`/api/moderato/identity/account`)|Result|
|-|-|-|
|Forgot password|`POST /forgot-password {email}`, anonymous|Always 204; a local account (enabled, own password) gets `ResetPasswordMail` (link valid 1 hour: own token provider); no other answer reveals who has an account|
|Choose a password|`POST /reset-password {userId, token, newPassword}`, anonymous|204; ends every session, clears the one-time password and the lockout; wrong or used token 400 `identity.link-invalid`; a weak password 400 on `newPassword`, the link stays valid|
|Ask a new address|`POST /email {newEmail, currentPassword}`, signed in|204; `ConfirmNewEmailMail` goes to the NEW address; the account keeps its address; wrong password 400; an address of another account: 204 without mail|
|Confirm|`POST /email/confirm {userId, newEmail, token}`, anonymous|204; the address changes and is confirmed; a token for another address 400|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`AddAccountMails(o => o.ResetPasswordPath)`|`/reset-password`|Page of the app that gets `userId` and `token` in the query|
|`o.ConfirmEmailPath`|`/confirm-email`|Page that gets `userId`, `newEmail` and `token`|
|`Moderato:Mail:AppUrl`|none|Base of both links|

## Rules
- Anonymous endpoints and the address change are rate limited with `ModeratoPolicies.StrictRateLimit`: the host needs `AddModeratoRateLimits` and `UseRateLimiter`.
- Accounts may share an address (provider + local): reset mails every enabled local account; an address change treats any other holder as taken, also at confirm (400 `identity.link-invalid`).
- A successful reset records `audit.security.password-changed`.
- Provider accounts (`IsEmailFromProvider`), disabled users and accounts without a password never get these mails.
- The mail is queued in the module's outbox and saved with the user (`UpdateAsync`): encrypted, sent by the mail job.
- Texts: `ResetPasswordMail`, `ConfirmNewEmailMail` (en, nl, fr, de); admins rewrite them with [Moderato.Modules.MailTemplates](Moderato.Modules.MailTemplates.md).
- Not yet: the pages of the shell (reset, confirm, change address) are #167 (sign-in and account pages).
