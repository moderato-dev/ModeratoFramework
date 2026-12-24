import { Badge, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback/Badge' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Badges: Story = {
  render: () => (
    <Stack direction="row">
      <Badge>neutral</Badge>
      <Badge tone="info">info</Badge>
      <Badge tone="success">open</Badge>
      <Badge tone="warning">pending</Badge>
      <Badge tone="danger">blocked</Badge>
    </Stack>
  ),
};
