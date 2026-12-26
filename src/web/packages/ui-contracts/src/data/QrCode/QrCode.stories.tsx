import { QrCode } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Data/QrCode' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Address: Story = {
  render: () => <QrCode label="Opens the example site" value="https://example.com/set-up" />,
};
