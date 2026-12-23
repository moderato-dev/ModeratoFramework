import { Button, ErrorSummary, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

function OpenAccount({ onSubmit }: { onSubmit: () => void }) {
  const [errors, setErrors] = useState<{ name: string; message: string }[]>([]);
  return (
    <Form
      aria-label="Open account"
      onSubmit={() => {
        onSubmit();
        setErrors([{ name: 'name', message: 'Enter an account name.' }]);
      }}
      summary={<ErrorSummary title="There is a problem" errors={errors} />}
    >
      <TextField
        name="name"
        label="Account name"
        value=""
        onChange={vi.fn()}
        isRequired
        error={errors[0]?.message}
      />
      <Button type="submit">Open</Button>
    </Form>
  );
}

describe('ErrorSummary', () => {
  it('after a failed submit is announced, takes focus and lists each error', async () => {
    renderUi(<OpenAccount onSubmit={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    const summary = screen.getByRole('alert', { name: 'There is a problem' });
    expect(summary).toHaveFocus();
    expect(screen.getByRole('link', { name: 'Enter an account name.' })).toBeInTheDocument();
  });

  it('links each error to its field', async () => {
    renderUi(<OpenAccount onSubmit={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    await userEvent.click(screen.getByRole('link', { name: 'Enter an account name.' }));
    expect(screen.getByRole('textbox', { name: 'Account name' })).toHaveFocus();
  });

  it('without errors renders nothing', () => {
    const { container } = renderUi(<ErrorSummary title="There is a problem" errors={[]} />);
    expect(container).toBeEmptyDOMElement();
  });
});
