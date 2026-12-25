import { Markdown } from '../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';

const meta = { title: 'Markdown/Markdown' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const article = `# Refund an order

A buyer gets the money back **within five days**. Until then the order is *awaiting refund*; see [the orders](/orders) or [the rules](https://example.com/rules).

## Steps

1. Open the order.
2. Choose \`Refund\`:
   - the whole order, or
   - some of its seats.
3. Confirm.

> A refund cannot be undone.

---

### Afterwards

The buyer gets an email.
`;

export const Article: Story = {
  render: () => <Markdown text={article} />,
};

const gfm = `| Zone | Seats | Price |
|:-----|:-----:|------:|
| Parterre | 240 | €45.00 |
| Balcony | 120 | €30.00 |

- [x] Doors checked
- [ ] Lights checked

The price was ~~€50.00~~ €45.00[^1], see www.example.com.

[^1]: Students pay less.
`;

export const TablesTasksAndStrikethrough: Story = {
  render: () => <Markdown text={gfm} />,
};

const code = `\`\`\`csharp
// Refunds the whole order.
public async Task<Result> Refund(OrderId id, int cents = 100)
{
    var order = await orders.Get(id);
    return order.Refund(cents, "asked by the buyer");
}
\`\`\`

\`\`\`unknown
A language without colours stays plain.
\`\`\`

    An indented block too.
`;

export const Code: Story = {
  render: () => <Markdown text={code} testId="code" />,
  play: async ({ canvasElement }) => {
    const source = await within(canvasElement).findByRole('group', { name: 'csharp' });
    await waitFor(() => expect(source.querySelector('span')).not.toBeNull(), { timeout: 10_000 });
  },
};

const diagram = `An order is paid before it is shipped:

\`\`\`mermaid
flowchart LR
  accTitle: From order to delivery
  A[Order] --> B{Paid?}
  B -->|yes| C[Ship]
  B -->|no| D[Remind]
\`\`\`
`;

export const Diagram: Story = {
  render: () => <Markdown text={diagram} />,
  play: async ({ canvasElement }) => {
    await within(canvasElement).findByRole(
      'img',
      { name: 'From order to delivery' },
      { timeout: 10_000 },
    );
  },
};

const unsafe = `<script>document.body.dataset.attacked = 'script'</script>
<img src="x" onerror="document.body.dataset.attacked = 'image'">

[Click me](javascript:document.body.dataset.attacked='link') and [me](JaVaScRiPt:alert(1)), [me](data:text/html,x)

![An image](javascript:alert(1))

\`\`\`mermaid
%%{init: {"securityLevel": "loose"}}%%
flowchart LR
  A["<img src=x onerror=document.body.dataset.attacked='diagram'>"] --> B[Stop]
  click B href "javascript:alert(1)"
\`\`\`
`;

export const UnsafeText: Story = {
  render: () => <Markdown text={unsafe} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await canvas.findByRole('img', { name: /Stop/ }, { timeout: 10_000 });
    await userEvent.click(canvas.getByText(/Click me/));
    await expect(document.body.dataset.attacked).toBeUndefined();
    await expect(canvasElement.querySelector('script, img, a')).toBeNull();
  },
};
