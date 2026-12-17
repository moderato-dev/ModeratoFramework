import {
  Checkbox,
  Combobox,
  DateField,
  Field,
  NumberField,
  RadioGroup,
  Select,
  Switch,
  TextField,
} from '@moderato-dev/ui-contracts';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from './render.js';

describe('TextField', () => {
  it('labels its input and reports each keystroke', async () => {
    const onChange = vi.fn();
    renderUi(<TextField name="name" label="Account name" value="" onChange={onChange} />);
    await userEvent.type(screen.getByLabelText('Account name'), 'D');
    expect(onChange).toHaveBeenCalledWith('D');
  });

  it('keeps native constraints for assistive technology and hides the visual marker', () => {
    renderUi(<TextField name="name" label="Account name" value="" onChange={vi.fn()} isRequired maxLength={50} />);
    const input = screen.getByRole('textbox', { name: 'Account name' });
    expect(input).toBeRequired();
    expect(input).toHaveAttribute('maxlength', '50');
  });

  it('with an error is invalid and described by the error and the description', () => {
    renderUi(
      <TextField
        name="name"
        label="Account name"
        description="Shown on statements."
        value=""
        onChange={vi.fn()}
        error="Enter an account name."
      />,
    );
    const input = screen.getByRole('textbox', { name: 'Account name' });
    expect(input).toBeInvalid();
    expect(input).toHaveAccessibleDescription('Shown on statements. Enter an account name.');
  });

  it('with rows is a textarea', () => {
    renderUi(<TextField name="notes" label="Notes" rows={3} value="" onChange={vi.fn()} />);
    expect(screen.getByRole('textbox', { name: 'Notes' }).tagName).toBe('TEXTAREA');
  });
});

describe('NumberField', () => {
  it('parses the typed number on blur and reports null when emptied', async () => {
    const onChange = vi.fn();
    function Harness() {
      const [value, setValue] = useState<number | null>(5);
      return (
        <NumberField
          name="amount"
          label="Amount"
          value={value}
          onChange={(v) => {
            onChange(v);
            setValue(v);
          }}
        />
      );
    }
    renderUi(<Harness />);
    const input = screen.getByRole('textbox', { name: 'Amount' });
    await userEvent.clear(input);
    await userEvent.tab();
    expect(onChange).toHaveBeenLastCalledWith(null);
    await userEvent.type(input, '1234');
    await userEvent.tab();
    expect(onChange).toHaveBeenLastCalledWith(1234);
  });

  it('with an error is invalid and shows it', () => {
    renderUi(<NumberField name="amount" label="Amount" value={null} onChange={vi.fn()} error="Enter an amount." />);
    expect(screen.getByRole('textbox', { name: 'Amount' })).toBeInvalid();
    expect(screen.getByText('Enter an amount.')).toBeVisible();
  });
});

describe('Select', () => {
  const options = [
    { value: 'current', label: 'Current' },
    { value: 'savings', label: 'Savings' },
  ];

  it('offers a placeholder while nothing is chosen and reports the choice', async () => {
    const onChange = vi.fn();
    renderUi(
      <Select name="kind" label="Type" placeholder="Choose" options={options} value={null} onChange={onChange} />,
    );
    const select = screen.getByRole('combobox', { name: 'Type' });
    expect(select).toHaveDisplayValue('Choose');
    await userEvent.selectOptions(select, 'Savings');
    expect(onChange).toHaveBeenCalledWith('savings');
  });
});

describe('Checkbox and Switch', () => {
  it('a checkbox reports its new state', async () => {
    const onChange = vi.fn();
    renderUi(<Checkbox name="terms" label="I accept" isSelected={false} onChange={onChange} />);
    await userEvent.click(screen.getByRole('checkbox', { name: 'I accept' }));
    expect(onChange).toHaveBeenCalledWith(true);
  });

  it('an indeterminate checkbox is mixed', () => {
    renderUi(<Checkbox name="all" label="All" isSelected={false} isIndeterminate onChange={vi.fn()} />);
    expect(screen.getByRole('checkbox', { name: 'All' })).toBePartiallyChecked();
  });

  it('a switch has the switch role', async () => {
    const onChange = vi.fn();
    renderUi(<Switch name="mail" label="Email" isSelected onChange={onChange} />);
    const toggle = screen.getByRole('switch', { name: 'Email' });
    expect(toggle).toBeChecked();
    await userEvent.click(toggle);
    expect(onChange).toHaveBeenCalledWith(false);
  });
});

describe('RadioGroup', () => {
  it('is a labelled radio group of native radios that reports the choice', async () => {
    const onChange = vi.fn();
    renderUi(
      <RadioGroup
        name="type"
        label="Statement"
        options={[
          { value: 'paper', label: 'Paper' },
          { value: 'digital', label: 'Digital' },
        ]}
        value="paper"
        onChange={onChange}
        error="Choose one."
      />,
    );
    const group = screen.getByRole('radiogroup', { name: 'Statement' });
    expect(group).toHaveAttribute('aria-invalid', 'true');
    expect(within(group).getByRole('radio', { name: 'Paper' })).toBeChecked();
    await userEvent.click(within(group).getByRole('radio', { name: 'Digital' }));
    expect(onChange).toHaveBeenCalledWith('digital');
  });
});

describe('DateField', () => {
  it('shows an ISO date as locale segments and reports edits as ISO', async () => {
    const onChange = vi.fn();
    renderUi(<DateField name="from" label="Start date" value="2026-12-10" onChange={onChange} />);
    const group = screen.getByRole('group', { name: 'Start date' });
    const year = within(group).getByRole('spinbutton', { name: /year/i });
    expect(year).toHaveAttribute('aria-valuenow', '2026');
    await userEvent.click(year);
    await userEvent.keyboard('{ArrowUp}');
    expect(onChange).toHaveBeenCalledWith('2027-12-10');
  });

  it('offers a calendar button', () => {
    renderUi(<DateField name="from" label="Start date" value={null} onChange={vi.fn()} />);
    expect(screen.getByRole('button', { name: /Pick a date/i })).toBeInTheDocument();
  });
});

describe('Combobox', () => {
  const items = [
    { id: 'c1', label: 'Ada Lovelace' },
    { id: 'c2', label: 'Grace Hopper' },
  ];

  it('opens suggestions and reports the chosen id', async () => {
    const onSelectionChange = vi.fn();
    renderUi(
      <Combobox
        name="customer"
        label="Customer"
        items={items}
        selectedId={null}
        onSelectionChange={onSelectionChange}
        emptyText="None"
      />,
    );
    await userEvent.click(screen.getByRole('combobox', { name: 'Customer' }));
    await userEvent.click(await screen.findByRole('option', { name: 'Grace Hopper' }));
    expect(onSelectionChange).toHaveBeenCalledWith('c2');
  });

  it('shows the empty text when nothing matches', async () => {
    renderUi(
      <Combobox
        name="customer"
        label="Customer"
        items={[]}
        selectedId={null}
        onSelectionChange={vi.fn()}
        emptyText="No customers found."
      />,
    );
    await userEvent.click(screen.getByRole('combobox', { name: 'Customer' }));
    expect(await screen.findByText('No customers found.')).toBeInTheDocument();
  });
});

describe('Field', () => {
  it('wires label, description and error onto a custom control', () => {
    renderUi(
      <Field name="colour" label="Colour" description="Card colour." error="Pick one." isRequired>
        {(control) => <input type="text" {...control} />}
      </Field>,
    );
    const input = screen.getByRole('textbox', { name: /Colour/ });
    expect(input).toBeInvalid();
    expect(input).toBeRequired();
    expect(input).toHaveAccessibleDescription('Card colour. Pick one.');
  });
});
