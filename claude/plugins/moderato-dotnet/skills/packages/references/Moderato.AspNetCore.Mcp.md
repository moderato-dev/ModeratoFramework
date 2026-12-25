# Moderato.AspNetCore.Mcp

Status: endpoints, tools and resources with a permission, answers and errors, paging, annotations, progress, links into the app, audit and metrics per call. Not yet: contract tests (#309), template option (#310).

Lets AI clients (Claude, Codex) use the app over MCP, on the official C# SDK (ADR-0067): Streamable HTTP, no sessions. Opt-in (ADR-0063). Clients connect through [Moderato.Modules.AuthorizationServer](Moderato.Modules.AuthorizationServer.md).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Mcp" />` in the module's API project and the host.
2. Host: `builder.AddModeratoMcp();` and, after `app.UseModerato()`, one `MapModeratoMcp` per endpoint.

## Use
```csharp
// using Moderato.AspNetCore.Mcp;   also for WithArgument and ToResource below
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

No default: the app chooses the address and the tools. With a host of its own `/` stays the start page of the app on every other host. Without sessions each call brings everything it needs: ids are parameters.

## Permissions
- `[Authorize(Policy = <permission>)]` on the method (or class). A caller without the permission does not see the tool, and its call is refused. Resources the same.
- In a unit the roles on that unit decide, as for endpoints.
- Every endpoint takes an access token only (`RequireAccessToken()`); 401 names where to connect. Without the authorization server module: whoever the app's own scheme signs in, so use bearer tokens there, not only a cookie.
- `[AllowAnonymous]` on a tool: everyone who may use the endpoint, thus still a token.

## Answers
```csharp
[McpServerTool, Description("Opens an account for a customer.")]
[Authorize(Policy = BankingPermissions.AccountsOpen)]
public Task<Result<AccountOpened, OpenAccountError>> OpenAccount(CustomerId customerId, OpenAccountRequest request,
    CancellationToken cancellationToken) =>
    openAccount.HandleAsync(customerId, request, cancellationToken)
        .WithArgument(error => error switch { AccountErrors.InvalidName => "request.name", _ => null });
```
|The tool returns|The client gets|
|-|-|
|A value, or a `Result` with one|The value as text and as structured content; its type is the output schema|
|`Result<TError>` that succeeds|`{"isDone":true}`|
|A `Result` that fails|`isError` with `{"errors":[{"field","code","rule","parameters","solution"}]}`|
|`PagedResult<T>`|One page with `totalItems` and `totalPages`|
|`string`, or content of the SDK|As is, no schema|

- `rule`: the translated error; `solution`: what to do, by error kind (`locales/*.json`, reworded in the app's overlay). `code` and `parameters`: as in [Problem Details](Moderato.AspNetCore.ProblemDetails.md).
- `field`: `WithArgument` names it, only where an error is about one argument. Without it return the result of the use case as it is.
- Arguments are checked before the tool runs, all at once: unknown, missing, wrong type, invalid value object, data annotations (also the maximum page size).
- A list is a `PagedResult<T>` with a `PageRequest` parameter; another list type, or a page without that parameter, stops the start. A short fixed list: wrap it in a record. Never cut an answer without saying so.
- JSON as the app's API (`ConfigureHttpJsonOptions`), typed IDs as their value.
- An unexpected exception: a general message, no details.

## Annotations
The effect of a permission group tells the client which tools only read and which destroy; clients ask their user first.
```csharp
builder.AddAuthorizationServerModule(server => server   // with UseMcpClients(...), as on its page
    .AddPermissionGroup("read", PermissionEffect.Reads, BankingPermissions.AccountsRead)
    .AddPermissionGroup("decide", PermissionEffect.Destroys, BankingPermissions.AccountsClose));
```
|Effect|`readOnlyHint`|`destructiveHint`|
|-|-|-|
|`Reads`|true|false|
|`Changes`|false|false|
|`Destroys`|false|true|
|not said|absent: the client assumes the worst|absent|

- In several groups: the smallest effect. The tool's own `[McpServerTool(ReadOnly = true)]` goes first.
- Without the authorization server module: `services.Configure<PermissionOptions>(o => o.SetEffect(PermissionEffect.Reads, …))`.
- Only a hint: it gives and refuses nothing.

## Only in the app
A critical action (a refund) has no tool. A tool can send the user to the page: `Task<InAppAction>` from `links.DoInAppAsync(instruction, "/backoffice/payments", ct)`, with `AppLinks links` in the constructor. When and how: [critical actions](../../../../moderato-engineering/skills/security/references/critical-actions.md).
- The answer: `isDone` false, `message` for the AI, `instruction`, `link`, and the names of `tenant` and `unit`.
- The link has the tenant and unit of the call when they are in the app's addresses (`UsePath`). A tenant that is only in the session is named, not chosen: the user may have to switch.
- `mcp.AppAddress`: required when the endpoint has a host of its own; `https://{tenant}.example.com` with a subdomain per tenant.

## Resources and progress
```csharp
[McpServerResource(UriTemplate = "accounts://{accountId}/statement", MimeType = "text/markdown")]
[Authorize(Policy = BankingPermissions.AccountsRead)]
public Task<string> Statement(AccountId accountId, CancellationToken cancellationToken) =>
    getStatement.HandleAsync(accountId, cancellationToken).ToResource();   // an error of the use case → MCP error
```
- Not every client reads resources: give the same data in a tool too.
- Progress: a parameter `IProgress<ProgressNotificationValue>`; it reaches clients that ask for it, during the call.

## Audit, metrics and traces
Every call to a tool is recorded in the audit of the module of that tool, before the use case runs: a call that cannot be recorded does not happen.
|Key|When|
|-|-|
|`audit.mcp.tool-called` `{tool}`|The caller may use the tool; also when the use case then fails|
|`audit.mcp.tool-refused` `{tool}`|No permission|

- User, application (client ID), channel `mcp`, tenant, unit and trace are on the record, as on every other. Category `custom`: read with the module's right for changes.
- From a call to what it changed: the `parentScopeId` of the call is the `scopeId` of the changes, or their `parentScopeId` when the handler begins a scope. The `scopeId` of the call is only its own. All share the `traceId`.
- AI model: extension `aiModel`, when the client names it in the `_meta` of the call (key `gen_ai.request.model`, or `mcp.AiModelMetaKey`). There is no standard for it, and which products send it is not verified. A claim of the client: never give rights on it.
- A module with tools and without audit: the host does not start, until it chooses `builder.AddModeratoMcp(mcp => mcp.WithoutAudit("support"))`.
- Reads of a resource are not recorded: offer sensitive data as a tool.

|Meter `Moderato.Mcp`|What|
|-|-|
|`moderato.mcp.tool.calls` · `.errors`|Calls · those that did not succeed|
|`moderato.mcp.tool.duration` · `.answer_size`|Seconds · bytes the AI has to read|

- Tags: `mcp.tool`, `mcp.application`, `mcp.outcome` (`done`, `failed`, `refused`, `error`, `cancelled`). No user or tenant. With `McpClientPolicy.All` every unknown client is an application of its own.
- One trace per call: request → the SDK's span → use case. A client that names a trace of its own is linked, and the use case stays in the trace of the request.
- [Moderato.ServiceDefaults](Moderato.ServiceDefaults.md) collects both; names in `McpTelemetry`.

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
