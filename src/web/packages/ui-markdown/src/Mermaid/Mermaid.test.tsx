import { Markdown, Mermaid } from '@moderato-dev/ui-markdown-contracts/components';
import { act, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { renderUi } from '../testing/render.js';

const flow = 'flowchart LR\n  A[Order] --> B[Ship]';
const inMarkdown = (diagram: string) => `\`\`\`mermaid\n${diagram}\n\`\`\``;
const drawn = (name: string | RegExp) => screen.findByRole('img', { name }, { timeout: 10_000 });

afterEach(() => {
  delete document.documentElement.dataset.colorScheme;
});

describe('Mermaid', () => {
  it('shows the source first, then the drawing as an image with its label', async () => {
    renderUi(<Mermaid diagram={flow} label="Delivery" testId="delivery" />);
    expect(screen.getByTestId('delivery')).toHaveTextContent('flowchart LR');
    expect((await drawn('Delivery')).querySelector('svg')).toBeInTheDocument();
    expect(screen.getByTestId('delivery')).not.toHaveTextContent('flowchart LR');
  });

  it('keeps showing the source when it is no valid diagram', async () => {
    renderUi(
      <>
        <Mermaid diagram={'flowchart LR\n A[Order'} label="Broken" testId="broken" />
        <Mermaid diagram={flow} label="Delivery" />
      </>,
    );
    await drawn('Delivery');
    expect(screen.getByTestId('broken')).toHaveTextContent('A[Order');
    expect(screen.queryByRole('img', { name: 'Broken' })).not.toBeInTheDocument();
  });

  it('in Markdown is named by its title, else by its words', async () => {
    renderUi(
      <>
        <Markdown text={inMarkdown(`${flow}\n  accTitle: From order to delivery`)} />
        <Markdown text={inMarkdown(flow)} />
      </>,
    );
    await drawn('From order to delivery');
    await drawn(/Order.*Ship/);
  });

  it.each(['javascript:alert(1)', 'https://example.com', '/orders'])(
    'has no link to %s and no way for the source to allow it',
    async (to) => {
      const source = `%%{init: {"securityLevel": "loose", "linkSchemes": ["https", "javascript"]}}%%\n${flow}\n  click A href "${to}"`;
      renderUi(<Mermaid diagram={source} label="Delivery" />);
      expect((await drawn('Delivery')).querySelector('a')).toBeNull();
    },
  );

  it('shows HTML in a label as text', async () => {
    const source = 'flowchart LR\n  A["<img src=x onerror=alert(1)>"] --> B';
    renderUi(<Mermaid diagram={source} label="Delivery" />);
    expect((await drawn('Delivery')).querySelector('img, script, foreignObject')).toBeNull();
  });

  it('is drawn again in the other colours when the user changes the colour scheme', async () => {
    renderUi(<Mermaid diagram={flow} label="Delivery" />);
    const light = (await drawn('Delivery')).innerHTML;
    await act(async () => {
      document.documentElement.dataset.colorScheme = 'dark';
      await new Promise((resolve) => setTimeout(resolve, 100));
    });
    expect((await drawn('Delivery')).innerHTML).not.toBe(light);
  });
});
