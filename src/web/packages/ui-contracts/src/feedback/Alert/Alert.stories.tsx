import { Alert, Button, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback/Alert' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Alerts: Story = {
  render: () => (
    <Stack>
      <Alert tone="info" title="Maintenance">
        Payments are delayed tonight.
      </Alert>
      <Alert tone="success">The account was renamed.</Alert>
      <Alert tone="warning" title="Limit almost reached">
        You used 90% of your daily limit.
      </Alert>
      <Alert tone="danger" title="Payment failed" actions={<Button size="sm">Try again</Button>}>
        The beneficiary bank is unavailable.
      </Alert>
      <Alert tone="info" live="off">
        A static notice that is not announced.
      </Alert>
    </Stack>
  ),
};
