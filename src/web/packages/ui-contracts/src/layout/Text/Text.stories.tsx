import { Stack, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/Text' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const TextStates: Story = {
  render: () => (
    <Stack gap="sm">
      <Text>Default text</Text>
      <Text tone="muted" size="sm">
        Muted small text
      </Text>
      <Text tone="success">Success</Text>
      <Text tone="danger" weight="bold">
        Danger bold
      </Text>
    </Stack>
  ),
};
