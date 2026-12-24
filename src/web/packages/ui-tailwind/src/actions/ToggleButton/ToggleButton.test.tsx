import { ToggleButton } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('ToggleButton', () => {
  it.each([
    { isSelected: false, next: true },
    { isSelected: true, next: false },
  ])('announces pressed=$isSelected and reports $next', async ({ isSelected, next }) => {
    const onChange = vi.fn();
    renderUi(
      <ToggleButton isSelected={isSelected} onChange={onChange}>
        A1
      </ToggleButton>,
    );
    await userEvent.click(screen.getByRole('button', { name: 'A1', pressed: isSelected }));
    expect(onChange).toHaveBeenCalledExactlyOnceWith(next);
  });

  it('does not submit the form it is in', async () => {
    const onSubmit = vi.fn();
    renderUi(
      <form onSubmit={onSubmit}>
        <ToggleButton isSelected={false} onChange={vi.fn()}>
          A1
        </ToggleButton>
      </form>,
    );
    await userEvent.click(screen.getByRole('button'));
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('cannot be pressed when disabled', async () => {
    const onChange = vi.fn();
    renderUi(
      <ToggleButton isSelected={false} onChange={onChange} isDisabled>
        A1
      </ToggleButton>,
    );
    await userEvent.click(screen.getByRole('button'));
    expect(onChange).not.toHaveBeenCalled();
  });
});
