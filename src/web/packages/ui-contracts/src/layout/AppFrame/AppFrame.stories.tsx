import {
  AppFrame,
  Button,
  Card,
  Link,
  PageHeader,
  Stack,
  Text,
  TextField,
} from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { userEvent } from 'storybook/test';

const meta = {
  title: 'Layout/AppFrame',
  // The frame brings its own `<main>`: the preview adds none.
  parameters: { layout: 'fullscreen' },
} satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const page = () => (
  <AppFrame
    navigationLabel="Main"
    navigation={
      <>
        <Link to="/orders" variant="standalone">
          Orders
        </Link>
        <Link to="/customers" variant="standalone">
          Customers
        </Link>
      </>
    }
    actions={
      <>
        <Text tone="muted">Kim Peeters</Text>
        <Button size="sm">Sign out</Button>
      </>
    }
  >
    <Stack gap="lg">
      <PageHeader
        title="New order"
        description="An order holds the articles until it is paid. When the payment does not arrive in time, the articles go back in stock and the customer gets a message about it."
      />
      <Card title="Customer">
        <TextField name="name" label="Name" value="" onChange={() => undefined} />
      </Card>
    </Stack>
  </AppFrame>
);

export const WithPage: Story = { render: page };
export const SkipLink: Story = {
  render: page,
  play: async () => {
    await userEvent.tab();
  },
};
