import { Heading, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/Heading' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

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
