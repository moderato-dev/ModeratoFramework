# Moderato.Modules.Identity.Passkeys

Opt-in package of the identity module (ADR-0063, ADR-0069): passkeys (face, fingerprint or PIN of the device) for `local` accounts, on the WebAuthn part of ASP.NET Core Identity.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.Passkeys" />`
2. On the server; ask the owner how a passkey counts, there is no default:
```csharp
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Default").AddAccountPage()
    .AddPasskeys(PasskeyUse.SignIn));
```
3. `src/web/app/src/features.ts`: `accountPage([passkeysSection, …])`, from `@moderato-dev/module-identity`. The sign-in pages need nothing for `SignIn`.
4. Run the Migrator (`identity.AspNetUserPasskeys`).

|`PasskeyUse`|At the sign-in|Needs|
|-|-|-|
|`SignIn`|A button on the first page; no user name, no password, and no second step after it. The password keeps working|-|
|`SecondStep`|After the password, next to or instead of the authenticator app|[`AddTwoFactor(…)`](Moderato.Modules.Identity.TwoFactor.md) with its ways back and `twoFactorSteps`, else the host does not start|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`IdentityPasskeyOptions.ServerDomain`|host of the request|The address a passkey belongs to. A subdomain per tenant: set the shared domain (`shop.example`). Behind a proxy: `UseForwardedHeaders` first|

A passkey works on that address only: choose the address of the app before the first one; after a change every user adds new ones.

## Endpoints (`/api/moderato/identity/account/passkeys`)
|Endpoint|Result|
|-|-|
|`GET`|`isAvailable` (local account), `isSecondStep`, `passkeys` (`passkeyId`, `name`, `addedAt`)|
|`POST /start {currentPassword}`|`options` for `navigator.credentials.create`, `setUpToken` (10 minutes)|
|`POST {setUpToken, credential, name}`|Added; recovery codes, this once, when it turned the second step on. Refused: 400 `identity.passkey-not-added`|
|`POST /{passkeyId}/remove {currentPassword}`|204. The last one, without an authenticator app: the second step is off|

At the sign-in: `POST /bff/sign-in/passkey/options` and `/passkey` of the [BFF](Moderato.AspNetCore.Bff.md#sign-in-flow); with `SecondStep` they do not exist.

## Rules
- The device always verifies the user (`UserVerificationRequirement` is `required`, whatever the app sets): a stolen unlocked device alone is not enough.
- A refused passkey: 400 `bff.passkey-refused` without a reason; the log has it. A disabled user is refused too.
- Audit: `audit.security.passkey-added`, `passkey-removed`.
- A reset of the second step removes every passkey: it can be on the lost phone.
- Tests: a browser with a virtual authenticator (Playwright: CDP `WebAuthn.addVirtualAuthenticator`).
