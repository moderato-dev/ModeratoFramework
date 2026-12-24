# ToggleButtonGroup

<!-- Generated from src/web/packages/ui-contracts/src/actions/ToggleButtonGroup/ToggleButtonGroup.contract.ts: node scripts/component-docs.mjs -->

`ToggleButton`s that belong together: a row of seats, text styles, filters. One of a few that is saved with a form: `RadioGroup`.

```tsx
import { ToggleButtonGroup } from '@moderato-dev/ui-contracts/components';

<ToggleButtonGroup aria-label="Row A">
  {seats.map((seat) => (
    <ToggleButton
      key={seat}
      size="sm"
      isSelected={chosen.includes(seat)}
      isDisabled={seat === 'A5'}
      onChange={(isSelected) => {
        set(isSelected ? [...chosen, seat] : chosen.filter((s) => s !== seat));
      }}
    >
      {seat === 'A5' ? 'A5 (sold)' : seat}
    </ToggleButton>
  ))}
</ToggleButtonGroup>

<ToggleButtonGroup aria-label="Period">
  {['Day', 'Week', 'Month'].map((period) => (
    <ToggleButton
      key={period}
      isSelected={period === view}
      onChange={() => {
        set(period);
      }}
    >
      {period}
    </ToggleButton>
  ))}
</ToggleButtonGroup>
```

## Behaviour

- Keyboard: One stop for Tab, which returns to the button used last; the arrow keys move between the buttons and skip disabled ones.
- Accessibility: A named `toolbar`.
- Holds no state: each button has its own `isSelected`. For one pressed at a time, let `onChange` of a button release the others.
- Buttons that do not fit continue on the next line.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The `ToggleButton`s.|
|`aria-label` (required)|`string`||Name of the group for a screen reader, e.g. "Row A".|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
