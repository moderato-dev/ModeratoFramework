import { Button, Card, EmptyState, Grid, Heading, PageHeader, Stack, Text } from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout' } satisfies Meta;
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

export const Headings: Story = {
  render: () => (
    <Stack gap="sm">
      <Heading level={1}>Heading 1</Heading>
      <Heading level={2}>Heading 2</Heading>
      <Heading level={3}>Heading 3</Heading>
      <Heading level={4}>Heading 4</Heading>
    </Stack>
  ),
};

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

export const Empty: Story = {
  render: () => (
    <EmptyState
      title="No payments yet"
      description="Payments you make appear here."
      action={<Button variant="primary">New payment</Button>}
    />
  ),
};
