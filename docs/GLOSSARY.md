# Glossary

Use these words in code, ADRs and skills; prefer native .NET/ASP.NET Core terms and APIs over custom ones (less custom code and packages = less maintenance and fewer vulnerabilities); a new term is added here in the same commit.

## Identity and access
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|App user|The person in the app; owns roles, logins, references; its id is the session `sub`|Current user = `ClaimsPrincipal` (`HttpContext.User`)|ADR-0036, ADR-0024|
|Login|One way to sign in: provider + key (Google account, Entra account, `DOMAIN\user`); belongs to one app user. Adding one = adding a login|`UserLoginInfo` (`LoginProvider`, `ProviderKey`), `UserManager.AddLoginAsync`|ADR-0036|
|Sign-in scheme|A named authentication handler per app (`oidc`, `windows`, `local`, `persona`)|Authentication scheme (`AddOpenIdConnect`, `AddNegotiate`, `SignInManager`)|ADR-0036, ADR-0026|
|Role|Named set of permissions; belongs to the app user, never to a login|`ClaimTypes.Role`|ADR-0036, #83|
|Permission|Right to run a use case or action (`<module>.<area>.<action>`), defined in code per module; granularity is the module's choice, framework modules one per use case|Authorization policy + requirement (`RequireAuthorization`)|ADR-0039, `security`|
|Operation (authorization)|What a caller does with one resource (`OrderOperations.Read`); a resource handler decides who may, the use-case handler asks `CanAsync`|`OperationAuthorizationRequirement`, `AuthorizationHandler<TRequirement, TResource>`|#211, `Moderato.Authorization`|
|Permission category / level|Display group of permissions (like Azure DevOps PAT scopes) / optional preset of dependent permissions; storage stays explicit permissions|-|ADR-0039, #83|
|Role source|The one origin of an app user's roles per app/environment (claims, groups, database, own)|-|ADR-0036 (`IRoleSource`)|
|Provider-managed users|Users and roles live in the identity provider; the app keeps a minimal stored app user and maps claims to static roles in code|-|ADR-0062 (`UseProviderManagedUsers`, with `ManageUsers` also a screen)|
|Role map|Explicit configuration external claim/group value → Moderato role; unmapped grants nothing|-|ADR-0036 (`Moderato:Identity:RoleMap`, `UseProviderManagedUsers`)|
|Role provider|Turns roles into permissions (Code, Configuration, Database); the app owns roles, modules ship only permissions|-|ADR-0039, ADR-0036|
|Static role|A role from code or configuration: read-only in the app; it can be switched off or copied|-|ADR-0061 (`IStaticRole`, `AddRole<TRole>`, `IStaticRoles`)|
|Own role|A role an administrator composes in the app from its permissions ("dynamic role"), per tenant; opt-in|-|ADR-0061 (`ManageRoles`, `AllowOwnRoles`)|
|Tenant admin|A user with the one static role every tenant keeps at least once; manages the users and roles of the own tenant|-|ADR-0062 (`UseTenantAdminRole`, `ITenantAdmins`)|
|First tenant admin|Added by the app when it creates the tenant, or named by e-mail address: the first sign-in with that verified address|-|ADR-0062, ADR-0064 (`NameFirstAsync`)|
|Role level|Where a role is given: the app, a tenant or a unit; code says which fit. It also counts for the units below, unless "this level only"|-|ADR-0061 (`RoleLevels`, `ThisLevelOnly`)|
|Unit member|A user with a role on a unit, or on a higher unit that counts there|-|ADR-0061 (`GET /units/{unitId}/members`)|
|Default role|A role every user of the tenant gets: existing users when it becomes default, new users when they join|-|ADR-0062|
|Access resolver|Loads what the current user may do on every level, once per request|-|ADR-0061 (`IAccessResolver`)|
|App user store|Where app users and their logins live (`IAppUserStore`): the identity module, on ASP.NET Core Identity (`IdentityModuleUser`); in memory for tests|`IUserLoginStore` vocabulary (`FindByLoginAsync`, `AddLoginAsync`)|ADR-0062, `Moderato.AspNetCore.Identity`|
|User scope|Whose users the tenants see, the app's choice in code: users per tenant (`UseUsersPerTenant()`: one person in two tenants = two app users) or, later, one user across tenants|-|ADR-0062, `Moderato.Modules.Identity`|
|Platform user|An app user in no tenant: the sign-in named none; with an app-wide role a platform admin (`tenants.read`: tenant list, chooser, switcher), without one the no-tenant page|-|ADR-0062|
|Local account|An in-app account (user name + password) of the `local` sign-in scheme; its Identity user id is the login's provider key|ASP.NET Core Identity user (`IdentityModuleUser`, `UserManager`, `SignInManager.CheckPasswordSignInAsync`)|ADR-0036, `Moderato.Modules.Identity`|
|Role refresh|Re-checking the session's roles against the role source (`Interval`, `EveryRequest`); a disabled app user loses the session (with the identity module at once)|`CookieAuthenticationEvents.OnValidatePrincipal`|ADR-0036|
|Session store|Where the BFF session lives server side; the cookie holds only its key. `Moderato.AspNetCore.Bff.SqlServer` = SQL Server cache table `bff.Sessions`|`ITicketStore` (`CookieAuthenticationOptions.SessionStore`) over `IDistributedCache`|ADR-0047|
|User session|One sign-in of an app user and its state: open or ended, device, IP address; the rows together are the sign-in history|-|ADR-0047 (`IUserSessions`, `identity.UserSessions`)|
|Session stamp|A value of the user that every session copies; a new one ends them all|As Identity's security stamp|ADR-0047|
|Screen lock|Covers the page after a time without activity; the session stays, signing in opens it|-|ADR-0047 (`Moderato:Bff:Session:LockAfter`)|
|Sign-in pages|The bundle at `/account` where a user signs in: first page, password, steps, refused, forgotten password|-|ADR-0069 (`@moderato-dev/account`)|
|Sign-in step|What a user must do between the password and the session, e.g. choose an own password; the server decides which|-|ADR-0069 (`/bff/sign-in`)|
|One-time password|A password someone else chose for the user: works until the user chose an own one at the next sign-in|-|ADR-0036 (`HasOneTimePassword`)|
|Second step|What the sign-in asks after the password when two-factor is on: a code of an authenticator app or a passkey|Two-factor authentication (`TwoFactorEnabled`), TOTP (RFC 6238)|ADR-0036 (`AddTwoFactor`)|
|Way back|What a user can do who lost the second step; the app chooses: recovery codes, or a reset by an administrator, mail or phone|-|ADR-0036 (`TwoFactorWaysBackBuilder`)|
|Recovery code|One of ten codes that each work once instead of the second step|Recovery code (Identity)|ADR-0036 (`UseRecoveryCodes`)|
|Passkey|A key pair on a device or in a password manager that signs in after the face, fingerprint or PIN of the user|WebAuthn, `IPasskeyHandler`|ADR-0036 (`AddPasskeys`, `PasskeyUse`)|
|Pepper|A secret of one app and environment that is part of every stored password hash and never in the database; has a version|Secret key of Argon2 (RFC 9106)|ADR-0036, `Moderato.Modules.Identity.Passwords.md`|
|First admin|The administrator the Migrator adds to an app with local accounts while there is none|-|ADR-0036 (`AddFirstAdmin`)|
|Recheck|The BFF asks the provider (refresh token) or the Windows directory again whether the user of an open session may still sign in, and with which roles|OIDC refresh token|ADR-0047 (`Moderato:Bff:Session:RecheckInterval`)|
|Silent re-login|Sign-in with `prompt=none`: a live IdP session returns to the app without a login page; otherwise one interactive retry|OIDC `prompt=none`|ADR-0047|
|Browser session|What one session cookie leads to: the sign-ins of that browser and one session per tenant; the tenant of the request picks it|`ITicketStore` with the `HttpContext`|ADR-0064|
|Sign out everywhere|Ends every session of the browser session (`/bff/logout?…&everywhere=true`); of the app user in every browser: #235|-|ADR-0047, ADR-0064|
|IdP logout|The identity provider ends the sessions of its own session (`sid`) or user: back-channel (logout token) or front-channel (`iss`, `sid`)|OIDC Back-Channel / Front-Channel Logout|ADR-0047, #37|
|Sign-in requirement|What a sign-in must have been for a role, permission, part of the app or action: with a second step, recent, or of one scheme|`amr`, `acr`, `auth_time`|ADR-0047 (`SignInRequirement`, `AddModeratoSignInRequirements`)|
|Extra sign-in step (step-up)|A new sign-in on top of the session, because a requirement is not met; the page stays|OIDC `prompt=login`, `max_age`, `acr_values`|ADR-0047 (`RequireRecentSignIn`, `/bff/signed-in?step-up=`)|
|Session-expired dialog|The shell's dialog when the session is gone; signing in again in a new tab keeps the page and its form|`BroadcastChannel`|ADR-0047, #35|
|App shell (offline)|The precached `index.html` + build assets an installed PWA starts from without network; data still comes from the API|Service worker (Workbox, `vite-plugin-pwa`), web app manifest|ADR-0047|
|Sign-in policy|Who may sign in per scheme: `Open`, `InviteOnly`, `Rule`, own|-|ADR-0036 (`ISignInPolicy`)|
|Invitation|A mailed link that works once and lets one person in as an app user, with the roles it carries|-|ADR-0036 (`AddInvitations`)|
|Merge (surviving user, merged user)|Two app users of one person, in one tenant, become one: the surviving user gets the logins and roles; the merged user is blocked for good and its id stays only for old records|-|ADR-0036 (`AppUsersMerged`)|
|Known email|A new login has the email address of an existing user of the tenant; the app chooses what happens (`KnownEmailLinking`)|-|ADR-0036|
|Application (client)|What calls the app: the web application, an MCP client or an API client (`ApplicationKind`); all but the app's own web application use an access token|OAuth client; OpenIddict application|ADR-0066 (`IApplications`)|
|Client metadata document (CIMD)|The document an AI product publishes at its client ID, an `https` address; the app registers the product from it|OAuth Client ID Metadata Document|ADR-0066 (`KnownMcpClients`)|
|Dynamic client registration (DCR)|A client registers itself with a call to `/connect/register`; never verified|RFC 7591|ADR-0066|
|Verified client|An AI product on the allow-list (`VerifiedClients`), or one the app registered; the name of any other proves nothing|-|ADR-0066 (`McpClientSettings`)|
|Permission group|Permissions the app offers to applications under one name (`read`, `propose`, `decide`); a call gets those of its groups that its user has too|OAuth scope|ADR-0066 (`AddPermissionGroup`)|
|Consent|The user's answer to what an application may do: which permission groups, in which tenant; asked every time or remembered until something changes|OAuth consent; permanent authorization (OpenIddict)|ADR-0066 (`ConsentMemory`)|
|Permission effect|What the use cases behind a permission do at most: read, change or destroy; an AI client shows it with each tool|MCP tool annotations (`readOnlyHint`, `destructiveHint`)|ADR-0067 (`PermissionEffect`)|
|MCP endpoint|Address where AI clients find tools and resources of the app; the app chooses which modules are on it|MCP server|ADR-0067 (`MapModeratoMcp`)|
|Tool (MCP)|One use case an AI client can call, with its own permission|`[McpServerTool]`|ADR-0067 (`IModuleWithMcp`)|
|Tool list|What `tools/list` tells an AI client: names, parameters and descriptions; committed as `mcp/tools.json`, with a budget of the app|MCP `tools/list`|ADR-0067 (`McpToolList`)|
|Critical action (only in the app)|A use case only a person does, in the app itself; an AI client gets a link; the app decides which|-|ADR-0067 (`[OnlyInApp]`, `AppLinks`)|
|Personal key|A secret of one user for a program: bearer token with fixed groups (read, propose), expiry and tenants; hashed, shown once, revocable|API key (personal access token)|ADR-0066 (`IPersonalKeys`)|
|Connection|One application that has access as one user in one tenant; ends when the user is blocked, the token is revoked or the maximum lifetime is reached|OAuth authorization (OpenIddict)|ADR-0066 (`IUserConnections`, `IApplicationConnections`)|
|New connection notice|The message to the user when an application gets access; the host chooses whether there is one|-|ADR-0066 (`NewConnectionNotice`)|
|Rate limit|Calls allowed per minute: per user (apart for each application) and per application in a tenant; over it: 429|`System.Threading.RateLimiting`|ADR-0051 (`AddModeratoRateLimits`)|
|Access token (reference token)|The meaningless text an application sends with each call; its content stays in the app's database|OpenIddict reference access token|ADR-0066|
|Persona|Test login from `personas.json`; test environments only (integration tests: `persona` scheme; E2E: fake OIDC provider)|-|ADR-0036|
|Shared secret|A secret two processes of one app share, declared in both with `AddModeratoSharedSecret(key)`: generated in Development, required elsewhere|User secrets (`UserSecretsId`)|ADR-0017|
|Fake OIDC provider|Local OIDC provider for tests (`FakeOidcProvider`), real code flow, reads `personas.json`; replaces Keycloak|-|ADR-0036, #95|
|`IAppUserResolver`|Extension point that resolves (finds or creates) the app user for an unknown login|-|ADR-0036|
|Tenant / tenant id|Customer partition of data / its key (`TenantId`): a time-ordered GUID that never changes, on every tenant-owned row, in headers, messages and jobs; null = host scope|-|ADR-0064, ADR-0024 (`ITenantContext`)|
|Tenant slug|The readable name of a tenant (`TenantSlug`, a DNS label such as `acme`): for people, URLs and logs; never a key|-|ADR-0064|
|Tenant resolver|One way a request names its tenant (`ITenantResolver`): path, subdomain, header, session choice, claim or the app's own; the app chooses one or more in code|-|ADR-0064|
|Session choice|The tenant resolver that takes the tenant the browser signed in to last (`UseSessionChoice()`); every tab is in the same one|-|ADR-0064|
|Former slug|A slug a tenant had before a rename and still holds: it redirects until it is free or released (`FormerSlugs`)|-|ADR-0064|
|Suspended tenant|A tenant nobody gets into; the data stays, jobs and outgoing messages wait (`TenantStatus.Suspended`); lifted with `resume`|-|ADR-0064|
|Unit|A part of an organisation with its own data, below the tenant or in an app without tenants; key `UnitId`, a GUID that never changes|-|ADR-0065, `units.md`|
|Unit type|A kind of unit the app names in code by inheriting `Unit` or `Unit<TParent>` (for example workspace, project)|-|ADR-0065|
|Unit level|Where an entity's rows belong: owned by one unit type (`IsOwnedBy<TUnit>()`) or shared across units (`IsSharedAcrossUnits()`)|-|ADR-0065|
|Higher unit|A unit above another one; an entity may store it next to its own (`WithHigherUnitsUpTo<TUnit>()`)|-|ADR-0065|
|Visible units|The units on which the current user has one permission (`VisibleUnits`, from `IUnitAccess`): the filter of a list over units (`AcrossUnits`, `WhereVisible`)|-|ADR-0061|
|Unit tree|Every stored unit of the tenant with its parent, in memory (`IUnitTree`, `AddUnitTree<TDbContext>()`)|-|ADR-0061|
|Unit path|One unit with every unit above it (`UnitPath`): the unit of a scope|-|`Moderato.Units`|
|Unit slug|The readable name of a unit in the URL, unique within its parent; it can change, the `UnitId` never does (`UnitSlug`)|-|ADR-0065, `units-lifecycle.md`|
|Archived unit|A unit that is read-only and hidden, with every unit below it, until it is restored (`Unit.Archive`, `Unit.Restore`)|-|ADR-0065, `units-lifecycle.md`|
|Context gate|Decides whether captured work (a job, an outgoing message) may run now (`IContextGate`)|-|ADR-0064|

## Architecture
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|Work origin (`WorkOrigin`)|Where work comes from: application (the app itself or a client ID), channel, session, unit and the user acted for; set by the edge, carried into messages and jobs, recorded by the audit|-|ADR-0004, #314|
|System actor|The name of work without a user: a job, a message handler, the Migrator, another system (`system:job:…`, `integration:github`); full rights within its tenant|-|ADR-0068 (`SystemActors`, `ICurrentUser.SystemActor`)|
|Triggered by|The user who started or planned the work a system actor does|-|ADR-0068 (`ICurrentUser.TriggeredByUserId`)|
|Channel (`WorkChannels`)|How work comes in: `web`, `api`, `mobile` or `mcp`; none for system work|-|ADR-0004, #314|
|Child row (audit)|A row of an owned child table (`OwnsMany`: an order line) in the audit record of its aggregate (`AuditChildRow`)|Owned entity type|ADR-0004, #226|
|Audit category (`AuditCategory`)|Why an audit record exists, which decides who may read it: `change`, `read`, `security` or `custom` (the app's own events)|-|ADR-0004, #315|
|Audit period|One month (UTC) of audit records, a partition of the audit table; a search on a time range reads only its periods|Table partition|ADR-0004, #318|
|Security event|Something that happened to an account or its access: sign-in, roles, keys, consent, tenant suspended; an audit record of the identity module (`ISecurityEventRecorder`)|-|ADR-0004, #315|
|Audit extensions|App-specific data on an audit record (`IAuditScope.Extend("aiModel", …)`), where the framework has no field|-|ADR-0004, #314|
|Module (module name)|Vertical slice with own schema, wired explicitly; lowercase name prefixes routes, tables, wire names|-|ADR-0001, `new-module`|
|Edge|What a host serves from a module: web edge = its endpoints (`IModuleWithEndpoints`), worker edge = the subscriptions and jobs its core declares; raw input → typed values, errors → responses. Core = `IModule.Install`, needed by every host|Minimal API endpoints|ADR-0002, ADR-0012, ADR-0044|
|Host (web host, worker host)|Process that runs modules: HTTP host (`<App>.Host`) / optional background worker (`<App>.Worker`); zero modules is valid|`WebApplication`, `IHost`|ADR-0001, ADR-0033, ADR-0044|
|App modules|The explicit list of modules a host runs: the web host's `Setup/<App>Modules.cs` (`builder.Add<App>Modules()`), a worker's `AppModules.cs` with its adapters (`builder.AddAppModules()`); `AddReferencedModules()` generates it at compile time from the referenced `IModule`s (eject: copy `AppModules.g.cs`)|Composition root, `<App>.Composition` (replaced)|ADR-0044|
|Background work|A module's subscriptions and jobs; `Host:BackgroundWork` = `InProcess` (web host) or `Worker` (worker host)|`BackgroundService`|ADR-0044|
|Message receiving, job processing|Whether a host runs its modules' subscriptions (`MessageReceiving`) and jobs (`JobProcessing`), registered by the adapters; `HostConventions.EverySubscriptionAndJobHasAHost` checks that each has a host|`IsReceivingEnabled`, `IsServerEnabled`, `IsWorkerEnabled`|ADR-0044|
|Route prefix (module mount)|Path the host mounts a module's relative routes under: `/api/<module>`, framework modules (`IFrameworkModule`) `/api/moderato/<module>`, overridable per module|`MapGroup`|ADR-0044|
|Generated client|The app's `src/web/api` (`@<app>/api`), generated by `moderato-api generate` (orval): per module, from its own OpenAPI document, `@<app>/api/<module>` with one typed fetch function per `operationId`, its query and mutation options and its models; committed, `linguist-generated`, never edited or read, `moderato-api check` fails on drift|-|ADR-0048|
|Resource version|The aggregate version a response carries in its body (`version`); sent back as `If-Match: "<version>"` (`ifMatch(data)`). Not the `ETag`: that is the cache validator and may differ (combined validators, `W/` from proxies)|`ETag` / `If-Match` (RFC 9110)|ADR-0048, `dotnet-backend` api.md|
|Query scope|A module's query key factory, generated (`catalogQueries = queryScope('catalog')`) → keys `[scope, name, ...keyArgs]`; `queryOptions(name, (init) => fn(..., init), keyArgs)`, `mutationOptions(name, (body, init) => fn(..., body, init))` (not hooks); invalidate the module with `all()`|TanStack Query `queryOptions`, query key|ADR-0048|
|Form schema|The one Zod 4 mini schema (`zod/mini`) of a form, hand-written beside it (not the API body): `(t) => z.object(…)`, limits as named constants; `useSchemaForm` validates with it, `FormField` takes `isRequired`/`maxLength` from it|Standard Schema (TanStack Form validator)|ADR-0053, `react-frontend` forms-and-errors.md|
|Form problem|A failed save shown as one message above the form (`FormProblem`, from `mutation.error`); a server validation problem the form schema missed is a client/server mismatch: generic message + `validation-mismatch` telemetry event. A field the server names (`fieldErrors`) shows its message too (`useFieldErrors`)|`Alert` contract, TanStack Query mutation cache|ADR-0055, `react-frontend` forms-and-errors.md|
|List search|The URL state of a list page: page, page size, text `q`, sort, direction, filters. Route schema `listSearch(...)` (Zod mini, `z.catch` defaults, other params kept), spread into the route with `urlState(schema)` (defaults left out of the URL); the page reads and writes it with `useListSearch(route)`: page/sort push history, typing replaces it (debounced), clearing all filters pushes, any sort or filter change goes to page 1, a page beyond the last one to the last page|TanStack Router `validateSearch` (Standard Schema), `stripSearchParams`|ADR-0056, `react-frontend` shell.md|
|Tree|Things inside things that open and close (`Tree`): folders, a knowledge base, permissions. A node with children is a group; with `multiple` selection a group stands for every item under it|-|ADR-0060|
|Board|Cards in columns, and in rows when given (`Board`): work by state, a story map. Cell = where a column and a row meet; a move names the new cell and the two neighbours of the card there (`BoardMove`)|-|ADR-0060|
|Side panel|Details beside the list or page they come from (`SidePanel`): not modal = both sides usable, modal = the rest is dimmed and a click outside closes it; what is open is in the URL (`useSidePanel`)|-|ADR-0060|
|Status kind|What a status means to the user (`draft`, `waiting`, `running`, `active`, `done`, `attention`, `failed`, `inactive`); a feature maps its domain states to it, the adapter gives each kind one colour and icon (`StatusBadge`)|-|ADR-0060|
|Table engine|The headless table state inside the `Table` adapter: `@tanstack/react-table` with manual (server-side) sorting; the contract stays `columns/rows/sort/onSortChange`, no TanStack types in pages|TanStack Table `useTable`|ADR-0056|
|UI binding|At build time `moderatoUi()` turns `<contract package>/components` into the components of the combined sets; `ui.gen.ts` is its type check|Vite plugin (`resolveId`, `load`)|ADR-0040|
|Contract package|A package with component contracts (`moderato.uiContracts` in `package.json`): `ui-contracts` (base) or `ui-<topic>-contracts` of a UI module|-|ADR-0040, ADR-0060|
|Component catalogue|One line per UI component with what it is for (`react-frontend` components.md, also in `llms.txt`), linking to its page; generated from the contracts|-|ADR-0060|
|Combined set|An implementation listed under `combine`: an adapter, the implementation package of a UI module, or the app's own components|-|ADR-0040|
|Aggregate|Consistency boundary saved as a whole through a repository|-|ADR-0003, `dotnet-backend`|
|Domain event|Past-tense fact raised by an aggregate; never leaves its module|-|ADR-0019 (`IDomainEventHandler`)|
|Dead letter|A message or job that will never run again (retries used up or rejected). Listed by type, time, error, attempts, source and tenant, never its content; replay and discard are critical actions|`IDeadLetters` (messages), `IDeadJobs` (jobs); Service Bus dead-letter queue|#19, #20|
|Integration event|Cross-module/app fact published via the outbox; versioned wire contract|-|ADR-0019 (`IIntegrationEventHandler`)|
|Module host|Test host of one module without an app (`ModuleHostBuilder` in `Moderato.Testing.Integration`): the module, the platform defaults, test sign-in, fake clock, in-memory test server|-|ADR-0044 (Tests)|
|Outbox / inbox|Messages saved with the business change, sent later / received ids stored to drop duplicates|-|ADR-0019, ADR-0021|
|Notification inbox|A user's in-app list of notifications (unread, read, archived); not the message inbox above|-|Moderato.Notifications.Inbox|
|Mail type|One mail in code: a record with its data, name, description and text; queued with `mail.To(..).UseTemplate(..).Queue()`|-|ADR-0070|
|Sender profile|Who a mail is from: the system, a named profile (own From and Reply-To) or on behalf of a user (the user only as Reply-To)|`MailAddress` (From, ReplyTo)|ADR-0070|
|Mail catcher|A server that catches every mail for a developer to read and delivers none (Mailpit); its provider sets `IsDevCatcher`|-|ADR-0070|
|Recipient protection|Acceptance: listed addresses and domains get the mail, all others go to one test mailbox with the original recipient in the subject (`Moderato:Mail:Protection`)|-|ADR-0070|
|Mail building block|A ready piece of mail Markdown, also for admins: `::: button`, `::: box`, `::: details`; colours from the master layout|-|ADR-0070|
|Mail model contract|The fields a mail type's model offers plus the context variables every mail has; editors use it (`MailTemplateCatalog`)|-|ADR-0070|
|One-click unsubscribe|`List-Unsubscribe` with a POST address (RFC 8058) on optional notification mails; works without page or sign-in|-|ADR-0070|
|Failed mail|A mail that failed after all attempts: kept encrypted, listed for admins by type, time and error, never content|Dead letter|ADR-0070|
|Notification text|The title and body of a notification type in one channel and language: in code a translation, or a changed Markdown text with `{{ field }}` placeholders from the notification template module (`NotificationTextRules`)|-|ADR-0071|
|Notification type|One notification in code: a record with its data, key, channels, actions and translatable text; queued with `notifications.To(..).Send(..).Queue()`|-|ADR-0071|
|Summary mail|One mail that bundles the unread notifications of a user on a schedule (daily, weekly or own days)|Digest|ADR-0071|
|Message type (wire name)|`<module>.<kebab-name>.v<n>`, declared on the contract as `static MessageType` (`IIntegrationEvent<TSelf>`); new version (new type) on breaking change|CloudEvents `type`|ADR-0019, MOD0601|
|Subscription|A module's reaction to one integration event: `m.On<TEvent>().HandleWith<THandler>()` or a timeout subscription, named `<module>.<message type>`|-|ADR-0019|
|Published elsewhere|An integration event a module subscribes to that no module of the app publishes (another service or system); listed explicitly in `MessagingConventions.EverySubscribedEventIsPublished`|-|ADR-0019|
|Handler|Use-case handler (one command/query: `ICommandHandler`, `IQueryHandler`) or integration-event handler (one message type)|-|ADR-0072, `dotnet-backend`|
|Guard clause|An `if` without `else` that leaves early (`return`, `throw`, `break`, `continue`); its statement on its own line, a blank line after it|Guard clause (IDE2001: embedded statement on its own line)|`dotnet-backend` (platform.md), MOD0902|
|Job|Queued or recurring background work, name `<module>.<kebab-name>` as the job's `static Name`, args = ids only|-|ADR-0020 (`IJob<TArgs>`)|
|Job outcome|What a job returns: `JobOutcome.Succeeded`, `Retry(error)`, `Reject(error)` or `From(error)` by error kind; the runtime turns it into the adapter's `JobAttemptOutcome` (`Succeeded`, `Retry(delay)`, `Dead`, `Interrupted`)|-|ADR-0020, #22|
|Long-running process|Business flow over several steps and transactions, waiting minutes to months (order → payment → seats); never one transaction|-|ADR-0041|
|Choreography|Long-running process without a coordinator: aggregates own their state, modules react to integration events|-|ADR-0041|
|Timeout (process)|Delayed job scheduled from an event that calls an idempotent aggregate method at a deadline (hold expiry)|-|ADR-0041, ADR-0020|
|Timeout subscription|A subscription without a handler class that schedules the module's job: `m.On<TEvent>().ScheduleTimeout<TJob, TArgs>(args, dueAt, correlation)`, deduplication key `<job name>:<correlation>`; `MessageSubscription.TimeoutJob`|`IJobScheduler.ScheduleAsync`|ADR-0041|
|Process manager|Aggregate per process instance, keyed by a correlation ID; reacts to integration events and publishes `…Requested` integration events (as `OrderCheckoutRequested`); example: Banking's `Transfer`. Not called saga here: "saga" means different things per library|-|ADR-0041|
|Durable workflow|Orchestration as code replayed from its history by an engine (Durable Task, Durable Functions, Dapr Workflow, Temporal)|Durable Task SDK (`Microsoft.DurableTask`)|ADR-0041|
|Error kinds|`NotFoundError`, `InvalidReferenceError`, `StateConflictError`, `RuleViolationError`, `InvalidError`, `ConcurrencyError`: base of every domain error; the boundary maps kind → status (`Problems.From`) or retry/reject (`MessageOutcome.From`)|Problem Details (`IProblemDetailsService`)|ADR-0018, #15|
|Errors class|`public static partial class <Aggregate>Errors` in `Domain.Shared/<Aggregate>/Errors/`: one per aggregate, a nested sealed record per domain error (`OrderErrors.NotFound`); MODS0003 suppresses CA1034 on them|Nested types|`dotnet-backend`, #218|
|Result helpers|`ToOk`, `ToCreated`, `ToNoContent`, `ToResult` on a use case's `Task<Result<…>>`: success → typed result, error → Problem Details by kind or by the `error` override (`Problems.From/Validation/Create`); an endpoint stays one expression|`TypedResults`, `IResult`|ADR-0018, `Moderato.AspNetCore.ProblemDetails`|
|Strongly typed id|`[StronglyTypedId] readonly partial record struct CustomerId(long Value)`; primitive on the wire; no validation|`IParsable` (route binding)|ADR-0023|
|Guid kind|How a Guid ID makes new values: `GuidKind.V4` (random), `V7` (time-ordered), `SqlServerSequential`; required on a Guid ID|RFC 9562 versions 4 and 7|ADR-0023|
|SQL Server sequential Guid|Guid with the millisecond timestamp in the last 6 bytes, which SQL Server compares first: insert order in a clustered key (`SqlServerSequentialGuid`)|`SqlGuid` comparison order|ADR-0023|
|Value object|Immutable typed value; `Create` validates, `From`/`FromStorage` skips. Single-value ones are generated: `[ValueObject<TValue>] readonly partial record struct X;` with own `Validate` → error kind; `Create` → `Result`, `TryCreate`, `TryParse`, `From` (trusted), validating `[JsonConverter]`|`IParsable`/`ISpanParsable` (`TryParse` binding)|`dotnet-backend`, ADR-0042|
|Strongly typed value|Umbrella for strongly typed IDs and generated value objects: a `readonly partial record struct` wrapping one primitive; `IStronglyTypedValue<TSelf, TValue>`, one catalog and visitor per assembly (`<Module>StronglyTypedValues.Catalog`, `AddStronglyTypedValues`), generated `[JsonConverter]`; package `Moderato.StronglyTypedValues`|-|ADR-0042|
|ID owned elsewhere|A module's own ID type for an ID another module or external system assigns, marked `[StronglyTypedId(Owner = "reservations")]`: no `New`, no `GuidKind`, never value-generated; the catalog passes the owner; converted at the module edge|EF Core `ValueGeneratedNever`|ADR-0043|
|File container|A named place for files (`documents`) that the host maps to real storage: Azure container, S3 bucket or directory. Not a Docker container|-|ADR-0059, `Moderato.Files`|
|Upload zone|The container `uploads`: every upload goes there first, until an action picks the file up|-|ADR-0059, `files.md`|
|File scanner|Judges an upload before it can be used (`IFileScanner`): clean, malware or no verdict; the host chooses one, or none on purpose|-|ADR-0059, `Moderato.Files.md`|
|Quarantine|The container `quarantine`: infected uploads stay there as evidence for a set time, no endpoint reads it|-|ADR-0059|
|Pick-up|An action takes an uploaded, clean file for its entity; after the save the file moves to its own container|-|ADR-0059, `files.md`|
|Upload definition|What one upload action accepts and where its files end up (`FileUpload`), in code|-|ADR-0059, `files.md`|
|File owner|The entity a file belongs to (`FileOwner`); its module checks who may see the file. Not the uploader|-|ADR-0059, `files.md`|
|File path (`FilePath`)|Where a file lies in its container: tenant / folder / file id, built by the framework and kept in the file record|-|ADR-0059|
|Delivery (`FileDelivery`)|How a download reaches the browser, per container: `Stream` (through the app) or `Redirect` (short-lived storage link)|-|ADR-0059|
|Migration|Forward-only schema change of one module, `[Migration(yyyy_MM_dd_nnnn)]` class `M_<yyyyMMdd>_<nnnn>_<Name>` in the `Migrations/` folder of `<M>.Database.Migrations`; history in `<schema>.VersionInfo`|FluentMigrator `Migration` (not EF Core migrations)|ADR-0005|
|Migrator|The app's console app `<App>.Migrator`: runs every module's migrations before the new version starts, with DDL rights; any runner (pipeline step, container job) starts it. `ModeratoMigrator.RunAsync` is the process, `DatabaseMigrations.Configure` the app's list of steps (`MigratorBuilder`); `migrator.AddReferencedModules()` (generated) adds the module list from the referenced `<M>.Database.Migrations` marked `[assembly: ModuleMigrationsAssembly]`|`Host.CreateApplicationBuilder`|ADR-0005|
|Framework tables|Outbox, inbox and idempotency tables in the schema of each module; the framework creates, upgrades and cleans them (`FrameworkTables`, history `<schema>.ModeratoVersionInfo`)|-|ADR-0005|
|Frozen script|Framework table DDL that never changes once shipped (`OutboxTableScripts.CreateV1`); a new layout is a new `V2` script|-|ADR-0005|
|Expand → contract|Schema change in two releases: add first (old and new code both work), drop or rename only after the code stopped using it|-|ADR-0005|
|Schema-vs-model test|Per DbContext: the migrated database matches the EF Core model (`SchemaAssert.MatchesModelAsync<TDbContext>`)|EF Core relational model (`IRelationalModel`)|ADR-0005|
|String length|Max length of a text value: shared `StringLengths` (`Code`, `Name`, `Email`, `Description`, `Url`; `Default` for every unconfigured string column), a module constant only where different|`[MaxLength]`, EF Core `HasMaxLength`, pre-convention configuration `Properties<string>().HaveMaxLength`|#215|
|Colour scheme|Light, dark or system (follows the OS); every colour token holds both values, the shell's `ColorSchemeSelect` overrides the system on `<html data-color-scheme>`; not a tenant theme (that swaps the token values)|CSS `color-scheme`, `light-dark()`, `prefers-color-scheme`|ADR-0027, #39|
|Style (ready-made)|The look of an app: one set of values for the design tokens (`compact`, `warm`, `vivid`), light and dark; chosen by one import, no component code|CSS custom properties, cascade layers|ADR-0027, #472|
|Setting|A value an admin can change while the app runs, defined in code by its module: type, default, layers, permission per layer; key = its configuration path. A value only a deploy changes is an option|Options pattern (`IOptionsSnapshot<T>`)|ADR-0058, `Moderato.Settings`|
|Setting limit · lock|What a layer allows for a setting in itself and later layers (range or choices) · later layers follow this layer's value and cannot change it|-|ADR-0058|
|Secret setting|A setting whose value is a password or key: the setting holds a `SecretReference`, the value lies in the secret store of the host (`ISecretStore`). Not a shared secret|Data Protection, Azure Key Vault|ADR-0058|
|Setting layer|Who gave a setting its value, weak to strong: code, configuration, platform, plan, tenant, unit, user (`SettingLayer`); the strongest layer with a value wins. Not a module project layer|-|ADR-0058|
|Setting origin|What a settings screen tells about a value: set by the app, the platform or the tenant, and locked by whom (`SettingOrigin`); the layers code and configuration are both "app"|-|ADR-0058|
|Settings place · section|The page with all settings of an organisation (`/settings`) or of the platform (`/platform-settings`) · one module's own form in it, listed by the app|-|ADR-0058, `@moderato-dev/shell`|
|App languages|The one list of an app's languages, `languages.json` in the app root: a base language (fallback, source of the typed keys) and extra languages; every `locales` folder holds one `<language>.json` per entry (`MODERATO_WRITE_LOCALES=1` writes missing ones from the base)|`RequestLocalizationOptions` supported cultures|ADR-0009|

## Framework work
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|Package level|Reusability rank of a framework package, numbered: 0 = no dependencies beyond the BCL (every app, incl. `Domain.Shared` and contracts; also the families' `.Primitives`), 1 = building blocks without third-party technology, 2 = integrations binding a technology (ASP.NET Core, EF Core, Azure, test frameworks), 3 = modules; a package depends only on lower levels. Not "layer" (module project layers, `Moderato.Layer.*`)|-|ADR-0042|
|Group folder|Folder directly under `src/dotnet/` that says where a package lies: `Layers`, `Modules/<Family>`, `AspNetCore`, `EntityFrameworkCore`, `Core`, `Tooling`. Not its package level|-|ADR-0012|
|Package family|Packages that share the first name segment after `Moderato.` (`Moderato.Files.*`); a family with a framework module shares its folder `Modules/<Family>/`. Only `Moderato.Modules.*` is a framework module: with tables or screens|-|ADR-0012, ADR-0042|
|Abstractions package (`.Abstractions`)|The interfaces app code calls (or implements) of a package family, level 1, for `Application` and up: `MultiTenancy.Abstractions` with `ITenantContext`; references the family's `.Primitives`. Ports only adapters implement live in the runtime package (`Moderato.Messaging`)|`Microsoft.Extensions.*.Abstractions`|ADR-0042 (owner, 2026-12-16)|
|Primitives package (`.Primitives`)|The primitive and value types of a package family, usable in domain and contracts: level 0, allowed in `Domain.Shared`, contracts and messages (`MultiTenancy.Primitives` with `TenantId`, `Auditing.Primitives`); only where a family has such types. Replaces "contract-safe package"|`Microsoft.Extensions.Primitives`|ADR-0042 (owner, 2026-12-16)|
|Runtime package|The family package without suffix (`Moderato.Messaging`, `Moderato.Auditing`, `Moderato.Jobs`): default implementation plus the ports only adapters and the runtime use (`IOutboxStore`, `IMessageTransport`, `IAuditRecordSink`, `IRecurringJobs`); for `Module`, host and adapters|-|ADR-0042, ADR-0020|
|Opt-in family|A package family an app switches on as a whole with one MSBuild property read by `Moderato.Sdk` (`<ModeratoMultiTenancy>true</ModeratoMultiTenancy>`): the SDK adds the family package next to each layer package; default off, the app template sets it (not with `--single-tenant`)|`UseWPF` (property adds references)|ADR-0042, `Moderato.Sdk.md`|
|Bundle (layer package)|`Moderato.Layer.<ProjectLayer>` meta-package: no code, bundles the packages a module project layer may use (`Layer.Domain.Shared`/`Layer.Contracts`: level 0 incl. `.Primitives`; `Layer.Application`: `.Abstractions`); one per project. Opt-in families come through an SDK property (`ModeratoMultiTenancy`)|NuGet meta-package|ADR-0012, ADR-0042|
|Host part|One of the four files in the web host's `Setup/` and its line in `Program.cs`: platform, sign-in, own modules, Moderato modules|-|ADR-0051|
|Capability line|One line in a host part that switches a capability on (`AddModeratoMultiTenancy(...)`, `AddModeratoBff()`, `AddModeratoBearer()`); `UseModerato()` builds the pipeline for what was registered|Builder extension (`builder.AddX()`)|ADR-0051, `Moderato.Hosting.md`|
|Eject (pipeline)|Replace `UseModerato()` by the exact list of public calls it makes (`Moderato.Hosting.md`, What UseModerato does) to change the order|-|ADR-0051|
|Sign-in pipeline|What a sign-in package adds to `UseModerato()`: middleware after authentication, its endpoints, the module group (`ISignInPipeline`)|Middleware + endpoint conventions|ADR-0051|
|Skill / reference / checklist|Claude Code skill (`SKILL.md`) / convention file it loads / review list|-|ADR-0014, `docs/README.md`|
|ADR|Decision record: the why; skills cite the number|-|`docs/adr/`|
|Snippet|Marked region in Banking code (`tests/Banking`), compiled, tested, injected into skills|-|`docs/MAINTAINING.md`|
|Shared message|A message both stacks may format: every backend message, and a frontend message with the same key. Only forms both sides format alike (MODL013, MODL014, `moderato-i18n validate`)|-|ADR-0045|
|Shared vectors|Test cases in one JSON file that the .NET and the JavaScript test suites both run, so both stacks behave the same (ICU formatting: `tests/Shared/LocalizationContract`)|-|ADR-0045|
|Start CLI|`Moderato.Cli`, the .NET tool `moderato`: `dnx Moderato.Cli new <App>` turns an empty repository into an app that builds (templates, Claude Code settings, choices, first build); never re-implements the template|.NET tool, `dnx` (`dotnet tool exec`), System.CommandLine|#147, `Moderato.Cli.md`|
|App parameters schema|`moderato-app.schema.json` in the start CLI: JSON Schema 2020-12 of every `new` parameter; flags, help, prompts and the validation of answers files read it. `x-ask` = when to ask, `x-template-parameter` = passed to `dotnet new`|JSON Schema|`Moderato.Cli.md`|
|Answers file|JSON with the parameters of `moderato new` (`--from <file.json>`), validated against the app parameters schema; makes the run non-interactive|-|`Moderato.Cli.md`|
|Start plan|The ordered steps `moderato new` runs; deterministic from the answers, printed by `--dry-run`|-|`Moderato.Cli.md`|
|Harness|`samples/Ticketing`: built from skills + templates only to find gaps|-|`README.md`|
|Gap|Missing or wrong framework piece found while building; becomes an issue, never a sample workaround|-|`framework-feedback`|
|Gate|Check that must pass: build (0 warnings), CI on ready PRs (tests, docs-check), on-demand nightly (slow tests, pack/template smokes)|-|`docs/MAINTAINING.md`|
|PR gate|The one required check of a pull request (`ci.yml` job `PR gate`): passes when every job the change affects passed; unaffected jobs are skipped|GitHub required status check|`docs/MAINTAINING.md`|

## Releases and dependencies
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|Release branch|`release/N.x`: the previous major, patched during its support window; never merged back|-|ADR-0038|
|Upstream first|A fix lands on `main` with a test, then is backported|-|ADR-0038|
|Backport|Cherry-pick of a merged `main` fix onto a release branch, opened by `korthout/backport-action` on the label `backport release/N.x`|-|ADR-0038|
|Preview|Pre-release `vX.Y.0-preview.N` from `main`; npm `next`, image `edge`|NuGet prerelease version|ADR-0038|
|Dev version|`0.0.0-dev`: the version every committed file and local pack carries; only the release workflow stamps a real one|-|ADR-0038|
|Floating alias|A tag that moves to the newest version it stands for: npm dist-tags `latest`, `latest-N`, `next`; image tags `X.Y`, `X`, `latest`, `edge`|npm dist-tag|ADR-0038|
|Weekly release|Pending fixes batched into one release per week; critical and high CVEs ship immediately|-|ADR-0038|
|Vulnerability PR|Renovate PR fixing a CVE from a Dependabot alert; ignores the schedule|-|ADR-0037|
|Suppression file|Per-tool list of accepted findings, each with a reason and expiry (`.trivyignore`, `.gitleaksignore`, …)|-|ADR-0037|
|App version|An app's version: its git tag `vYYYY.N.P` (CalVer: year, release number, patch) computed by MinVer; `service.version` in telemetry|`AssemblyInformationalVersionAttribute`, MinVer|ADR-0046|
|App version header|`Moderato-App-Version` on every API response; the shell compares it with the frontend build version (`VITE_APP_VERSION`)|-|ADR-0046|
|New version banner|The shell's non-blocking "new version available – refresh" notice on a version mismatch; refresh goes through `refreshApp` (PWA hook)|-|ADR-0046|
|Out-of-date page|An open tab whose failed call was answered by another app version: "copy your work and refresh" instead of the error|-|ADR-0046|
|Environment banner|The shell's polite notice of the host's environment (`ACC`) above every page and as document title prefix; all but Production by default|-|ADR-0054|
|Environment header|`Moderato-Environment` on every response of a host with `AddModeratoFrontend`: the environment for a web app hosted apart|-|ADR-0054|
|Hotfix branch|`hotfix/YYYY.N` from the live tag `vYYYY.N.0`; its next patch tag deploys the fix|-|ADR-0046|
