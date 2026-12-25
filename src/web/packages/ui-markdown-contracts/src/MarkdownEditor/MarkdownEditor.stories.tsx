import { MarkdownEditor } from '../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, within } from 'storybook/test';

const meta = { title: 'Markdown/MarkdownEditor' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const isReady: NonNullable<Story['play']> = async ({ canvasElement }) => {
  await expect(
    await within(canvasElement).findByRole(
      'textbox',
      { name: /Refund rules/ },
      { timeout: 10_000 },
    ),
  ).toBeVisible();
};

function Editor(props: {
  initial: string;
  error?: string;
  isReadOnly?: boolean;
  placeholder?: string;
}) {
  const [value, setValue] = useState(props.initial);
  return (
    <MarkdownEditor
      name="rules"
      label="Refund rules"
      description="Shown to the buyer on the order page."
      value={value}
      onChange={setValue}
      {...(props.error ? { error: props.error } : {})}
      {...(props.isReadOnly ? { isReadOnly: true } : {})}
      {...(props.placeholder ? { placeholder: props.placeholder } : {})}
    />
  );
}

const rules = `## Refunds

A buyer gets the money back **within five days**. See [the rules](https://example.com/rules).

- [x] Order found
- [ ] Seats released

| Zone | Price |
|-|-:|
| Balcony | €30 |
`;

export const WithText: Story = { render: () => <Editor initial={rules} />, play: isReady };

export const Empty: Story = {
  render: () => <Editor initial="" placeholder="Explain when a buyer gets a refund" />,
  play: isReady,
};

export const WithError: Story = {
  render: () => <Editor initial="" error="Write the rules before you publish." />,
  play: isReady,
};

export const ReadOnly: Story = {
  render: () => <Editor initial={rules} isReadOnly />,
  play: isReady,
};
