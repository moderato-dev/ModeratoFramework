# Moderato.AspNetCore.Mcp

Status: endpoints, tools and resources with a permission. Not yet: audit and metrics per call (#308), contract tests (#309), template option (#310).

Lets AI clients (Claude, Codex) use the app over MCP, on the official C# SDK (ADR-0067): Streamable HTTP, no sessions. Opt-in (ADR-0063). Clients connect through [Moderato.Modules.AuthorizationServer](Moderato.Modules.AuthorizationServer.md).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Mcp" />` in the module's API project and the host.
2. Host: `builder.AddModeratoMcp();` and, after `app.UseModerato()`, one `MapModeratoMcp` per endpoint.

## Use
```csharp
// Module: a tool is a thin adapter to one use case; attributes of the SDK
[McpServerToolType]
public sealed class AccountTools(
    FindAccountsHandler findAccounts
)
{
    [McpServerTool, Description("Finds accounts by name or number.")]
    [Authorize(Policy = BankingPermissions.AccountsRead)]
    public Task<PagedResult<AccountItem>> FindAccounts(FindAccountsQuery query, CancellationToken cancellationToken) =>
        findAccounts.HandleAsync(query, cancellationToken);
}

public sealed class BankingModule : IModule, IModuleWithMcp
{
    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<AccountTools>().AddResources<AccountDocuments>();
}

// Host: what is where; nothing is on an endpoint until it says so
app.UseModerato();
app.MapModeratoMcp("/mcp", mcp => mcp.AddModules());                      // everything of every module
app.MapModeratoMcp("/mcp/support", mcp => mcp
    .AddModule<SupportModule>()                                           // one module
    .AddModule<BankingModule>("find_accounts", "get_account"));           // some tools or resources of another
```

## Address
|You want|Map|Tenant|
|-|-|-|
|Under the tenant (and unit)|`"/mcp"` with `UsePath("/t/{tenant}")`: `/t/acme/mcp`; with units `/t/acme/w/core/mcp`|From the address|
|A host of its own|`MapModeratoMcp("/", …).RequireHost("mcp.example.com")`; the host also serves sign-in and `/connect`: register its redirect address at the identity provider|From the token|
|One address for the whole app|`"/mcp"`|From the token|

No default: the app chooses the address and the tools. Without sessions each call brings everything it needs: ids are parameters.

## Permissions
- `[Authorize(Policy = <permission>)]` on the method (or class). A caller without the permission does not see the tool, and its call is refused. Resources the same.
- In a unit the roles on that unit decide, as for endpoints.
- Every endpoint takes an access token only (`RequireAccessToken()`); 401 names where to connect. Without the authorization server module: whoever the app's own scheme signs in, so use bearer tokens there, not only a cookie.
- `[AllowAnonymous]` on a tool: everyone who may use the endpoint, thus still a token.

## Behaviour
|Case|Result|
|-|-|
|Channel in the audit and `ICurrentOrigin`|`mcp`|
|Tool without `[Authorize]` or `[AllowAnonymous]` · permission no module declares|The host does not start|
|Two tools with one name on one endpoint · unknown name in `AddModule<T>("…")` · module not installed · endpoint without tools|The host does not start|
|`WithTools<T>()` on the SDK's builder|The host does not start: name the tool in a module|
|Tool class|One instance per call, services from the request|
|OpenAPI document|MCP endpoints are not in it|

`AddModeratoMcp()` returns the SDK's `IMcpServerBuilder`, for its own options and filters. Not used: sessions, subscriptions, sampling, roots, MCP logging (ADR-0067).

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0067 · ADR-0066 · ADR-0063
