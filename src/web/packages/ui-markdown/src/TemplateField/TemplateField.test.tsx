import { TemplateField } from '@moderato-dev/ui-markdown-contracts/components';
import type { TemplateFieldProps } from '@moderato-dev/ui-markdown-contracts';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../testing/render.js';

const fields = [
  { name: 'order.number', description: 'string' },
  { name: 'order.total' },
  { name: 'lines', text: '{% for line in lines %}\n{% endfor %}' },
];

function Field({ initial = '', ...rest }: { initial?: string } & Partial<TemplateFieldProps>) {
  const [value, setValue] = useState(initial);
  return (
    <TemplateField
      name="body"
      label="Text"
      value={value}
      onChange={setValue}
      fields={fields}
      rows={4}
      {...rest}
    />
  );
}

const box = () => screen.getByRole('textbox', { name: /Text/ });
const options = () => screen.queryAllByRole('option').map((option) => option.textContent);

describe('A template field', () => {
  it('offers the fields that match while the user types one', async () => {
    renderUi(<Field />);
    await userEvent.type(box(), 'Order {{{{ord');

    expect(options()).toEqual(['order.numberstring', 'order.total']);
    expect(box()).toHaveAttribute('aria-activedescendant', screen.getAllByRole('option')[0]?.id);
    expect(screen.getByRole('status')).toHaveTextContent('2 fields');
  });

  it('inserts the chosen field at the cursor and goes on after it', async () => {
    renderUi(<Field />);
    await userEvent.type(box(), 'Order {{{{ord{ArrowDown}{Enter}!');

    expect(box()).toHaveValue('Order {{ order.total }}!');
    expect(options()).toEqual([]);
  });

  it('replaces a field that is already there', async () => {
    renderUi(<Field initial="{{ order }} now" />);
    await userEvent.type(box(), '.t', { initialSelectionStart: 8, initialSelectionEnd: 8 });
    await userEvent.click(screen.getByRole('option', { name: 'order.total' }));

    expect(box()).toHaveValue('{{ order.total }} now');
  });

  it('inserts the loop of a list, but only its name inside a tag', async () => {
    renderUi(<Field />);
    await userEvent.type(box(), '{{{{lin{Enter}');
    expect(box()).toHaveValue('{% for line in lines %}\n{% endfor %}');

    await userEvent.clear(box());
    await userEvent.type(box(), '{{% if lin{Enter} %}');
    expect(box()).toHaveValue('{% if lines %}');
  });

  it('opens the list from its button and closes it with Escape', async () => {
    renderUi(<Field initial="Order " />);
    await userEvent.click(screen.getByRole('button', { name: 'Insert a field' }));
    expect(options()).toHaveLength(3);
    expect(box()).toHaveFocus();

    await userEvent.keyboard('{Escape}');
    expect(options()).toEqual([]);
    expect(box()).toHaveValue('Order {{ ');
  });

  it('puts a block on lines of its own at the cursor', async () => {
    renderUi(<Field initial="One Two" blocks={[{ label: 'Add a box', text: '::: box\n:::' }]} />);
    await userEvent.type(box(), ' ', { initialSelectionStart: 3, initialSelectionEnd: 3 });
    await userEvent.click(screen.getByRole('button', { name: 'Add a box' }));

    expect(box()).toHaveValue('One\n\n::: box\n:::\n\nTwo');
  });

  it('is one line without rows, and keeps Enter and Tab as usual without the list', async () => {
    renderUi(
      <>
        <Field initial="a" />
        <TemplateField name="s" label="Subject" value="" onChange={() => undefined} fields={[]} />
      </>,
    );
    await userEvent.type(box(), '{Enter}b');
    expect(box()).toHaveValue('a\nb');
    await userEvent.tab();
    expect(box()).not.toHaveFocus();
    expect(screen.getByRole('textbox', { name: 'Subject' }).tagName).toBe('INPUT');
  });

  it('links help and error, and offers nothing when it is read-only', () => {
    renderUi(<Field description="Help" error="Wrong" isReadOnly />);

    expect(box()).toHaveAccessibleDescription('Help Wrong');
    expect(box()).toHaveAttribute('aria-invalid', 'true');
    expect(screen.queryByRole('button')).toBeNull();
  });
});
