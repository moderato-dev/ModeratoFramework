# Sign-in pages

`/account…` and `/sign-in-refused`: a small bundle next to the app (ADR-0069), because a script on the password page can read the password. The [BFF](../../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Bff.md#sign-in-flow) decides the step; the page only shows it.

|Part|Where|
|-|-|
|Start|`src/web/app/account/main.tsx`: `startAccount({ appName, languages })`; `account/index.html`|
|Build|`moderatoAccount()` in `vite.config.ts`: `vite build` also writes `dist/account/` (every script inline, their hashes in `script-hashes.json`). The dev server shows all addresses; with `UsePath`: `moderatoAccount({ tenantPath: '/t/{tenant}' })`|
|Host|`AddModeratoFrontend()` serves it with its [strict headers](../../../../moderato-dotnet/skills/packages/references/Moderato.Hosting.md)|
|Look and texts|The UI adapter and `languages.json` of the app; texts in `en` and `nl` (another language: English)|

## What the user sees
|Page|When|
|-|-|
|First page|A choice of ways to sign in, or local accounts: user name, a button per provider, "Continue as <user>", "Sign in with a passkey" with [passkeys](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Identity.Passkeys.md). One provider only: never shown, `/bff/login` goes straight there|
|Password|After the user name|
|A second step; a new one after a reset, or the first when the app requires one|Only with [two-factor](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Identity.TwoFactor.md) and `twoFactorSteps`; the ways back the app chose are under the code|
|Choose your own password|The password was a one-time one: first admin, invited user|
|Choose the organisation, give access|An application connects ([authorization server](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.AuthorizationServer.md#consent)); only with `connectSteps`|
|Forgot password (`/account/forgot-password`), new password (`/account/reset-password`), confirm a new address (`/account/confirm-email`)|Local accounts, only with [account mails](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Identity.AccountMail.md): the link on the password page and the links in the mails|
|Accept an invitation (`/account/accept-invitation`)|Only with [invitations](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Identity.AccountMail.md#invitations): on to the provider, or a name and a password for a local account, which then signs in at once|
|Prove that an account is yours|A new login has the address of a user ([choice of the app](../../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Identity.md#a-new-login-with-the-address-of-a-user)): the code of the mail, or the old sign-in|
|Make one account of two|Somebody adds the login of their other account; only with `AllowMerging()`|
|Refused (`/sign-in-refused`)|The provider or the sign-in policy let the user not in; `?reason=failed`: the answer of the provider could not be used, start again; `?reason=email-known`: sign in the old way|
|Application refused (`/account/connect-refused`)|An application cannot connect and the server may not tell it so: not allowed here, a wrong request, or try again later|

Too many attempts or too many requests (429): the page stays and says how long to wait.

## Rules
- `account/` imports no shell, no feature, no API client and nothing of the app's `src/` (lint: `no-restricted-imports`). No analytics, no tag manager, no code from another address.
- Sending the user to sign in: `/bff/login?returnUrl=…` (the shell does it), never `/account` itself.
- An app route never starts with `/account`.
- A step of a Moderato package: `startAccount({ steps })`, `connectSteps` from `@moderato-dev/account/connect` (authorization server), `twoFactorSteps` from `/two-factor`; a step missing in the build stops the sign-in. Own steps of an app: not yet, the server has no place for them.
- Tests: the flow in E2E ([frontend-testing](../../frontend-testing/SKILL.md)); a persona needs `sign-in-<scheme>` first when there is a choice.
