# Sign-in pages

`/account`, `/account/connect-refused` and `/sign-in-refused`: a small bundle next to the app (ADR-0069), because a script on the password page can read the password. The [BFF](../../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Bff.md#sign-in-flow) decides the step; the page only shows it.

|Part|Where|
|-|-|
|Start|`src/web/account/main.tsx`: `startAccount({ appName, languages })`; `account/index.html`|
|Build|`moderatoAccount()` in `vite.config.ts`: `vite build` also writes `dist/account/` (every script inline, their hashes in `script-hashes.json`). The dev server shows all three addresses; with `UsePath`: `moderatoAccount({ tenantPath: '/t/{tenant}' })`|
|Host|`AddModeratoFrontend()` serves it with its [strict headers](../../../../moderato-dotnet/skills/packages/references/Moderato.Hosting.md)|
|Look and texts|The UI adapter and `languages.json` of the app; texts in `en` and `nl` (another language: English)|

## What the user sees
|Page|When|
|-|-|
|First page|A choice of ways to sign in, or local accounts: user name, a button per provider, "Continue as <user>". One provider only: never shown, `/bff/login` goes straight there|
|Password|After the user name|
|Choose your own password|The password was a one-time one: first admin, invited user|
|Choose the organisation, give access|An application connects ([authorization server](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.AuthorizationServer.md#consent)); only with `connectSteps`|
|Refused (`/sign-in-refused`)|The provider or the sign-in policy let the user not in|
|Application refused (`/account/connect-refused`)|An application cannot connect and the server may not tell it so: not allowed here, a wrong request, or try again later|

Too many attempts or too many requests (429): the page stays and says how long to wait.

## Rules
- `account/` imports no shell, no feature, no API client and nothing of the app's `src/` (lint: `no-restricted-imports`). No analytics, no tag manager, no code from another address.
- Sending the user to sign in: `/bff/login?returnUrl=…` (the shell does it), never `/account` itself.
- An app route never starts with `/account`.
- A step of a Moderato package: `startAccount({ steps })`, for the authorization server `connectSteps` from `@moderato-dev/account/connect`; a step missing in the build stops the sign-in. Own steps of an app: not yet, the server has no place for them.
- Tests: the flow in E2E ([frontend-testing](../../frontend-testing/SKILL.md)); a persona needs `sign-in-<scheme>` first when there is a choice.
