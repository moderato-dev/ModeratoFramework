import { Button, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { fn, userEvent } from 'storybook/test';

const meta = {
  title: 'Actions/Button',
  component: Button,
  args: { children: 'Save', onPress: fn() },
} satisfies Meta<typeof Button>;
export default meta;
type Story = StoryObj<typeof meta>;

export const SaveAndCancel: Story = {
  render: () => (
    <Stack direction="row">
      <Button type="submit" variant="primary">
        Save
      </Button>
      <Button variant="ghost" onPress={() => undefined}>
        Cancel
      </Button>
    </Stack>
  ),
};
export const Primary: Story = { args: { variant: 'primary' } };
export const Secondary: Story = { args: { variant: 'secondary' } };
export const Danger: Story = { args: { variant: 'danger', children: 'Close account' } };
export const Ghost: Story = { args: { variant: 'ghost', children: 'Cancel' } };
export const Small: Story = { args: { size: 'sm' } };
export const Disabled: Story = { args: { variant: 'primary', isDisabled: true } };
export const Pending: Story = { args: { variant: 'primary', isPending: true } };
export const IconOnly: Story = {
  args: { 'aria-label': 'Close', children: <span aria-hidden="true">×</span> },
};
export const Focused: Story = {
  play: async () => {
    await userEvent.tab();
  },
};
