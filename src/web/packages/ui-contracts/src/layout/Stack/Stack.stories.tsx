import { Button, Stack, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/Stack' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Column: Story = {
  render: () => (
    <Stack gap="sm">
      <Text weight="bold">Daily account</Text>
      <Text tone="muted">BE68 5390 0754 7034</Text>
    </Stack>
  ),
};
export const Row: Story = {
  render: () => (
    <Stack direction="row" align="center" justify="between" wrap>
      <Text>3 payments wait for you.</Text>
      <Button size="sm">Show them</Button>
    </Stack>
  ),
};
