import { Progress, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback/Progress' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const ProgressStates: Story = {
  render: () => (
    <Stack>
      <Progress label="Uploading statement" value={40} />
      <Progress label="Preparing export" />
    </Stack>
  ),
};
