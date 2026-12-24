import { Card, Grid, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/Grid' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Cards: Story = {
  render: () => (
    <Grid minColumnWidth="sm" gap="lg">
      <Card title="Balance">
        <Text>€ 1,250.50</Text>
      </Card>
      <Card title="Limit">
        <Text>90% used today</Text>
      </Card>
      <Card title="Cards">
        <Text>2 active</Text>
      </Card>
    </Grid>
  ),
};
