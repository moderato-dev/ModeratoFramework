# Glossary

Use these words in code, ADRs and skills; prefer native .NET/ASP.NET Core terms and APIs over custom ones (less custom code and packages = less maintenance and fewer vulnerabilities); a new term is added here in the same commit.

## Identity and access
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|App user|The person in the app; owns roles, logins, references; its id is the session `sub`|Current user = `ClaimsPrincipal` (`HttpContext.User`)|ADR-0036, ADR-0024|
|Login|One way to sign in: provider + key (Google account, Entra account, `DOMAIN\user`); belongs to one app user. Adding one = adding a login|`UserLoginInfo` (`LoginProvider`, `ProviderKey`), `UserManager.AddLoginAsync`|ADR-0036|
|Sign-in scheme|A named authentication handler per app (`oidc`, `windows`, `local`, `persona`)|Authentication scheme (`AddOpenIdConnect`, `AddNegotiate`, `SignInManager`)|ADR-0036, ADR-0026|
|Role|Named set of permissions; belongs to the app user, never to a login|`ClaimTypes.Role`|ADR-0036, #83|
|Permission|Right to run one use case (`<module>.<area>.<action>`), defined in code per module|Authorization policy + requirement (`RequireAuthorization`)|#71, `security`|
|Permission category / level|Display group of permissions (like Azure DevOps PAT scopes) / optional preset of dependent permissions; storage stays explicit permissions|-|#71, #83|
|Role source|The one leading origin of an app user's roles (claims, groups, database, own)|-|ADR-0036 (`IRoleSource`)|
|Sign-in policy|Who may sign in per scheme: `Open`, `InviteOnly`, `Rule`, own|-|ADR-0036 (`ISignInPolicy`)|
|Persona|Test login from `personas.json`; test environments only|-|ADR-0036|
|`IAppUserResolver`|Extension point that resolves (finds or creates) the app user for an unknown login|-|ADR-0036|
|Tenant / tenant id|Customer partition of data / its DNS-label id; null = host scope|-|ADR-0024 (`ITenantContext`)|

## Architecture
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|Module (module name)|Vertical slice with own schema, wired explicitly; lowercase name prefixes routes, tables, wire names|-|ADR-0001, `new-module`|
|Edge|Web/worker layer: endpoints, message and job runners; raw input → typed values, errors → responses|Minimal API endpoints|ADR-0002, ADR-0012|
|Host (web host, worker host)|Process that runs modules: HTTP host / background worker; zero modules is valid|`WebApplication`, `IHost`|ADR-0001, ADR-0033|
|Aggregate|Consistency boundary saved as a whole through a repository|-|ADR-0003, `dotnet-backend`|
|Domain event|Past-tense fact raised by an aggregate; never leaves its module|-|ADR-0019 (`IDomainEventHandler`)|
|Integration event|Cross-module/app fact published via the outbox; versioned wire contract|-|ADR-0019 (`IIntegrationEventHandler`)|
|Outbox / inbox|Messages saved with the business change, sent later / received ids stored to drop duplicates|-|ADR-0019, ADR-0021|
|Message type (wire name)|`<module>.<kebab-name>.v<n>`; new version on breaking change|-|ADR-0019|
|Handler|Use-case handler (one command/query) or integration-event handler (one message type)|-|`dotnet-backend`|
|Job|Queued or recurring background work, name `<module>.<kebab-name>`, args = ids only|-|ADR-0020 (`IJob<TArgs>`)|
|Error kinds|`NotFound`, `InvalidReference`, `StateConflict`, `RuleViolation`, `Invalid`, `Concurrency`: base of every domain error; the boundary maps kind → status|Problem Details (`IProblemDetailsService`)|ADR-0018, #15|
|Strongly typed id|`[Id] readonly partial record struct CustomerId(long Value)`; primitive on the wire|`IParsable` (route binding)|ADR-0023|
|Value object|Immutable typed value; `Create` validates, `FromStorage` skips|-|`dotnet-backend`|

## Framework work
|Term|Meaning|Native .NET term / API|Where|
|-|-|-|-|
|Skill / reference / checklist|Claude Code skill (`SKILL.md`) / convention file it loads / review list|-|ADR-0014, `docs/README.md`|
|ADR|Decision record: the why; skills cite the number|-|`docs/adr/`|
|Snippet|Marked region in Banking code (`tests/Banking`), compiled, tested, injected into skills|-|`docs/MAINTAINING.md`|
|Harness|`samples/Ticketing`: built from skills + templates only to find gaps|-|`README.md`|
|Gap|Missing or wrong framework piece found while building; becomes an issue, never a sample workaround|-|`framework-feedback`|
|Gate|Check that must pass: build (0 warnings), CI (tests, docs-check, smokes), nightly (slow tests)|-|`docs/MAINTAINING.md`|
