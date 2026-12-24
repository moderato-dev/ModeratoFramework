import { DateField, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/DateField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const DateFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial="2026-12-10">
        {(v, set) => <DateField name="from" label="Start date" value={v} onChange={set} />}
      </Controlled>
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <DateField
            name="until"
            label="End date"
            value={v}
            onChange={set}
            minValue="2026-01-01"
            isRequired
            error="Enter an end date."
          />
        )}
      </Controlled>
      <DateField
        name="disabled"
        label="Disabled"
        value="2026-01-01"
        onChange={() => undefined}
        isDisabled
      />
    </Stack>
  ),
};
