import { RadioGroup, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/RadioGroup' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const options = [
  { value: 'current', label: 'Current account' },
  { value: 'savings', label: 'Savings account' },
  { value: 'term', label: 'Term deposit', isDisabled: true },
];

export const RadioGroupStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial="current">
        {(v, set) => (
          <RadioGroup name="type" label="Account type" options={options} value={v} onChange={set} />
        )}
      </Controlled>
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <RadioGroup
            name="type-h"
            label="Statement"
            orientation="horizontal"
            options={[
              { value: 'paper', label: 'Paper' },
              { value: 'digital', label: 'Digital' },
            ]}
            value={v}
            onChange={set}
            isRequired
            error="Choose a statement type."
          />
        )}
      </Controlled>
    </Stack>
  ),
};
