# ADR-0066: The app is its own OAuth 2.1 authorization server, on OpenIddict

Accepted · security · 2026-12-23

## Context
- MCP clients (Claude, Codex) and API clients have no browser session with the app; they need an access token, and MCP asks for an OAuth 2.1 authorization server (#254).
- Blocking a user or revoking a client must stop access fast.
- The protocol is easy to get wrong; Duende IdentityServer is paid (ADR-0006).

## Decision
- The app gives out its own tokens with OpenIddict: authorization code with PKCE, refresh tokens, server metadata and protected resource metadata. Approved packages (ADR-0006): `OpenIddict.AspNetCore`, `OpenIddict.EntityFrameworkCore`.
- It is an opt-in package with one line in the host (ADR-0063). The user signs in on the app's normal sign-in pages, or at the identity provider behind them (ADR-0036); consent is a step there.
- Every token belongs to a user; calls without a user come later (#262).

**Tokens**
- Access tokens are reference tokens: the client gets a meaningless string, the content stays in the app's database. Every call looks it up.
- The host sets how many seconds a lookup may be remembered; 0 = look up on every call. Required, no default. This is the longest time a lost role can go on. Whether the connection still lives is looked up at every call, so an ended connection or a blocked user stops at once, on every instance (#261).
- Blocking a user or revoking a client also ends its refresh tokens.
- One connection = one user in one tenant, picked while connecting; the token carries the tenant id. A second tenant is a second connection. More tenants per connection is added when a client app needs it.
- Lifetimes are chosen per app, no default (#257). The maximum is a layered setting (ADR-0058): app → platform → tenant, each level only shorter.

**Applications and permissions** (#255)
- What calls the app is an *application*: web application, MCP client or API client; each is registered as an OAuth client, in one place. Personal keys come later (#258).
- The app declares permission groups in code; a group is an OAuth scope over the permissions of ADR-0039. One permission can be a group, so access can go down to one tool.
- A call gets the permissions that its groups and its user share, worked out at each token check, not stored in the token.
- An endpoint takes a token only when it says so; next to the session or instead of it.

**AI products** (#256)
- One client per MCP product, not per user. It registers itself: by the metadata document it publishes (CIMD), or by dynamic registration (DCR) for products without one. OpenIddict 7.5 has neither: own build on its application store.
- Who may connect is a setting (ADR-0058) with four policies: all, verified only, named products, none. The host chooses, no default. Platform and tenant must both let a product in, so a tenant only narrows.
- Verified = on the allow-list by the address of its document. A client from dynamic registration is never verified; dynamic registration is open only under "all".
- Reading a document is a call to an address a stranger chose: `https`, public addresses only, no redirects, limits on size and time.

**Consent** (#257)
- Asked after the sign-in, so it is the same for every way of signing in. The user picks the tenant, unticks what the application may not do, or refuses. The page shows "not verified" and the hosts: a name proves nothing.
- The answer lies on the server and counts once, for the same request, user and tenant.
- Remembering it is a layered setting without a default: always ask, or until the permissions or the application change. A tenant can only be stricter.
- Three maximum lifetimes, no default: access token, connection, and connection without use.

**Keys**
- Signing and encryption certificates come from Key Vault or from another certificate or secret store that the host supplies. In production the app does not start without that choice; local development uses development certificates.
- Several certificates can be active side by side: OpenIddict uses the one that expires last for new tokens, the others still read existing ones. Rotating = add the new one on all instances, remove the old one when the longest token made with it has ended.

## Rejected
|Alternative|Why|
|-|-|
|Own implementation of the protocol|Security risk, much to maintain|
|Duende IdentityServer|Paid|
|The local test identity provider as authorization server|Made for tests|
|Self-contained tokens (JWT)|Stay valid after a block until they expire|
|A fixed time to remember a lookup|The client app weighs speed against risk|
|One generic client for every AI product|No choice, consent or audit per product|
|An admin registers each product by hand|The user must copy client IDs; not "connect and go"|
|Key Vault only|Shuts out apps outside Azure|

## Consequences
- A database lookup per call, fewer when the host allows remembering.
- Someone who works in two tenants connects twice.
- A host without direct access to the internet cannot read metadata documents.
- An operator must renew certificates in time.
- Unblocks applications (#255), registration (#256), consent (#257) and MCP hosting (#305).
