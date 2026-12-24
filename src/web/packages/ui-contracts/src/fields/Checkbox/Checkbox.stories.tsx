import { Checkbox, Stack, Switch } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/Checkbox' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const CheckboxAndSwitch: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled initial={false}>
        {(v, set) => (
          <Checkbox name="terms" label="I accept the terms" isSelected={v} onChange={set} />
        )}
      </Controlled>
      <Controlled initial={false}>
        {(v, set) => (
          <Checkbox
            name="terms-invalid"
            label="I accept the terms"
            isSelected={v}
            onChange={set}
            isRequired
            error="Accept the terms to continue."
          />
        )}
      </Controlled>
      <Checkbox
        name="mixed"
        label="Some accounts"
        isSelected={false}
        isIndeterminate
        onChange={() => undefined}
      />
      <Checkbox name="disabled" label="Disabled" isSelected onChange={() => undefined} isDisabled />
      <Controlled initial={true}>
        {(v, set) => (
          <Switch
            name="notifications"
            label="Email notifications"
            description="Applies immediately."
            isSelected={v}
            onChange={set}
          />
        )}
      </Controlled>
    </Stack>
  ),
};
