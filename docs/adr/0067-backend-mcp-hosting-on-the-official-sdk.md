# ADR-0067: MCP hosting on the official C# SDK, stateless

Accepted · backend · 2026-12-23

Amendment 2026-12-25: a critical action has no tool, a link into the app instead (#259); a call is audited before it runs (#308); the tool list is a committed contract (#309)

## Context
- AI products (Claude Code, claude.ai, Codex) use an app through MCP, over the internet (#305).
- The official C# SDK implements the protocol. The protocol itself still changes: sessions are gone from the 2026-07-28 version; sampling, roots and logging are deprecated.
- An AI knows the SDK's own style; an own layer over it is one more API to learn and maintain.

## Decision
- MCP runs on the official SDK, version 2.5 or later. Approved package (ADR-0006): `ModelContextProtocol.AspNetCore`.
- It is an opt-in package with one line in the host (ADR-0063). Callers sign in through the app's own authorization server (ADR-0066).
- Transport: Streamable HTTP, stateless. Everything a tool needs comes with each call (tenant and unit from the address or token, ids as parameters).
- Tools use the SDK attributes: `[McpServerToolType]`, `[McpServerTool]`, `[Authorize(Policy = ...)]`. A tool is a thin adapter to one use case and holds no rules.
- Moderato adds only what the SDK lacks, as SDK filters: `Result` → MCP answer with field, rule and solution (#307), audit and metrics (#308).
- Every call is audited in the module of the tool, before the use case runs; no audit, no call. What the client says about itself (the AI model) is recorded, never trusted.
- A critical action stays in the app: the use case is marked `[OnlyInApp]`, has no tool and takes no access token. The client app decides which. A tool may answer with a link to the page. Stronger sign-in for an AI: later (#424).
- An error is text, not structured content: clients check structured content against the output schema of the tool.
- The tool list of an endpoint (names, parameters, descriptions) is committed and compared by a test: a rename breaks what users approved. The app sets how many tools and characters an AI may have to read; no default.
- Modules register their tools explicitly. The client app chooses the address (under the tenant, an own host, or one for the whole app) and how tools are grouped into endpoints (#306); no default.

|Use|Later (#311, #312)|Do not use|
|-|-|-|
|Tools with annotations, structured output next to text, resources, progress, protected resource metadata, client registration by CIMD and DCR (#256)|Prompts, icons, paging of the tool list, questions to the user (elicitation), tasks, MCP Apps|Sessions, subscriptions, sampling, roots, MCP logging|

- Resources are never the only way to reach data: not every client reads them.

## Rejected
|Alternative|Why|
|-|-|
|Own protocol implementation|Much work, follows a moving standard|
|Own attributes or wrapper around the SDK|Extra API; an SDK change would touch the wrapper and every tool|
|Sessions on the server, for now|Would let the app report changes by itself and remember choices, but needs sticky sessions or a session store, and the newest protocol version dropped them. The SDK still has the setting; looked at again later (#312)|
|Fresh sign-in for a critical action of an AI|Owner: the person does it in the app; a link is enough|
|stdio transport|For programs on the user's computer, not for a hosted app|

## Consequences
- Runs on several instances without extra setup.
- The server cannot send a message on its own; a confirmation asked by the server comes later (#311).
- A breaking SDK change touches the thin tool classes and the filters, not the use cases.
- Which optional features Codex supports is not verified; test before relying on them.
