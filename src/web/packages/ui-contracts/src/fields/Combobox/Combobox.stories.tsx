import type { ComboboxProps } from '../../index.js';
import { Combobox, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { userEvent } from 'storybook/test';

const meta = { title: 'Fields/Combobox' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const customers = [
  { id: 'c1', label: 'Ada Lovelace', description: 'CUST-001' },
  { id: 'c2', label: 'Grace Hopper', description: 'CUST-002' },
  { id: 'c3', label: 'Alan Turing', description: 'CUST-003' },
];

function SearchingCombobox(props: Partial<ComboboxProps>) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [inputValue, setInputValue] = useState('');
  const items = customers.filter((c) => c.label.toLowerCase().includes(inputValue.toLowerCase()));
  return (
    <Combobox
      name="customer"
      label="Customer"
      items={items}
      selectedId={selectedId}
      onSelectionChange={setSelectedId}
      inputValue={inputValue}
      onInputChange={setInputValue}
      emptyText="No customers found."
      {...props}
    />
  );
}

export const ComboboxStates: Story = {
  render: () => (
    <Stack gap="lg">
      <SearchingCombobox />
      <SearchingCombobox error="Choose a customer." isRequired />
      <SearchingCombobox items={[]} isLoading />
    </Stack>
  ),
};

export const ComboboxOpen: Story = {
  render: () => <SearchingCombobox />,
  play: async ({ canvas }) => {
    await userEvent.type(canvas.getByRole('combobox'), 'a');
  },
};
