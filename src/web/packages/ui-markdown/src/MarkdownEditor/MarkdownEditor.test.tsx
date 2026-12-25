import { ErrorSummary, Form } from '@moderato-dev/ui-contracts/components';
import { MarkdownEditor } from '@moderato-dev/ui-markdown-contracts/components';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { UiProvider } from '@moderato-dev/ui-contracts';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';

const noop = () => undefined;
const editor = () => screen.findByRole('textbox', { name: 'Description' });

function Field({
  initial,
  onChange,
  ...rest
}: {
  initial: string;
  onChange: (value: string) => void;
  error?: string;
  isReadOnly?: boolean;
}) {
  const [value, setValue] = useState(initial);
  return (
    <UiProvider navigate={noop}>
      <button
        type="button"
        onClick={() => {
          setValue('# From outside');
        }}
      >
        replace
      </button>
      <MarkdownEditor
        name="description"
        label="Description"
        description="Shown on the page"
        value={value}
        onChange={(next) => {
          setValue(next);
          onChange(next);
        }}
        {...rest}
      />
      <button type="button">after</button>
    </UiProvider>
  );
}

describe('MarkdownEditor', () => {
  it('is a text box named by its label, with help and error linked', async () => {
    render(<Field initial="" onChange={noop} error="Write something" />);
    const box = await editor();
    expect(box).toHaveAttribute('aria-multiline', 'true');
    expect(box).toHaveAttribute('aria-invalid', 'true');
    expect(box).toHaveAccessibleDescription('Shown on the page Write something');
  });

  // The texts of the trial that matter: opening and leaving never rewrites them.
  it.each([
    ['a line break inside a paragraph', 'One  \nTwo', 'Two'],
    ['checkboxes mixed with plain items', '- [x] Done\n- Plain\n- [ ] Open', 'Plain'],
    ['a generic type and a bare angle bracket', 'Use List<string> and a <tag', 'List<string>'],
    ['an HTML comment', '<!-- note -->\n\nVisible', 'Visible'],
    ['a footnote', 'Text[^1]\n\n[^1]: Note.', 'Text'],
    ['a link with a separate address', 'See [docs][d]\n\n[d]: https://example.com', 'docs'],
    ['a table', '| A | B |\n|-|-|\n| 1 | 2 |', 'A'],
    ['front matter', '---\ntitle: Refunds\n---\n\nBody', 'Body'],
    ['asterisks', '2 * 3 * 4', '2 * 3 * 4'],
    ['a code block', '```csharp\nvar a = 1;\n```', 'var a = 1;'],
    ['a quote with a list', '> Quote\n>\n> - one\n> - two', 'two'],
    ['plain script-like HTML', '<script>alert(1)</script>', 'alert(1)'],
  ])('keeps %s the same after opening and leaving', async (_, text, shown) => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial={text} onChange={onChange} />);
    const box = await editor();
    await waitFor(() => {
      expect(box).toHaveTextContent(shown);
    });
    await user.click(box);
    await user.tab();
    expect(onChange).not.toHaveBeenCalled();
  });

  it('gives the whole Markdown text after the user typed', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial="" onChange={onChange} />);
    await user.click(await editor());
    await user.keyboard('Hello **bold**');
    await waitFor(() => {
      expect(onChange).toHaveBeenLastCalledWith(expect.stringContaining('Hello'));
    });
  });

  it('starts a bulleted list from the toolbar', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial="" onChange={onChange} />);
    await user.click(await editor());
    await user.click(screen.getByRole('button', { name: 'Bulleted list' }));
    await user.keyboard('one');
    await waitFor(() => {
      expect(onChange).toHaveBeenLastCalledWith(expect.stringMatching(/^[-*] one/));
    });
  });

  it('keeps front matter when the text is edited', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial={'---\ntitle: Refunds\n---\n\nBody'} onChange={onChange} />);
    const box = await editor();
    await waitFor(() => {
      expect(box).toHaveTextContent('Body');
    });
    await user.click(screen.getByRole('button', { name: 'Quote' }));
    await user.keyboard('x');
    await waitFor(() => {
      expect(onChange).toHaveBeenCalled();
    });
    expect(onChange.mock.lastCall?.[0]).toMatch(/^---\ntitle: Refunds\n---\n/);
  });

  it('leaves with Tab, also from inside a list', async () => {
    const user = userEvent.setup();
    render(<Field initial={'- one\n- two'} onChange={noop} />);
    const box = await editor();
    await waitFor(() => {
      expect(box).toHaveTextContent('two');
    });
    await user.click(screen.getByText('two'));
    await user.tab();
    expect(box).not.toContainElement(document.activeElement as HTMLElement);
    expect(box).not.toHaveFocus();
  });

  it('ticks a task with the keyboard, on a checkbox named by its task', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial={'- [ ] Doors\n- [ ] Lights'} onChange={onChange} />);
    const doors = await screen.findByRole('checkbox', { name: 'Doors' });
    doors.focus();
    await user.keyboard(' ');
    await waitFor(() => {
      expect(onChange).toHaveBeenLastCalledWith(expect.stringMatching(/\[x\] Doors/));
    });
  });

  it('replaces its content when the value changes from outside, without calling onChange', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    render(<Field initial="Old" onChange={onChange} />);
    const box = await editor();
    await user.click(screen.getByRole('button', { name: 'replace' }));
    await waitFor(() => {
      expect(box).toHaveTextContent('From outside');
    });
    await new Promise((resolve) => setTimeout(resolve, 400));
    expect(onChange).not.toHaveBeenCalled();
  });

  it('shows a value that changed while the editor was still being made', async () => {
    const { rerender } = render(
      <UiProvider navigate={noop}>
        <MarkdownEditor name="description" label="Description" value="Old" onChange={noop} />
      </UiProvider>,
    );
    rerender(
      <UiProvider navigate={noop}>
        <MarkdownEditor name="description" label="Description" value="Newer" onChange={noop} />
      </UiProvider>,
    );
    await waitFor(() => {
      expect(screen.getByRole('textbox', { name: 'Description' })).toHaveTextContent('Newer');
    });
  });

  it('has the whole text in onChange before onBlur, also when the user leaves at once', async () => {
    const calls: string[] = [];
    const user = userEvent.setup();
    render(
      <UiProvider navigate={noop}>
        <MarkdownEditor
          name="description"
          label="Description"
          value=""
          onChange={(next) => calls.push(`change:${next.trim()}`)}
          onBlur={() => calls.push('blur')}
        />
      </UiProvider>,
    );
    await user.click(await editor());
    await user.keyboard('Quick');
    await user.tab();
    expect(calls.at(-1)).toBe('blur');
    expect(calls.at(-2)).toBe('change:Quick');
  });

  it('reports typed text in onChange when it unmounts at once, without a blur', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    const { unmount } = render(
      <UiProvider navigate={noop}>
        <MarkdownEditor name="description" label="Description" value="" onChange={onChange} />
      </UiProvider>,
    );
    await user.click(await editor());
    await user.keyboard('Unsaved');
    unmount();
    expect(onChange).toHaveBeenLastCalledWith(expect.stringContaining('Unsaved'));
  });

  it('is the target of its link in the error summary', async () => {
    Element.prototype.scrollIntoView = noop;
    const user = userEvent.setup();
    render(
      <UiProvider navigate={noop}>
        <Form onSubmit={noop} aria-label="Edit">
          <ErrorSummary
            title="Fix"
            errors={[{ name: 'description', message: 'Write something' }]}
          />
          <MarkdownEditor name="description" label="Description" value="" onChange={noop} />
        </Form>
      </UiProvider>,
    );
    const box = await editor();
    await user.click(screen.getByRole('link', { name: 'Write something' }));
    expect(box).toHaveFocus();
  });

  it('adds only a link that cannot run a script', async () => {
    const onChange = vi.fn();
    const user = userEvent.setup();
    const prompt = vi.spyOn(window, 'prompt');
    render(<Field initial="Read the docs" onChange={onChange} />);
    const box = await editor();
    await waitFor(() => {
      expect(box).toHaveTextContent('docs');
    });
    await user.click(screen.getByText('Read the docs'));
    // jsdom has no layout, so a click puts no selection in the text: select it as the browser would.
    document.getSelection()?.selectAllChildren(screen.getByText('Read the docs'));
    prompt.mockReturnValueOnce('javascript:alert(1)');
    await user.click(screen.getByRole('button', { name: 'Link' }));
    expect(onChange).not.toHaveBeenCalled();
    prompt.mockReturnValueOnce('https://example.com');
    await user.click(screen.getByRole('button', { name: 'Link' }));
    await waitFor(() => {
      expect(onChange).toHaveBeenLastCalledWith(expect.stringContaining('(https://example.com)'));
    });
  });

  it('shows no toolbar and cannot be changed when read-only', async () => {
    render(<Field initial="Fixed" onChange={noop} isReadOnly />);
    const box = await editor();
    expect(box).toHaveAttribute('aria-readonly', 'true');
    expect(screen.queryByRole('group', { name: 'Formatting' })).not.toBeInTheDocument();
  });
});
