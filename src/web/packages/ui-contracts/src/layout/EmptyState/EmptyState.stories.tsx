import { Button, EmptyState } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/EmptyState' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Empty: Story = {
  render: () => (
    <EmptyState
      title="No payments yet"
      description="Payments you make appear here."
      action={<Button variant="primary">New payment</Button>}
    />
  ),
};
