# ADR-0052: Browser support from the app's browserslist, blocked explicitly

Accepted · frontend · 2026-12-21

Amendment (#428, owner 2026-12-23): the list is an own file, `.browserslistrc`, with a comment; it was a key in `package.json`

## Context
- Frontend review (#285, items 6, 7): no "turn on JavaScript" message; no stated browser support; an old browser got a broken page.
- The build target was a fixed `'es2023'`, apart from any browser list.
- A hand-written feature check is not maintainable. The host's CSP (`script-src 'self'`) blocks inline scripts.

## Decision
- **One source**: the app's `src/web/app/.browserslistrc` (template default `baseline widely available`; an app may set e.g. `last 2 versions`). A `browserslist` key in `package.json` works too; both at once is an error in browserslist.
- **Build target** = `browserslistToEsbuild()` (`@moderato-dev/shell/vite`), from that list.
- **Block explicitly**: `moderatoBrowserSupport()` (`@moderato-dev/shell/vite`) generates at build time:
  - `/browser-check.js`: user-agent pattern (`browserslist-useragent-regexp`, `allowHigherVersions`) → `location.replace('/unsupported.html')`; ES5, a failing check also redirects.
  - `/unsupported.js` with `<script nomodule>`: a browser without modern JavaScript.
  - `/unsupported.html`: the supported browsers ("Chrome 125+"), texts per app language (`shell` namespace).
  - Both scripts first in `<head>`, as files (CSP).
- **No JavaScript**: `moderatoI18n` writes `<noscript>`, one line per language of `languages.json`.
- **Document language**: `startApp` keeps `<html lang>` on the i18n language (WCAG 3.1.1).

## Rejected
|Alternative|Why|
|-|-|
|Hand-written feature detection|A second list next to browserslist; drifts|
|Inline check script|The host's CSP blocks it|
|Polyfills for old browsers|Size for every user; Baseline covers the supported set|
|No block, best effort|A broken page instead of a clear message|

## Consequences
- Template + Ticketing: `.browserslistrc`, `moderatoBrowserSupport()`, `target: browserslistToEsbuild()`; E2E `@browser`: unsupported UA → `/unsupported.html`, no CSP violation.
- A user-agent string can lie: the check is a message, not a security control.
- Unknown browsers (other engines) are blocked; widen the list to allow them.
