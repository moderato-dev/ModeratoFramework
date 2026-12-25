import { Popover, Stack, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor } from 'storybook/test';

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

export const PopoverLong: Story = {
  name: 'Popover long content scrolls',
  render: () => (
    <Popover trigger="Notifications">
      <Stack testId="popover-long">
        {Array.from({ length: 40 }, (_, n) => (
          <Text key={n}>{`Notification ${n + 1}`}</Text>
        ))}
      </Stack>
    </Popover>
  ),
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('button'));
    const panel = canvas.getByTestId('popover-long').parentElement as HTMLElement;
    const { top, bottom } = panel.getBoundingClientRect();
    await expect(top).toBeGreaterThanOrEqual(0);
    await expect(bottom).toBeLessThanOrEqual(window.innerHeight);
    await expect(panel.scrollHeight).toBeGreaterThan(panel.clientHeight);
    await waitFor(() => expect(panel.tabIndex).toBe(0));
  },
};
