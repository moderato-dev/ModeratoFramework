import type { StatusKind } from '../../index.js';
import { Stack, StatusBadge } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Feedback/StatusBadge' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Basic: Story = {
  render: () => <StatusBadge kind="active">On sale</StatusBadge>,
};

const kinds: Record<StatusKind, string> = {
  draft: 'Draft',
  waiting: 'Awaiting payment',
  running: 'Importing',
  active: 'On sale',
  done: 'Paid',
  attention: 'To review',
  failed: 'Refused',
  inactive: 'Closed',
};

export const Kinds: Story = {
  render: () => (
    <Stack direction="row">
      {Object.entries(kinds).map(([kind, text]) => (
        <StatusBadge key={kind} kind={kind as StatusKind}>
          {text}
        </StatusBadge>
      ))}
    </Stack>
  ),
};
