import { Select, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/Select' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const options = [
  { value: 'current', label: 'Current account' },
  { value: 'savings', label: 'Savings account' },
  { value: 'term', label: 'Term deposit', isDisabled: true },
];

export const SelectStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <Select
            name="kind"
            label="Account type"
            placeholder="Choose a type"
            options={options}
            value={v}
            onChange={set}
          />
        )}
      </Controlled>
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <Select
            name="kind-invalid"
            label="Account type"
            options={options}
            value={v}
            onChange={set}
            isRequired
            error="Choose an account type."
          />
        )}
      </Controlled>
      <Select
        name="kind-disabled"
        label="Disabled"
        options={options}
        value="current"
        onChange={() => undefined}
        isDisabled
      />
    </Stack>
  ),
};
