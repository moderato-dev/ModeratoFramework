import { Button } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Button', () => {
  it('is a native button that does not submit unless asked', async () => {
    const onPress = vi.fn();
    renderUi(<Button onPress={onPress}>Save</Button>);
    const button = screen.getByRole('button', { name: 'Save' });
    expect(button).toHaveAttribute('type', 'button');
    await userEvent.click(button);
    expect(onPress).toHaveBeenCalledOnce();
  });

  it('while pending stays focusable, announces busy and ignores presses', async () => {
    const onPress = vi.fn();
    renderUi(
      <Button onPress={onPress} isPending>
        Save
      </Button>,
    );
    const button = screen.getByRole('button', { name: /Save/ });
    expect(button).toHaveAttribute('aria-busy', 'true');
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).toBeEnabled();
    expect(button).toHaveTextContent('Working…');
    await userEvent.click(button);
    expect(onPress).not.toHaveBeenCalled();
  });

  it('when disabled cannot be pressed', async () => {
    const onPress = vi.fn();
    renderUi(
      <Button onPress={onPress} isDisabled>
        Save
      </Button>,
    );
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(onPress).not.toHaveBeenCalled();
  });
});
