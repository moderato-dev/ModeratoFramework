# Progress

<!-- Generated from src/web/packages/ui-contracts/src/feedback/Progress/Progress.contract.ts: node scripts/component-docs.mjs -->

How far a longer task is: an upload, an export. A short wait of unknown length: `Spinner`.

```tsx
import { Progress } from '@moderato-dev/ui-contracts/components';

<Progress label="Uploading statement" value={40} />

<Progress label="Preparing export" />
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: A native `<progress>` with a visible label.
- Without `value` it moves without showing how far the task is.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`label` (required)|`string`||What is running.|
|`value`|`number`||How far, from 0 to `max`; leave out when unknown.|
|`max`|`number`|`100`|The value at which the task is done.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
