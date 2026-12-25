import { HtmlPreview } from '../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Markdown/HtmlPreview' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const html = `<!doctype html><html lang="en"><head><title>Order 42</title></head>
<body style="font-family: sans-serif; background: #f4f4f5; padding: 24px">
<div style="background: #ffffff; color: #18181b; padding: 24px"><h1>Order 42</h1><p>Thank you for your order.</p></div>
</body></html>`;

export const Mail: Story = {
  render: () => <HtmlPreview title="Preview of the mail" html={html} />,
};
