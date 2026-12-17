import {
  Checkbox,
  Combobox,
  DateField,
  Field,
  NumberField,
  RadioGroup,
  Select,
  Stack,
  Switch,
  TextField,
} from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { Controlled } from './state.js';

const meta = { title: 'Fields' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const options = [
  { value: 'current', label: 'Current account' },
  { value: 'savings', label: 'Savings account' },
  { value: 'term', label: 'Term deposit', isDisabled: true },
];

export const TextFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled initial="">
        {(v, set) => <TextField name="empty" label="Account name" value={v} onChange={set} />}
      </Controlled>
      <Controlled initial="Holiday savings">
        {(v, set) => (
          <TextField
            name="described"
            label="Account name"
            description="Shown on statements."
            value={v}
            onChange={set}
            isRequired
          />
        )}
      </Controlled>
      <Controlled initial="">
        {(v, set) => (
          <TextField
            name="invalid"
            label="Account name"
            value={v}
            onChange={set}
            isRequired
            error="Enter an account name."
          />
        )}
      </Controlled>
      <TextField name="disabled" label="Disabled" value="Locked" onChange={() => undefined} isDisabled />
      <TextField name="readonly" label="Read-only" value="BE68 5390 0754 7034" onChange={() => undefined} isReadOnly />
      <Controlled initial="">
        {(v, set) => <TextField name="notes" label="Notes" rows={4} value={v} onChange={set} />}
      </Controlled>
    </Stack>
  ),
};

export const NumberFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<number | null> initial={1250.5}>
        {(v, set) => (
          <NumberField
            name="amount"
            label="Amount"
            value={v}
            onChange={set}
            formatOptions={{ style: 'currency', currency: 'EUR' }}
            minValue={0}
          />
        )}
      </Controlled>
      <Controlled<number | null> initial={null}>
        {(v, set) => (
          <NumberField name="limit" label="Daily limit" value={v} onChange={set} isRequired error="Enter a limit." />
        )}
      </Controlled>
      <NumberField name="disabled" label="Disabled" value={3} onChange={() => undefined} isDisabled />
    </Stack>
  ),
};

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

export const CheckboxAndSwitch: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled initial={false}>
        {(v, set) => <Checkbox name="terms" label="I accept the terms" isSelected={v} onChange={set} />}
      </Controlled>
      <Controlled initial={false}>
        {(v, set) => (
          <Checkbox
            name="terms-invalid"
            label="I accept the terms"
            isSelected={v}
            onChange={set}
            isRequired
            error="Accept the terms to continue."
          />
        )}
      </Controlled>
      <Checkbox name="mixed" label="Some accounts" isSelected={false} isIndeterminate onChange={() => undefined} />
      <Checkbox name="disabled" label="Disabled" isSelected onChange={() => undefined} isDisabled />
      <Controlled initial={true}>
        {(v, set) => (
          <Switch
            name="notifications"
            label="Email notifications"
            description="Applies immediately."
            isSelected={v}
            onChange={set}
          />
        )}
      </Controlled>
    </Stack>
  ),
};

export const RadioGroupStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial="current">
        {(v, set) => <RadioGroup name="type" label="Account type" options={options} value={v} onChange={set} />}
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

export const DateFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled<string | null> initial="2026-12-10">
        {(v, set) => <DateField name="from" label="Start date" value={v} onChange={set} />}
      </Controlled>
      <Controlled<string | null> initial={null}>
        {(v, set) => (
          <DateField
            name="until"
            label="End date"
            value={v}
            onChange={set}
            minValue="2026-01-01"
            isRequired
            error="Enter an end date."
          />
        )}
      </Controlled>
      <DateField name="disabled" label="Disabled" value="2026-01-01" onChange={() => undefined} isDisabled />
    </Stack>
  ),
};

const customers = [
  { id: 'c1', label: 'Ada Lovelace', description: 'CUST-001' },
  { id: 'c2', label: 'Grace Hopper', description: 'CUST-002' },
  { id: 'c3', label: 'Alan Turing', description: 'CUST-003' },
];

function SearchingCombobox({ error, isLoading }: { error?: string; isLoading?: boolean }) {
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [inputValue, setInputValue] = useState('');
  const items = customers.filter((c) => c.label.toLowerCase().includes(inputValue.toLowerCase()));
  return (
    <Combobox
      name="customer"
      label="Customer"
      items={isLoading ? [] : items}
      selectedId={selectedId}
      onSelectionChange={setSelectedId}
      inputValue={inputValue}
      onInputChange={setInputValue}
      emptyText="No customers found."
      {...(isLoading ? { isLoading } : {})}
      {...(error ? { error, isRequired: true } : {})}
    />
  );
}

export const ComboboxStates: Story = {
  render: () => (
    <Stack gap="lg">
      <SearchingCombobox />
      <SearchingCombobox error="Choose a customer." />
      <SearchingCombobox isLoading />
    </Stack>
  ),
};

export const CustomField: Story = {
  render: () => (
    <Field
      name="colour"
      label="Card colour"
      description="A custom control gets the label and error wiring."
      error="Pick a colour."
    >
      {(control) => <input type="color" defaultValue="#1d4ed8" {...control} />}
    </Field>
  ),
};
