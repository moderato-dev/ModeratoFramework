import { Button } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { SyntheticEvent } from 'react';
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

  it('leaves the focus in a field until the click, so an error that field shows cannot move the button away', async () => {
    const events: string[] = [];
    const user = userEvent.setup();
    renderUi(
      <>
        <input
          aria-label="Code"
          onBlur={() => {
            events.push('field left');
          }}
        />
        <Button onPress={() => events.push('pressed')}>Save</Button>
      </>,
    );
    const field = screen.getByRole('textbox', { name: 'Code' });
    const button = screen.getByRole('button', { name: 'Save' });
    await user.click(field);
    await user.pointer({ keys: '[MouseLeft>]', target: button });
    expect(field).toHaveFocus();
    await user.pointer({ keys: '[/MouseLeft]', target: button });
    expect(button).toHaveFocus();
    expect(events).toEqual(['field left', 'pressed']);
  });

  it('keeps the focus in a field where Enter submits the form', async () => {
    const onSubmit = vi.fn((event: SyntheticEvent) => {
      event.preventDefault();
    });
    const user = userEvent.setup();
    renderUi(
      <form onSubmit={onSubmit}>
        <input aria-label="Code" />
        <Button type="submit">Save</Button>
      </form>,
    );
    const field = screen.getByRole('textbox', { name: 'Code' });
    await user.type(field, 'SUMMER{Enter}');
    expect(onSubmit).toHaveBeenCalledOnce();
    expect(field).toHaveFocus();
  });
});
