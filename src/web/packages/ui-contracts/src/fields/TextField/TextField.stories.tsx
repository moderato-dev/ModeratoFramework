import { Stack, TextField } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';
import { fn, userEvent } from 'storybook/test';

const meta = { title: 'Fields/TextField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const TextFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled initial="">
        {(v, set) => <TextField name="empty" label="Account name" value={v} onChange={set} />}
      </Controlled>
      <Controlled initial="Holiday savings">
        {(v, set) => (
          <TextField
            name="described"
            label="Account name"
            description="Shown on statements."
            value={v}
            onChange={set}
            isRequired
          />
        )}
      </Controlled>
      <Controlled initial="">
        {(v, set) => (
          <TextField
            name="invalid"
            label="Account name"
            value={v}
            onChange={set}
            isRequired
            error="Enter an account name."
          />
        )}
      </Controlled>
      <TextField
        name="disabled"
        label="Disabled"
        value="Locked"
        onChange={() => undefined}
        isDisabled
      />
      <TextField
        name="readonly"
        label="Read-only"
        value="BE68 5390 0754 7034"
        onChange={() => undefined}
        isReadOnly
      />
      <Controlled initial="">
        {(v, set) => <TextField name="notes" label="Notes" rows={4} value={v} onChange={set} />}
      </Controlled>
    </Stack>
  ),
};

export const TextFieldFocused: Story = {
  render: () => <TextField name="focused" label="Account name" value="" onChange={fn()} />,
  play: async () => {
    await userEvent.tab();
  },
};
