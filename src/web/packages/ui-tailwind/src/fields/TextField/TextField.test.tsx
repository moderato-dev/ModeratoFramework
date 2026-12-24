import { TextField } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('TextField', () => {
  it('labels its input and reports each keystroke', async () => {
    const onChange = vi.fn();
    renderUi(<TextField name="name" label="Account name" value="" onChange={onChange} />);
    await userEvent.type(screen.getByLabelText('Account name'), 'D');
    expect(onChange).toHaveBeenCalledWith('D');
  });

  it('keeps native constraints for assistive technology and hides the visual marker', () => {
    renderUi(
      <TextField
        name="name"
        label="Account name"
        value=""
        onChange={vi.fn()}
        isRequired
        maxLength={50}
      />,
    );
    const input = screen.getByRole('textbox', { name: 'Account name' });
    expect(input).toBeRequired();
    expect(input).toHaveAttribute('maxlength', '50');
  });

  it('with an error is invalid and described by the error and the description', () => {
    renderUi(
      <TextField
        name="name"
        label="Account name"
        description="Shown on statements."
        value=""
        onChange={vi.fn()}
        error="Enter an account name."
      />,
    );
    const input = screen.getByRole('textbox', { name: 'Account name' });
    expect(input).toBeInvalid();
    expect(input).toHaveAccessibleDescription('Shown on statements. Enter an account name.');
  });

  it('with rows is a textarea', () => {
    renderUi(<TextField name="notes" label="Notes" rows={3} value="" onChange={vi.fn()} />);
    expect(screen.getByRole('textbox', { name: 'Notes' }).tagName).toBe('TEXTAREA');
  });
});
