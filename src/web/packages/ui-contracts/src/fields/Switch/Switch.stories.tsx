import { Stack, Switch } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/Switch' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const SwitchStates: Story = {
  render: () => (
    <Stack gap="lg">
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
      <Switch
        name="disabled"
        label="Disabled"
        isSelected={false}
        onChange={() => undefined}
        isDisabled
      />
    </Stack>
  ),
};
