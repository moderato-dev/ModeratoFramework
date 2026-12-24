import { Tabs, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Navigation/Tabs' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const TabsStory: Story = {
  name: 'Tabs',
  render: () => (
    <Tabs
      aria-label="Account"
      tabs={[
        { id: 'overview', label: 'Overview', content: <Text>Balance and recent activity.</Text> },
        { id: 'statements', label: 'Statements', content: <Text>Monthly statements.</Text> },
        {
          id: 'audit',
          label: 'Audit trail',
          content: <Text>Not available.</Text>,
          isDisabled: true,
        },
      ]}
    />
  ),
};
