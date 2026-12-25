# Moderato.AspNetCore.Mcp: audit, metrics and traces per call

Part of [Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md).

## Audit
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

## Metrics and traces
|Meter `Moderato.Mcp`|What|
|-|-|
|`moderato.mcp.tool.calls` · `.errors`|Calls · those that did not succeed|
|`moderato.mcp.tool.duration` · `.answer_size`|Seconds · bytes the AI has to read|

- Tags: `mcp.tool`, `mcp.application`, `mcp.outcome` (`done`, `failed`, `refused`, `error`, `cancelled`). No user or tenant. With `McpClientPolicy.All` every unknown client is an application of its own.
- One trace per call: request → the SDK's span → use case. A client that names a trace of its own is linked, and the use case stays in the trace of the request.
- [Moderato.ServiceDefaults](Moderato.ServiceDefaults.md) collects both; names in `McpTelemetry`.
