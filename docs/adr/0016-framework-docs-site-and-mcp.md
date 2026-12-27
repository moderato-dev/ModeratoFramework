# ADR-0016: Docs site and MCP

Accepted · framework · 2026-12-08 (MCP hosting: after spike)

Amendment 2026-12-27 (owner, #565): the first part of the site is live before the generator (#502). Replaces the paths in decision 1 and the host in decision 4.
- GitHub Pages for now: `https://moderato-dev.github.io/ModeratoFramework/`. All links relative, so another host needs no other build.
- Published with every release from `main`, previews included; also by hand for a tag. Input = one tag, so the same tag gives the same site.
- Not for search engines: `noindex` on every page. It is a request; only a login (another host) keeps crawlers out.
- No version in the path = the latest release. No empty pages for what comes later.

|Path|What|When|
|-|-|-|
|`/`|Home|now|
|`/storybook/tailwind/`|Storybook of the Tailwind adapter|now|
|`/storybook/<adapter>/`|Another adapter|later|
|`/framework/`|Framework documentation|later, #502|
|`/modules/<module>/guide/` · `/install/` · `/options/`|Per module: for users · for developers|later, #502|
|`/releases/<version>/` · `/releases/upgrade/<version>/`|Release notes, upgrade guides|later, #502|
|`/v/<version>/<same path>`|An older version of any page|later|

## Context
- One markdown source (ADR-0014); wanted: versioned website, versioned remote MCP, `llms.txt` + `llms-full.txt`.
- Requirements for the site tool: well maintained, free, markdown as source, easy search, versions without copying docs.

## Site generator
|Tool|Maintained|Free|Search|Versions|LLM output|Stack fit|
|-|-|-|-|-|-|-|
|**Starlight** (Astro)|Active (plugins on Astro 7)|MIT|Built-in (Pagefind)|Plugin, or build per git tag|`starlight-llms-txt` or own script|Node/TS ✓|
|Docusaurus|Active|MIT|Plugin / Algolia|Built-in, **copies** docs per version|Community plugin|React ✓|
|Zensical|New, active|MIT core|Built-in, fast fuzzy|Not yet|Not yet|Python/Rust ✗|
|VitePress|Stable 1.6.4 (2025), 2.0 in alpha|MIT|Built-in|None|Plugin|Vue ✗|
|DocFX|Community (.NET Foundation)|MIT|Built-in|None|None|.NET ✓, API reference from XML|
|Material for MkDocs|End of maintenance (Nov 2026)|—|—|—|—|✗|

## Decision
1. **Starlight**; versions built **per git tag** into `/<version>/`, `/latest/` alias, `versions.json` for the switcher. No copied docs; fixes to an old version go via its release branch.
2. Build collects the existing markdown (skills, references, ADRs, upgrade guides, changelog, package docs); no extra front matter to maintain.
3. Per version: HTML, raw `.md`, `llms.txt` (index), `llms-full.txt` (everything), search index — all from `build-llms-txt.mjs` + Starlight.
4. Site: Azure Static Web Apps, **public** (Free plan). Docs hold no secrets; security by design, not obscurity. Restricting later = Standard plan + custom Entra auth, no rebuild.
5. MCP: remote HTTP, **protected** against abuse and cost explosion: Entra sign-in (our tenant), rate limit per user, max instance count, budget alert. Thin layer over the same build output (baked in per release): `list_versions`, `get_index(version)`, `get_doc(version, path)`, `search(version, query)`. Default version: the project's `global.json`.

## MCP hosting
|Option|For|Against|
|-|-|-|
|**Functions + MCP extension**|Serverless billing; built-in auth implementing the MCP auth spec with Entra|Functions programming model; self-hosted SDK mode still preview|
|Container Apps|Standard MCP SDK, portable; same platform as our apps; scale to zero|MCP auth flow to verify with Entra built-in auth|

Spike both with Claude Code as client; pick the one whose Entra sign-in and rate limiting work without workarounds. Record the choice here.

## Consequences
- One CI job per release: build site + MCP content for that tag, deploy both.
