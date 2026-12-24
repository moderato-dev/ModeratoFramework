import { Button, Card, Grid, PageHeader, Stack, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/PageHeader' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Page: Story = {
  render: () => (
    <Stack gap="lg">
      <PageHeader
        title="Daily account"
        description="BE68 5390 0754 7034"
        breadcrumbs={[{ label: 'Accounts', to: '/accounts' }, { label: 'Daily account' }]}
        actions={<Button variant="primary">Transfer</Button>}
      />
      <Grid minColumnWidth="md">
        <Card title="Balance" actions={<Button size="sm">Details</Button>}>
          <Text size="lg" weight="bold">
            € 1,250.50
          </Text>
        </Card>
        <Card title="Limit" headingLevel={2}>
          <Text tone="warning">90% used today</Text>
        </Card>
        <Card>
          <Text tone="muted">A card without a title is not a landmark.</Text>
        </Card>
      </Grid>
    </Stack>
  ),
};
