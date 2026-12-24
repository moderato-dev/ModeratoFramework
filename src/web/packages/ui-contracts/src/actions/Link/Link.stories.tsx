import { Link, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Actions/Link' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Links: Story = {
  render: () => (
    <Stack>
      <p>
        Read the <Link to="/terms">terms</Link> first.
      </p>
      <Link to="/accounts" variant="standalone">
        All accounts
      </Link>
      <Link to="https://example.org" isExternal>
        External site
      </Link>
    </Stack>
  ),
};
