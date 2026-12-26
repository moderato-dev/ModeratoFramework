# QrCode

<!-- Generated from src/web/packages/ui-contracts/src/data/QrCode/QrCode.contract.ts: node scripts/component-docs.mjs -->

A QR code for another device to scan, e.g. to set up an authenticator app. Show the same value as text beside it: not everybody can scan.

```tsx
import { QrCode } from '@moderato-dev/ui-contracts/components';

<QrCode label="Opens the example site" value="https://example.com/set-up" />
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: An image named by `label`; dark on white in every theme, so that a camera reads it.
- A change of `value` draws a new code; it is not announced.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string`||The text in the code, most often an address. Nothing leaves the browser.|
|`label` (required)|`string`||Translated name: what scanning it does.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
