import { Field } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Field', () => {
  it('wires label, description and error onto a custom control', () => {
    renderUi(
      <Field name="colour" label="Colour" description="Card colour." error="Pick one." isRequired>
        {(control) => <input type="text" {...control} />}
      </Field>,
    );
    const input = screen.getByRole('textbox', { name: /Colour/ });
    expect(input).toBeInvalid();
    expect(input).toBeRequired();
    expect(input).toHaveAccessibleDescription('Card colour. Pick one.');
  });
});
