import { Link, Popover } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Popover', () => {
  it('uses the native popover API, without JavaScript positioning', () => {
    renderUi(<Popover trigger="Help">Explanation</Popover>);
    const trigger = screen.getByRole('button', { name: 'Help' });
    const target = trigger.getAttribute('popovertarget');
    expect(target).toBeTruthy();
    expect(document.getElementById(target ?? '')).toHaveAttribute('popover', 'auto');
  });

  it('closes when a link inside is followed', async () => {
    renderUi(
      <Popover trigger="Help">
        <Link to="/help" testId="inside">
          All help
        </Link>
      </Popover>,
    );
    const link = screen.getByTestId('inside');
    // jsdom has no popover API.
    const hidePopover = vi.fn();
    Object.assign(link.closest('[popover]') as HTMLElement, { hidePopover });

    await userEvent.click(link);

    expect(hidePopover).toHaveBeenCalledOnce();
  });
});
