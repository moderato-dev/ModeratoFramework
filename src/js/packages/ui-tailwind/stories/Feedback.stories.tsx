import { Alert, Badge, Button, Progress, Spinner, Stack, useToast } from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Spinners: Story = {
  render: () => (
    <Stack direction="row" align="center">
      <Spinner label="Loading accounts" size="sm" />
      <Spinner label="Loading accounts" />
      <Spinner label="Loading accounts" size="lg" />
    </Stack>
  ),
};

export const ProgressStates: Story = {
  render: () => (
    <Stack>
      <Progress label="Uploading statement" value={40} />
      <Progress label="Preparing export" />
    </Stack>
  ),
};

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

function ToastDemo() {
  const toast = useToast();
  return (
    <Stack direction="row">
      <Button onPress={() => toast.show({ tone: 'success', title: 'Account renamed' })}>Success toast</Button>
      <Button
        onPress={() =>
          toast.show({ tone: 'danger', title: 'Save failed', description: 'Try again later.', timeout: 0 })
        }
      >
        Persistent error toast
      </Button>
    </Stack>
  );
}

export const Toasts: Story = { render: () => <ToastDemo /> };
