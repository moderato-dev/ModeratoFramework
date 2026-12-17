import { Button, Link } from '@moderato-dev/ui-contracts';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from './render.js';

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

describe('Link', () => {
  it('is a real link that navigates client-side on a plain click', async () => {
    const { navigate } = renderUi(<Link to="/accounts">Accounts</Link>);
    const link = screen.getByRole('link', { name: 'Accounts' });
    expect(link).toHaveAttribute('href', '/accounts');
    await userEvent.click(link);
    expect(navigate).toHaveBeenCalledWith('/accounts');
  });

  it('leaves modified clicks (new tab) to the browser', async () => {
    const { navigate } = renderUi(<Link to="/accounts">Accounts</Link>);
    const user = userEvent.setup();
    await user.keyboard('{Control>}');
    await user.click(screen.getByRole('link', { name: 'Accounts' }));
    expect(navigate).not.toHaveBeenCalled();
  });

  it('to an external site does not use the router and drops the opener', async () => {
    const { navigate } = renderUi(
      <Link to="https://example.org" isExternal>
        Example
      </Link>,
    );
    const link = screen.getByRole('link', { name: 'Example' });
    expect(link).toHaveAttribute('rel', 'noopener noreferrer');
    link.addEventListener('click', (e) => {
      e.preventDefault();
    });
    await userEvent.click(link);
    expect(navigate).not.toHaveBeenCalled();
  });
});
