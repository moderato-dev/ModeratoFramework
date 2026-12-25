# Alert

<!-- Generated from src/web/packages/ui-contracts/src/feedback/Alert/Alert.contract.ts: node scripts/component-docs.mjs -->

A message inside the page that stays: a failure, a warning, a notice. A short confirmation after an action: a toast (`ToastProvider`).

```tsx
import { Alert } from '@moderato-dev/ui-contracts/components';

<Alert tone="info" title="Maintenance">
  Payments are delayed tonight.
</Alert>

<Alert tone="success">The account was renamed.</Alert>
```

## Behaviour

- Keyboard: None of its own; buttons in `actions` are in the tab order.
- Accessibility: `role="alert"` (assertive) or `role="status"` (polite); the text says what is wrong, not only the colour.
- Stays until the caller removes it; never takes the focus.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`tone` (required)|`Exclude<Tone, 'neutral'>`||Meaning and colour.|
|`title`|`string`||Short first line.|
|`children` (required)|`ReactNode`||The message.|
|`actions`|`ReactNode`||Buttons or links that help to solve it.|
|`live`|`'polite' \| 'assertive' \| 'off'`|`'assertive'` for danger and warning, `'polite'` for info and success|How it is announced: `assertive` interrupts, `off` for a notice that was already there.|
|`scrollIntoViewFor`|`unknown`||The failure this alert answers: each new value scrolls the alert into view, when it is not. For the answer to a button further down the page (`FormProblem` does it).|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Meaning of a message or status; the adapter gives it a colour. */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
```
