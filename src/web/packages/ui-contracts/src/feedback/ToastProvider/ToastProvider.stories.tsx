import { useToast } from '../../index.js';
import { Button, Stack, ToastProvider } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { userEvent } from 'storybook/test';

const meta = { title: 'Feedback/ToastProvider' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

function ToastDemo() {
  const toast = useToast();
  return (
    <Stack direction="row">
      <Button onPress={() => toast.show({ tone: 'success', title: 'Account renamed' })}>
        Success toast
      </Button>
      <Button
        onPress={() =>
          toast.show({
            tone: 'danger',
            title: 'Save failed',
            description: 'Try again later.',
            timeout: 0,
          })
        }
      >
        Persistent error toast
      </Button>
    </Stack>
  );
}

export const Toasts: Story = {
  render: () => (
    <ToastProvider>
      <ToastDemo />
    </ToastProvider>
  ),
};

export const ToastShown: Story = {
  ...Toasts,
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getAllByRole('button')[1]!);
  },
};
