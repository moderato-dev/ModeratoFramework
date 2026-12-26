# Moderato.Modules.Identity.TwoFactor

Opt-in package of the identity module (ADR-0063, ADR-0069): a user with a `local` account can turn on a second step after the password, a code of an authenticator app. The app chooses what helps after a lost phone. Users of a provider (Entra ID, Google) get their second step there.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.TwoFactor" />`
2. On the server; ask the owner which ways back, there is no default and at least one is needed:
```csharp
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Default").AddAccountPage().ManageUsers()
    .AddTwoFactor("Shop", ways => ways.UseRecoveryCodes().UseAdministratorReset()));   // "Shop": the name in the authenticator app
```
3. `src/web/app/account/main.tsx`: `startAccount({ …, steps: twoFactorSteps })`, from `@moderato-dev/account/two-factor`; next to others: `steps: { ...connectSteps, ...twoFactorSteps }`. Without it a user with a second step cannot sign in.
4. `src/web/app/src/features.ts`: `accountPage([twoFactorSection, …])`, from `@moderato-dev/module-identity`.
5. Run the Migrator (`identity.SecondSteps`).

## Ways back
|Way|Who|Needs|
|-|-|-|
|`UseRecoveryCodes()`|The user: ten codes, each works once, shown once at the set-up, hashed in the database. New ones stop the old ones|-|
|`UseAdministratorReset()`|An administrator of the tenant or the platform, on the page of the user|`identity.users.reset-two-factor` given to a role, `ManageUsers()` or `ManageRoles()`, the [mail module](../../dotnet-backend/references/mail.md) for `"identity"`: the person gets a mail|
|`UseMailReset()`|The user, after the password: a code by mail (8 digits, 10 minutes, one a minute)|The mail module|
|`UsePhoneReset<TPhone>()`|The same by text message or call, to a confirmed number (`PhoneNumberConfirmed`)|Your `ITwoFactorPhone`: `SendAsync(user, code, ct)`|

- They combine. One that is not chosen has no endpoint, and the sign-in refuses it.
- A reset by an administrator, mail or phone takes the authenticator app, the recovery codes and every passkey away, and ends all sessions. At the next sign-in the user sets up a new second step before there is a session (step `set-up-two-factor`).
- `UseMailReset()` with [`AddAccountMails()`](Moderato.Modules.Identity.AccountMail.md): who reads the mailbox can take over the account. The host logs a warning at start; leave one out for accounts that matter.

## Endpoints (`/api/moderato/identity`)
|Endpoint|Result|
|-|-|
|`GET /account/two-factor`|`isAvailable` (local account), `isOn`, `hasAuthenticator`, `recoveryCodesLeft`|
|`POST /account/two-factor/authenticator/start {currentPassword}`|`key`, `uri` for the QR code, `setUpToken` (15 minutes); nothing changes yet|
|`POST /account/two-factor/authenticator {setUpToken, code}`|On; the recovery codes, this once. A wrong code: 400 `identity.authenticator-code-wrong`|
|`POST /account/two-factor/recovery-codes {currentPassword}`|New codes, this once|
|`POST /account/two-factor/turn-off {currentPassword}`|204; the passkeys go too when they are the second step|
|`POST /users/{userId}/two-factor/reset`|204; 422 `identity.two-factor-off`, or `identity.own-second-step` for oneself|

At the sign-in: step `two-factor` of the [BFF](Moderato.AspNetCore.Bff.md#sign-in-flow). Every wrong answer is 400 `identity.second-step-refused`.

## Rules
- A code of the app works once, 30 seconds early or late. Wrong answers count with the wrong passwords for Identity's lockout (5 → 5 minutes); the right password does not start the count again.
- The keys of the authenticator apps are encrypted with data protection: losing the key ring means a reset for every user ([hosting](Moderato.Hosting.md)).
- Audit: `audit.security.two-factor-turned-on`, `-turned-off`, `-reset` (`way`), `recovery-codes-created`, `recovery-code-used` (`left`).
- The endpoints use `ModeratoPolicies.StrictRateLimit`: the host needs `AddModeratoRateLimits` and `UseRateLimiter`.
- Mail texts: `TwoFactorResetCodeMail`, `TwoFactorWasResetMail` (en, nl, fr, de).
- [Passkeys](Moderato.Modules.Identity.Passkeys.md) as the second step need this package. Required for a role or an action: [sign-in requirements](Moderato.AspNetCore.Bff.SignInRequirements.md); who has no second step yet sets it up at the sign-in.
