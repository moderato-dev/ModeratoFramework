import { Menu } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { fn, userEvent } from 'storybook/test';

const meta = { title: 'Overlays/Menu' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const MenuStory: Story = {
  name: 'Menu',
  render: () => (
    <Menu
      label="Actions"
      onAction={fn()}
      items={[
        { id: 'rename', label: 'Rename' },
        { id: 'export', label: 'Export statements', isDisabled: true },
        { id: 'close', label: 'Close account', tone: 'danger' },
      ]}
    />
  ),
};
export const MenuOpen: Story = {
  ...MenuStory,
  name: 'Menu open',
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('button'));
  },
};
