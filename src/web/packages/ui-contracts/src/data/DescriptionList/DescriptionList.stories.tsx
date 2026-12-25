import { Badge, DescriptionList } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Data/DescriptionList' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const DescriptionListStory: Story = {
  name: 'DescriptionList',
  render: () => (
    <DescriptionList
      items={[
        { term: 'IBAN', description: 'BE68 5390 0754 7034' },
        { term: 'Holder', description: 'Ada Lovelace' },
        { term: 'Status', description: <Badge tone="success">open</Badge> },
      ]}
    />
  ),
};
export const Phone: Story = {
  render: () => (
    <div style={{ width: '16rem' }}>
      <DescriptionList
        items={[{ term: 'Session', description: '01JGXQ7K4M9R2T5V8W1Y3Z6B0CDEFGHJKMNPQRSTVWXYZ' }]}
      />
    </div>
  ),
};
