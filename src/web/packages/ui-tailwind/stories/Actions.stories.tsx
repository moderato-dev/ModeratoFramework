import { Button, Link, Stack } from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { fn } from 'storybook/test';

const meta = { title: 'Actions/Button', component: Button, args: { children: 'Save', onPress: fn() } } satisfies Meta<
  typeof Button
>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Primary: Story = { args: { variant: 'primary' } };
export const Secondary: Story = { args: { variant: 'secondary' } };
export const Danger: Story = { args: { variant: 'danger', children: 'Close account' } };
export const Ghost: Story = { args: { variant: 'ghost', children: 'Cancel' } };
export const Small: Story = { args: { size: 'sm' } };
export const Disabled: Story = { args: { variant: 'primary', isDisabled: true } };
export const Pending: Story = { args: { variant: 'primary', isPending: true } };
export const IconOnly: Story = { args: { 'aria-label': 'Close', children: <span aria-hidden="true">×</span> } };

export const Links: Story = {
  render: () => (
    <Stack>
      <p>
        Read the <Link to="/terms">terms</Link> first.
      </p>
      <Link to="/accounts" variant="standalone">
        All accounts
      </Link>
      <Link to="https://example.org" isExternal>
        External site
      </Link>
    </Stack>
  ),
};
