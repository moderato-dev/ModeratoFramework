# ADR-0053: Environment banner from the host's config.json, header fallback

Proposed · frontend · 2026-12-21

## Context
- Frontend review (#285, item 20, #293): users mix up Acceptance and Production; the app did not show its environment.
- Decided: hybrid and configurable. The host knows its environment (`IHostEnvironment.EnvironmentName`); the build is the same everywhere.
- `FrontendHosting.cs` was copied per app (template, Ticketing): a framework gap.

## Decision
- **Hosting in the framework**: `builder.AddModeratoFrontend()` (`Moderato.Hosting`, `Moderato:Frontend`); `UseModerato()` calls `UseModeratoFrontend()` after Problem Details. `FrontendHosting.cs` and `Host:FrontendPath` are gone.
- **Source**: the host serves `GET /config.json` = the built `config.json` + `environment` `{ name, label?, tone?, isBannerShown? }` (no-cache). `name` = `Moderato:Frontend:Environment`, default `IHostEnvironment.EnvironmentName`.
- **Fallback**: header `Moderato-Environment` on every response (like `Moderato-App-Version`, CORS exposes it) for a web app hosted apart; a static `config.json` with or without `environment` keeps working.
- **Configurable**: rule in the shell (`environmentBannerOf`): every environment but `Production`, default labels (DEV, TEST, ACC, STG) and tones; the app overrides with `startApp({ environmentBanner })`, `false` = off; the host's `EnvironmentLabel`, `EnvironmentTone`, `IsEnvironmentBannerShown` win per deployment.
- **Shell**: `EnvironmentBanner` = contract `Alert`, polite status, translated text (`shell` namespace `environment.body`); document title prefix `[ACC] `.

## Rejected
|Alternative|Why|
|-|-|
|Build-time variable (`VITE_ENVIRONMENT`)|One build per environment; breaks "one build, any environment"|
|Header only|No environment before the first API call (the sign-in page, a static page)|
|Static `config.json` per environment only|Another file to keep in step with the host's configuration|
|Banner rule on the host only|A web app hosted apart sees only the name|

## Consequences
- Template + Ticketing: `builder.AddModeratoFrontend()`, `app.UseModerato()`; E2E sets `Moderato__Frontend__Path`.
- Every non-production page shows the banner, E2E runs included.
- Upgrade: `FrontendHosting.cs` removed, `Host:FrontendPath` → `Moderato:Frontend:Path`.
