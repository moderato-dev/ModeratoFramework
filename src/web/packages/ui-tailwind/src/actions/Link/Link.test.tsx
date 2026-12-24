import { Link } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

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
