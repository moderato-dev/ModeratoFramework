import { Button, Card, Stack, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/Card' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Cards: Story = {
  render: () => (
    <Stack>
      <Card title="Balance" actions={<Button size="sm">Details</Button>}>
        <Text size="lg" weight="bold">
          € 1,250.50
        </Text>
      </Card>
      <Card>
        <Text tone="muted">A card without a title is not a landmark.</Text>
      </Card>
    </Stack>
  ),
};
export const Phone: Story = {
  render: () => (
    <div style={{ width: '16rem' }}>
      <Card title="Setting Tenant/Reservations:Orders:MaxTicketsPerOrder">
        <Text>A long name wraps.</Text>
      </Card>
    </div>
  ),
};
