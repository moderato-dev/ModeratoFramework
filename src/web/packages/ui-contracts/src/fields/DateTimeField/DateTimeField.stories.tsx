import { DateTimeField, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/DateTimeField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

// Local time on purpose: the story looks the same in every time zone.
const at = (local: string) => new Date(local).toISOString();

export const DateTimeFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial={at('2026-12-10T20:00')}>
        {(v, set) => (
          <DateTimeField
            name="starts"
            label="Starts"
            description="The doors open one hour earlier."
            value={v}
            onChange={set}
          />
        )}
      </Controlled>
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <DateTimeField
            name="ends"
            label="Ends"
            value={v}
            onChange={set}
            minValue={at('2026-12-10T20:00')}
            isRequired
            error="Enter when it ends."
          />
        )}
      </Controlled>
      <DateTimeField
        name="disabled"
        label="Disabled"
        value={at('2026-01-01T09:30')}
        onChange={() => undefined}
        isDisabled
      />
    </Stack>
  ),
};
