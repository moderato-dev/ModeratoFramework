import { TemplateField } from '../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, userEvent, within } from 'storybook/test';

const meta = { title: 'Markdown/TemplateField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const fields = [
  { name: 'order.number', description: 'string' },
  { name: 'order.total', description: 'decimal' },
  { name: 'app.name', description: 'string' },
];
const blocks = [
  { label: 'Add a button', text: '::: button\n[Open]({{ link }})\n:::' },
  { label: 'Add a box', text: '::: box\nText\n:::' },
];
const mail = `Thank you for order **{{ order.number }}**.

::: button
[Open the order]({{ link }})
:::
`;

function Field(props: { initial: string; error?: string; isReadOnly?: boolean; rows?: number }) {
  const [value, setValue] = useState(props.initial);
  return (
    <TemplateField
      name="body"
      label={props.rows ? 'Text' : 'Subject'}
      description="Type {{ to choose a field."
      value={value}
      onChange={setValue}
      fields={fields}
      {...(props.rows ? { rows: props.rows, blocks } : {})}
      {...(props.error ? { error: props.error } : {})}
      {...(props.isReadOnly ? { isReadOnly: true } : {})}
    />
  );
}

export const WithBlocks: Story = { render: () => <Field initial={mail} rows={8} /> };

export const OneLine: Story = { render: () => <Field initial="Order {{ order.number }}" /> };

export const ChoosingAField: Story = {
  render: () => <Field initial="" rows={4} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.type(canvas.getByRole('textbox'), 'Order {{{{ord');
    await expect(canvas.getAllByRole('option')).toHaveLength(2);
  },
};

export const WithError: Story = {
  render: () => <Field initial="{{ orde }}" rows={4} error="The field orde does not exist." />,
};

export const ReadOnly: Story = { render: () => <Field initial={mail} rows={8} isReadOnly /> };
