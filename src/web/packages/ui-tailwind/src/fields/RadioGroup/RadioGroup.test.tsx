import { RadioGroup } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('RadioGroup', () => {
  it('is a labelled radio group of native radios that reports the choice', async () => {
    const onChange = vi.fn();
    renderUi(
      <RadioGroup
        name="type"
        label="Statement"
        options={[
          { value: 'paper', label: 'Paper' },
          { value: 'digital', label: 'Digital' },
        ]}
        value="paper"
        onChange={onChange}
        error="Choose one."
      />,
    );
    const group = screen.getByRole('radiogroup', { name: 'Statement' });
    expect(group).toHaveAttribute('aria-invalid', 'true');
    expect(within(group).getByRole('radio', { name: 'Paper' })).toBeChecked();
    await userEvent.click(within(group).getByRole('radio', { name: 'Digital' }));
    expect(onChange).toHaveBeenCalledWith('digital');
  });
});
