# ADR-0069: Sign-in pages are their own bundle at /account

Accepted · security · 2026-12-23

## Context
- Sign-in, consent and later two-factor need pages that work before there is a session, with the look, languages and accessibility of the app (#222).
- A script on the password page can read the password: one bad script means stolen accounts. Known sign-in products also keep these pages apart from the app.

## Decision
- The pages are a small separate React bundle, served by the host at `/account` on the app's own address. It uses the UI contracts, theme and translations, never the shell or feature code; a lint rule guards that.
- **No code from elsewhere.** Sign-in never loads remote code. A feature package (two-factor, consent) adds its step when the app is built; not installed = not in the bundle. Remote micro front ends are only possible in the signed-in shell; how they are isolated is decided later.
- **Strict headers** on `/account`: a content security policy that allows only scripts whose hash is known at build time, no framing, forms only to the own address, no caching of the flow.
- **The server owns the flow.** It decides the next step; the browser only shows it. A short-lived cookie holds only a flow id. Leaving halfway = not signed in, nothing to clean up.
- The framework fixes the order of the steps for now. Consent for AI and API clients is one of the steps, added by the authorization server package (ADR-0066). Amendment (#257): it comes after the session, not before, so it also works for who is signed in already or comes from an identity provider.
- One set of pages: the small server-rendered form of today goes away when the bundle is there. Signing in needs JavaScript.

## Rejected
|Alternative|Why|
|-|-|
|Pages inside the shell|App code, router and service worker run before anyone is signed in|
|Server-rendered pages (Razor)|A second UI stack next to the React components|
|Keep the server-rendered form as fallback|Owner: two sets of pages to maintain; the app itself needs JavaScript anyway|
|Own address such as `login.example.com`|A second cookie model; passkeys are tied to the address; more setup per tenant. Can be added when an app needs it|
|A new code per response (nonce) instead of hashes|Needs a template step on the server; the page is static|

## Consequences
- `/account` shares its address with the app, so a script bug in the app can still call the account API. The app's own policy, the CSRF header (ADR-0026) and signing in again for sensitive actions limit that.
- A second bundle to build and test.
- Moving to another address later makes existing passkeys useless: choose the address once.
- Built in preview.8 (#237): the scripts are inline in the page, because not every browser accepts a hash for a script file. `/account` is no longer free for a route of the app.
