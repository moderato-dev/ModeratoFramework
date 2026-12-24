# Mermaid

<!-- Generated from src/web/packages/ui-markdown-contracts/src/Mermaid/Mermaid.contract.ts: node scripts/component-docs.mjs -->

A diagram described in Mermaid text: a flow, a sequence, states. A diagram inside a longer text: a `mermaid` code block in `Markdown`.

```tsx
import { Mermaid } from '@moderato-dev/ui-markdown-contracts/components';

<Mermaid
  label="From order to delivery"
  diagram={`flowchart LR
A[Order] --> B{Paid?}
B -->|yes| C[Ship]
B -->|no| D[Remind]`}
/>

<Mermaid
  label="How a payment goes"
  diagram={`sequenceDiagram
Buyer->>Shop: Pay
Shop->>Bank: Ask
Note over Shop,Bank: At most five seconds
Bank-->>Shop: Approved
Shop-->>Buyer: Ticket`}
/>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: An image with `label` as its name; what the diagram says must also be in the text around it.
- Safe for text of anyone: no scripts, no HTML and no links, and the text cannot switch them on.
- Drawn after the first draw; until then, and when the text is no valid diagram, the text itself is shown.
- Fits the width it gets, and follows the light and dark colour scheme.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`diagram` (required)|`string`||The Mermaid source.|
|`label` (required)|`string`||Translated name: what the diagram shows.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
