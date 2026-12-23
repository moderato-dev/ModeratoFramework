import { Spinner, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback/Spinner' } satisfies Meta;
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
