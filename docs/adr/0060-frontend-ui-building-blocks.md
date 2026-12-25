# ADR-0060: UI building blocks: one big base, dedicated UI modules for specials, the contract is the spec, a done bar with a real browser

Accepted · frontend · 2026-12-23

## Context
- Apps need more than the 34 components of today: tree, side panel, upload, Markdown (#338). Each block must serve more kinds of apps than Studio; what is specific to one app stays in that app.
- About 10% of the contract props are documented; the main reader is an AI building from the skills.
- The accessibility test runs in jsdom: no layout, no colours, so contrast and visible focus are not checked in CI.
- Every contract in `ui-contracts` must have an implementation in the app's adapter (ADR-0040): a poor fit for large, optional blocks.

## Decision
**Packages**
- Big base: `ui-contracts` + `ui-tailwind` hold every common component (tree, side panel, upload, status badge included).
- Large specials are dedicated UI modules, one per topic: Markdown, Markdown editor, later for example a map or full calendar. Each is split like the base: a contract package and an implementation package, styled by the app's design tokens. Apps without it install nothing extra.
- A module never defines a component contract. A module that needs a special depends on its contract package only, never on an implementation.
- UI modules extend the base contracts: together they form one set, one key per component. The app registers by combining implementations (base, UI modules, its own), at build time (ADR-0040, #412).
- One check verifies that every required contract is filled in; the message names the module and the contract. While developing, the app runs and only that component shows the error; the type check, CI and the release build stop.
- The same component name in two combined sets is an error. An app replaces a component only on purpose, under `replace`.

**Library per component**
|Component|Library|
|-|-|
|Tree, side panel, board|react-aria|
|Table|TanStack Table inside our `Table` contract, list state in the URL (ADR-0056)|
|Markdown rendering|react-markdown + remark-gfm, raw HTML off; shiki, loaded lazily|
|Mermaid|`mermaid`, loaded only when shown, `securityLevel: strict`|
|Markdown editor|Milkdown (core and presets, own toolbar) behind our `MarkdownEditor` contract, loaded only on a page that edits (#344)|
- Milkdown was chosen over MDXEditor (it loses text that Milkdown keeps) and over a plain text field. No library type is in the contract and the value is Markdown, so a wiki or real-time editing can be added later.

- No library type appears in a contract.
- `Tree` has one contract with an optional virtualised mode (`isVirtualized`): react-aria's Tree in its Virtualizer. The spike passed (#340, below); headless-tree + TanStack Virtual stays the fallback behind the same contract.

|Spike 2026-12-24: `Tree` in Chromium, production build, busy 4-core machine|First draw|Arrow key (median)|Choose a row|Open or close a group|
|-|-|-|-|-|
|10,000 items on one level|0.4 s|42 ms|132 ms|-|
|50,000 in 500 open groups|2.0 s|26 ms|49 ms|140–218 ms|
|5,000 siblings in one group|0.6 s|42 ms|31 ms|16–70 ms|
|Not virtualised: 200 / 500 / 2,000 rows|0.7 / 0.9 / 6.4 s|107 / 287 / 1,222 ms|105 / 204 / 1,112 ms|74–173 / 193–299 / 616–1,356 ms|

- So: virtualise from about 200 visible rows. The open react-aria bug (adobe/react-spectrum#11175: cost grows with the siblings of a row) is not felt at these sizes; more than 10,000 siblings was not measured.

- `Board` (#345): one React Aria `GridList` per cell in one CSS grid, so mouse, touch, keyboard and screen reader share one drag and drop. One menu for all cards, and only a cell with a changed card is drawn again. Not virtualised: a cell seldom has more than 200 cards.

|Measured 2026-12-25: `Board` with 500 cards in 12 cells, Chromium, production build, busy 4-core machine|Time|
|-|-|
|First draw (page included)|1.0 s|
|Arrow key (median)|45 ms|
|Open the menu / move through it|0.5 s / 0.3-0.5 s|
|Pick up by keyboard / next place / drop|1.2-2.1 s / 0.06 s / 0.4-0.6 s|

- Markdown and Mermaid are one UI module (`ui-markdown-contracts` + `ui-markdown`): a diagram is mostly a code block in a text. Mermaid 13 draws without the DOM and reads its colours from CSS variables, which take the design tokens; links in a diagram are off, on top of `strict`.

|Measured 2026-12-24 (#343), playground, gzip|Extra|
|-|-|
|App without the UI module|0 kB, no files|
|First load of an app with it|0.3 kB (styles 0.6 kB)|
|Page that shows Markdown|51 kB|
|First code block with a known language|54 kB + the language (C#: 12 kB)|
|First diagram|about 150 kB (a flowchart)|

**The contract is the spec**
- Every component, prop and event has TSDoc in the contract; behaviour goes in the tags `@keyboard`, `@a11y`, `@behaviour`. A check fails on a missing one.
- Docs for people and AI are generated from the contract and its stories, never written twice (#339): `scripts/component-docs.mjs`, in docs-check. The AI path is skill → catalogue (one line per component) → one page. Storybook shows the same texts as `Docs/<Name>` stories, without an extra package.

**Done bar, per component (base and specials)**
- [ ] Contract with complete TSDoc, and its implementation.
- [ ] A Storybook story per state.
- [ ] axe and keyboard tests in jsdom: fast, on every change.
- [ ] axe on every story in a real browser, light and dark, in CI when a UI package changes: contrast and focus. Through Storybook's Vitest add-on.
- [ ] Screenshot per story compared with the approved image (Vitest `toMatchScreenshot`). Images are committed and made only in the CI container, because machines render differently; approving a change = committing the new image.
- Packages approved by the owner, development only (ADR-0006): `@storybook/addon-vitest`, `@vitest/browser-playwright`, `playwright`.

**Layout is right by construction** (#48)
- The app frame is a contract too (`AppFrame`): landmarks, "skip to content", side margins and largest page width come from the adapter, not from each app.
- The adapter limits the length of a line of text and the width of a field; features have no prop for it.
- Checks: contrast of the token pairs in a unit test; the lint rule refuses styling and component libraries in a feature.

## Rejected
|Alternative|Why|
|-|-|
|Large blocks in the base, marked optional|Every app installs the libraries; contracts need an "optional" concept|
|Contract of a special in the base package|Every adapter would have to implement it, or contracts need an "optional" concept|
|A module defines its own component contract|Two modules would each define a map; a dedicated UI module is shared|
|jsdom only, contrast checked by hand|Depends on somebody looking|
|Chromatic for screenshots, now|Stories go to an outside service, paid above the free tier; the owner may choose it later|
|Lighthouse per component|Scores whole pages; looked at later|

## Consequences
- #339 comes first: documentation and check before new blocks. Then #340 tree, #341 side panel, #342 table and status badge, #343 Markdown, #344 editor, #330 upload.
- The real browser may find contrast errors in existing components: fix them when the check is added.
- Screenshots add image files to git and can give a false alarm after a browser update.
- #412 (binding at build time) comes before the first special; it must also read contract packages outside `ui-contracts`.
