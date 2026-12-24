import { Markdown } from '@moderato-dev/ui-markdown-contracts/components';
import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../testing/render.js';

describe('Markdown', () => {
  it('fits its headings under those of the page, down to level 6', () => {
    renderUi(<Markdown text={'# One\n\n## Two\n\n##### Five'} topHeadingLevel={3} />);
    expect(screen.getByRole('heading', { level: 3 })).toHaveTextContent('One');
    expect(screen.getByRole('heading', { level: 4 })).toHaveTextContent('Two');
    expect(screen.getByRole('heading', { level: 6 })).toHaveTextContent('Five');
  });

  it('starts at level 2 by default: level 1 is the page title', () => {
    renderUi(<Markdown text="# One" />);
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent('One');
  });

  describe('tables', () => {
    it('scroll in a box that the keyboard reaches, named by the column headers', () => {
      renderUi(<Markdown text={'| Zone | Price |\n|-|-:|\n| Balcony | €30 |'} />);
      const box = screen.getByRole('group', { name: 'Zone, Price' });
      expect(box).toHaveAttribute('tabindex', '0');
      expect(within(box).getByRole('cell', { name: '€30' })).toHaveStyle({ textAlign: 'right' });
    });
  });

  it('shows a task list as checkboxes named by their task, which cannot be changed', () => {
    renderUi(<Markdown text={'- [x] Doors\n- [ ] Lights'} />);
    expect(screen.getByRole('checkbox', { name: 'Doors' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'Lights' })).not.toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'Lights' })).toBeDisabled();
  });

  it('strikes text through', () => {
    renderUi(<Markdown text="~~old~~" />);
    expect(screen.getByText('old').tagName).toBe('DEL');
  });

  it('links a footnote to its number and back, also with two texts on one page', () => {
    const text = 'Price[^1]\n\n[^1]: Students pay less.';
    const { container } = renderUi(
      <>
        <Markdown text={text} />
        <Markdown text={text} />
      </>,
    );
    const links = [...container.querySelectorAll('a')];
    expect(links).toHaveLength(4);
    const targets = links.map((link) => decodeURIComponent(link.hash.slice(1)));
    expect(new Set(targets).size).toBe(4);
    for (const target of targets) {
      expect(document.getElementById(target)).toBeInTheDocument();
    }
    expect(screen.getAllByRole('link', { name: '↩ 1' })).toHaveLength(2);
    expect(screen.queryByText('Footnotes')).not.toBeInTheDocument();
  });

  describe('links', () => {
    it('to a path of the app navigate inside the app', async () => {
      const { navigate } = renderUi(<Markdown text="[Orders](/orders/42)" />);
      await userEvent.click(screen.getByRole('link', { name: 'Orders' }));
      expect(navigate).toHaveBeenCalledWith('/orders/42');
    });

    it.each(['https://example.com', '//example.com', '#top'])(
      '%s is left to the browser',
      async (to) => {
        const { navigate } = renderUi(<Markdown text={`[There](<${to}>)`} />);
        await userEvent.click(screen.getByRole('link', { name: 'There' }));
        expect(navigate).not.toHaveBeenCalled();
      },
    );

    it.each([
      'javascript:alert(1)',
      'JaVaScRiPt:alert(1)',
      '&#1;javascript:alert(1)',
      'java&#10;script:alert(1)',
      'vbscript:x',
      'data:text/html,x',
    ])('%s is plain text', (to) => {
      renderUi(<Markdown text={`[There](<${to}>)`} />);
      expect(screen.queryByRole('link')).not.toBeInTheDocument();
      expect(screen.getByText(/There/)).toBeInTheDocument();
    });
  });

  it('shows HTML as text', () => {
    const html = '<script>alert(1)</script>';
    const { container } = renderUi(<Markdown text={`${html}\n\nand <b onclick="x()">bold</b>`} />);
    expect(container.querySelector('script, b')).toBeNull();
    expect(container).toHaveTextContent(html);
  });

  it('shows the text of an image without a safe address', () => {
    const { container } = renderUi(<Markdown text="![A seat plan](javascript:alert(1))" />);
    expect(container.querySelector('img')).toBeNull();
    expect(container).toHaveTextContent('A seat plan');
  });

  describe('code', () => {
    it('gets its colours after the first draw and keeps its text', async () => {
      const code = 'public class Order\n{\n    // "x"\n}';
      renderUi(<Markdown text={`\`\`\`C#\n${code}\n\`\`\``} />);
      const box = screen.getByRole('group', { name: 'C#' });
      expect(box.textContent).toBe(code);
      await waitFor(
        () => {
          expect(within(box).getByText('public').className).toContain('token--keyword');
        },
        { timeout: 10_000 },
      );
      expect(box.textContent).toBe(code);
    });

    it.each(['unknown', 'constructor'])('in the language "%s" stays plain', async (language) => {
      renderUi(<Markdown text={`\`\`\`${language}\nlet x\n\`\`\``} />);
      await new Promise((resolve) => setTimeout(resolve, 50));
      const box = screen.getByRole('group', { name: language });
      expect(box.querySelector('span')).toBeNull();
    });
  });
});
