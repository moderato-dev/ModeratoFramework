# ADR-0032: Content Security Policy chosen by response content type

Proposed · security · 2026-12-11

## Context
- The host serves the built SPA next to the API. One strict policy (`default-src 'none'`) blocked every script and style of the page: blank page, invisible in fast tests. A single permissive policy would weaken the API.

## Decision
- `Moderato.ServiceDefaults` sends `SecurityHeaders:ContentSecurityPolicy` (nothing loads) on API responses and `SecurityHeaders:HtmlContentSecurityPolicy` (same-origin scripts, styles, images, fonts and API calls; inline styles, no inline scripts or eval; never framed) on `text/html` responses. An endpoint's own header wins.

## Rejected
|Alternative|Why|
|-|-|
|An override in each app|Every SPA-serving app rediscovers the blank page|
|One permissive policy|Weakens API responses|

## Consequences
- No app configuration for a standard Vite build; apps with inline scripts must change the HTML policy.
