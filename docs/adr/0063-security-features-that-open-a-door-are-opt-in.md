# ADR-0063: Features that open a door are opt-in: own package, one visible line

Accepted · security · 2026-12-23

## Context
- A feature that is present but switched off is still an attack surface, and one wrong setting turns it on (#239).
- `Program.cs` already has one line per capability (ADR-0051), and only the chosen adapter is referenced (#210).
- Settings can be changed at runtime by a platform or tenant admin (ADR-0058).

## Decision
- A feature *opens a door* when it adds a way in, gives extra rights or shows data to someone new: passkeys, two-factor, self-registration, forgot password, support access, personal keys, API and MCP access, file share links.
- **In the framework** such a feature is its own package and is added by one line in code (`AddImpersonation()`). Not referenced = not in the app: no code, no endpoint, no table, no screen.
- Leaving it out is leaving out the line and the package. No configuration switch turns it on or off for the whole app.
- Runtime settings only tune a feature the code added, for example which tenants may use it, within the bounds of ADR-0058.
- Package referenced but the line is missing: the feature stays off and the app writes a warning at start that names the package, the line to add, or to remove the package.
- **In a client app** the same clarity without a package: such a feature is added by one visible line in the module or `Program.cs`, never hidden behind only a configuration switch.
- Other features (a breadcrumb, an image preview) need no own package.

## Rejected
|Alternative|Why|
|-|-|
|One identity package with switches|The code is present in every app; a setting can open a door|
|Build error for a package without its line|Owner: a warning at start is enough|
|Every feature its own package|Dozens of tiny packages, a long `Program.cs`|
|Own project per feature in client apps|Splits up small apps for little gain|

## Consequences
- Each new feature issue answers: does this open a door?
- The review checklist asks the same, for the framework and for apps. The warning can be missed in a log, so the checklist also looks for a package without its line.
- First users: personal keys and MCP access (preview.8), then the sign-in features of Phase 3.
