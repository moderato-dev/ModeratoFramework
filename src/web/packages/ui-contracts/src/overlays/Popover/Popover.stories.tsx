import { Popover, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { userEvent } from 'storybook/test';

const meta = { title: 'Overlays/Popover' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const PopoverStory: Story = {
  name: 'Popover',
  render: () => (
    <Popover trigger="What is an IBAN?">
      <Text>The international number of a bank account.</Text>
    </Popover>
  ),
};

export const PopoverOpen: Story = {
  ...PopoverStory,
  name: 'Popover open',
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('button'));
  },
};
