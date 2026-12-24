import { NumberField, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/NumberField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const NumberFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<number | null> initial={1250.5}>
        {(v, set) => (
          <NumberField
            name="amount"
            label="Amount"
            value={v}
            onChange={set}
            formatOptions={{ style: 'currency', currency: 'EUR' }}
            minValue={0}
          />
        )}
      </Controlled>
      <Controlled<number | null> initial={null}>
        {(v, set) => (
          <NumberField
            name="limit"
            label="Daily limit"
            value={v}
            onChange={set}
            isRequired
            error="Enter a limit."
          />
        )}
      </Controlled>
      <NumberField
        name="disabled"
        label="Disabled"
        value={3}
        onChange={() => undefined}
        isDisabled
      />
    </Stack>
  ),
};
