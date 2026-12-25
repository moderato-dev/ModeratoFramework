# ADR-0027: Frontend: tokens, BEM CSS modules, own ICU port (i18n: see ADR-0045), QUERY codegen, size budget

Accepted · frontend · 2026-12-11

Amendment decided 2026-12-16: split into five ADRs, ICU via libraries, API client generator replacement, build-time UI binding (#38, #42, #44, #40)

## Amendment 2026-12-25 (owner): ready-made styles (#472)
- `ui-tailwind` ships three styles over the same components: `compact` (businesslike, dense), `warm` (friendly, spacious), `vivid` (colourful, modern). A style = one CSS file with other values for the design tokens, light and dark. An app imports one and can override single tokens; only that file is in its bundle.
- So density, borders, shadows and heading type are named tokens too, and components use nothing else for them (tested). No component code per style: what tokens cannot do becomes a token or an issue.
- Cascade layer `style` (after `theme`): a style beats the neutral values, an app's own `:root` beats the style, in any import order. Branding per tenant (#74) builds on the same tokens.

## Context
- UI components must be themeable and accessible without business code, and the bundle must not grow unnoticed.
- The backend's ICU subset (ADR-0009) has to behave the same in the browser; HTTP `QUERY` and OpenAPI 3.2 are newer than the common tooling.

## Decision
- Styling: design tokens are the only source of colour, spacing, type and radius (`@moderato-dev/ui-tailwind`, Tailwind v4 `@theme static`, defaults cleared). Components are CSS modules written in BEM; they use Tailwind utilities only through `@apply` inside the CSS module, never as utility classes in TSX. Components implement the contracts of `@moderato-dev/ui-contracts` (native HTML + React Aria); another adapter replaces them.
- i18n: `@moderato-dev/i18n` has its own ICU parser, formatter and plural rules (the backend's subset; replaced by FormatJS, see ADR-0045); i18next only loads namespaces (`parseInterpolation: false`). A Vite step emits typed keys and ICU parameter types; a locale validator checks every language against the base file.
- API client: types generated from the committed `openapi/<Host>.json` (`moderato-api`, openapi-typescript). openapi-typescript 7 ignores OpenAPI 3.2 `query` operations (and 3.1 `x-oai-additionalOperations.QUERY`), so the generator lifts each into a synthetic `post` path, generates, and puts it back as `query` in the AST. Remove the workaround when the tool supports `QUERY`. Amended by ADR-0048 (#44): orval generates the client, openapi-typescript and the lift are gone.
- Size: `@moderato-dev/size-budget` (`moderato-size`) fails the build when gzipped output passes the limits in a package's `size-budget.json` (ui-tailwind: 28 kB script (23 before `Board`, #345; 18 before `FileField` and `FileList`, #330; 17 before `DateTimeField` and toggle buttons, #49; 15 before `Tree` and `SidePanel`, #340, #341; 14 before `StatusBadge` and table filters, #342), 12 before one file per component (ADR-0040), 10 kB CSS).

## Rejected
|Alternative|Why|
|-|-|
|Utility classes in TSX|Business and layout code would depend on one styling library; adapters could not be swapped|
|i18next's own interpolation / ICU plugin|No typed parameters; behaviour differs from the backend's subset|
|Hand-written API types|Drift from the backend (ADR-0014: generated)|
|`POST /search` for complex searches|`QUERY` is the verb (api.md); the workaround is small and temporary|

## Consequences
- The ICU subset is implemented twice (backend, frontend); a change to it changes both.
- The `QUERY` lift is code to delete later (deleted by ADR-0048).
