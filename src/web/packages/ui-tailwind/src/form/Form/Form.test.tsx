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

describe('Form', () => {
  it('submits without the browser blocking it on native constraints', async () => {
    const onSubmit = vi.fn();
    renderUi(<OpenAccount onSubmit={onSubmit} />);
    const form = screen.getByRole('form', { name: 'Open account' });
    expect(form).toHaveAttribute('novalidate');
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    expect(onSubmit).toHaveBeenCalledOnce();
  });
});
