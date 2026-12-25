import { Mermaid } from '../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { within } from 'storybook/test';

const meta = { title: 'Markdown/Mermaid' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const isDrawn =
  (name: string): NonNullable<Story['play']> =>
  async ({ canvasElement }) => {
    await within(canvasElement).findByRole('img', { name }, { timeout: 10_000 });
  };

export const Flow: Story = {
  render: () => (
    <Mermaid
      label="From order to delivery"
      diagram={`flowchart LR
  A[Order] --> B{Paid?}
  B -->|yes| C[Ship]
  B -->|no| D[Remind]`}
    />
  ),
  play: isDrawn('From order to delivery'),
};

export const Sequence: Story = {
  render: () => (
    <Mermaid
      label="How a payment goes"
      diagram={`sequenceDiagram
  Buyer->>Shop: Pay
  Shop->>Bank: Ask
  Note over Shop,Bank: At most five seconds
  Bank-->>Shop: Approved
  Shop-->>Buyer: Ticket`}
    />
  ),
  play: isDrawn('How a payment goes'),
};

export const States: Story = {
  render: () => (
    <Mermaid
      label="The states of an order"
      diagram={`stateDiagram-v2
  [*] --> Placed
  Placed --> Paid
  Placed --> Cancelled
  Paid --> [*]`}
    />
  ),
  play: isDrawn('The states of an order'),
};

export const NoValidDiagram: Story = {
  render: () => (
    <Mermaid label="From order to delivery" diagram={'flowchart LR\n  A[Order --> B'} />
  ),
};
