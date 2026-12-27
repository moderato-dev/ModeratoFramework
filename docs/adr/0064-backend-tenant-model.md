# ADR-0064: Tenant model: catalog in the database, GUID id plus slug, tenant resolvers, a session per tenant

Accepted · backend · 2026-12-23

## Context
- Tenants are fixed in configuration; a SaaS creates them while the app runs (#268).
- The tenant id is a readable text (`acme`, ADR-0024) and sits on every row: a rename would touch every table.
- Users may be per tenant or shared (ADR-0062), and one browser may have two tenants open. Today there is one session per browser.

## Decision
**Catalog**
- Tenants live in the database and are created at runtime. Fixed tenants in configuration stay possible; they list id and slug.
- The tenant module is optional: users and the platform admin work without it.
- Amendment (#273): a new app chooses without a default: `--tenant-catalog` (configuration, or the tenant module) and `--user-scope` (users per tenant, or those of the identity provider; ADR-0062).

**Key**
- `TenantId` = a time-ordered GUID, never changes, on every tenant-owned row and in headers and messages. Amends ADR-0024 (text id).
- Slug = the readable name for people (`acme`), a DNS label, used in the URL. A rename takes a new slug.
- What happens to the old slug is a policy the client app chooses, no default:

|Policy|Old slug after a rename|
|-|-|
|Reserved|Keeps redirecting, never free by itself|
|Free after x days|Redirects for x days, then another tenant can take it|
|Open|Free at once, no redirect|

- With every policy an admin can release a slug by hand, also a reserved one; audited. Once another tenant takes a freed slug, old links open that tenant's sign-in page, never the old data.
- Tools and logs show the slug next to the id.

**Isolation**
|Model|Data|Built|
|-|-|-|
|Shared|One database, `TenantId` on every row with a filter that cannot be switched off|Now|
|Own database|A database per tenant; files in an own container (ADR-0059)|Designed, #274|
|Hybrid|Shared by default, a tenant can get its own database|Designed, #274|

- Code never assumes the shared model: a module asks for its connection per tenant, and work for all tenants runs tenant by tenant.

**Tenant of a request: tenant resolvers, chosen in code by the client app**

|Tenant resolver|Example|Typical use|
|-|-|-|
|Path|`/t/acme/orders`; the format is set by the app, such as `/{tenant}/…` or `/org/{tenant}/…`|Web, API, MCP|
|Subdomain|`acme.app.com`|Web with an own address per tenant|
|Custom domain|`orders.acme.com`, listed in the catalog|Tenants with their own brand|
|Header|`tenant-id: <guid>`|API and service calls|
|Choice in the session (cookie)|Picked after sign-in|Apps that keep the tenant out of the URL|

- The app lists one or more tenant resolvers, for example path for the web and header for the API. There is no default: a multi-tenant app without a tenant resolver does not start.
- Every tenant resolver implements one interface (`ITenantResolver`); an app can add its own.
- Two resolvers that name different tenants in one request: refused, never a silent winner.
- An unknown tenant gives 404. The user must have a session in that tenant; the URL or header alone grants nothing.
- Amendment (#275): a user who does not belong to the tenant gets the same 404; two resolvers that disagree get 400. A tenant path becomes the path base before routing, so every endpoint, link and sign-in page works under it unchanged, with one redirect URI for all tenants. A single tenant in the identity provider's token stays a resolver too (claim), chosen like the others.
- With the choice in the session, all tabs share one tenant; the other resolvers let tabs differ.

**The platform admin's screens** (amendment, #271)
- A tenant list, a chooser at the app root and a switcher in the layout, for the platform admin only. The switch opens the tenant's management page: its data stays closed without support access (#245).
- Its users are managed per tenant, in a scope of that tenant; no list of all users. A switcher for others comes with one sign-on (#246).
- Someone without a tenant can sign in and gets a page that says so; the app can put its own there.

**Creating a tenant**
- Amendment (#270): the sign-up is the client app's process; the framework gives the blocks. A tenant, its first admin and the app's first data are created in one transaction over the modules (`ITenantCreator.CreateAsync(…, setUp)`): half a tenant would need clean-up by hand. The only exception to "never a transaction across modules" (ADR-0021); it needs one connection string for those modules, so a tenant with its own database (#274) needs another way.

**The tenant in code**
- `ITenantResolver` finds the tenant once at the edge; code reads it from `ITenantContext`: `TenantId?`, null = host scope (start-up, platform admin, work across tenants), or `RequiredTenantId`, which throws a clear error. The same in a request, a message and a job. Kept as it is; a plain nullable, no own `Option<T>`.
- The catalog caches what every request needs: id, slug, name and status (active, suspended), evicted by a message on every change, so a suspension works at once. Other tenant data belongs in settings (ADR-0058).
- Amendment (#269): the instance that makes a change evicts at once; every other instance sees it within a second, because it keeps an entry no longer (one query per tenant per second at most). A message reaches one instance only (competing consumers), so it cannot evict on all.

**Sessions**
- One cookie per browser, holding only a key. Behind it the server keeps a browser session: the sign-ins, and one session per tenant with its app user (its own, or the shared one), roles and expiry. The tenant in the request picks the session.
- Tabs of different tenants do not affect each other. Blocking a user ends only that tenant's session; signing out everywhere ends all.
- The platform has its own session next to those of the tenants (ADR-0062).
- The key is renewed at every sign-in (ADR-0047).
- Amendment (#422): key, browser session and each tenant's session are entries of their own, so sign-ins at the same moment never overwrite each other. A sign-in that began before another tab renewed the key joins the browser session only as a login already in it (same provider and subject): the old key alone gives nobody a way back in.
- The cookie belongs to one host name: with subdomains or custom domains each tenant has its own cookie, and one sign-on goes through a shared sign-in address (#246).
- Ready for later: one sign-on over tenants (#246) lets the same sign-in open the next tenant; a personal and a work account are two sign-ins in one browser session.

## Rejected
|Alternative|Why|
|-|-|
|Slug or first name as the id|After a rename the data keeps the old name|
|Short generated text as the id|An own kind of id next to the GUIDs|
|A cookie per tenant|The server does not know which belong together: one sign-on and sign out everywhere need an extra sign-in later|
|One session with an active tenant|Opening a tenant in one tab switches the others|

## Consequences
- Breaking for preview apps: `TenantId` changes type, with a data migration.
- The session store holds several sessions per browser; the revocation markers of ADR-0047 become per tenant user.
- Build: #269 catalog, #270 membership, #271 tenant list and switcher; own database and hybrid in #274, tenant resolvers in #275 (path, header, subdomain, session choice). Custom domains come later (#423): they need proof of ownership, DNS records and a certificate per tenant.
