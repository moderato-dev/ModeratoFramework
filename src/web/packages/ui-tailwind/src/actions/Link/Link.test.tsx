import { UiProvider } from '@moderato-dev/ui-contracts';
import { Link } from '@moderato-dev/ui-contracts/components';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Link', () => {
  it('is a real link that navigates client-side on a plain click', async () => {
    const { navigate } = renderUi(<Link to="/accounts">Accounts</Link>);
    const link = screen.getByRole('link', { name: 'Accounts' });
    expect(link).toHaveAttribute('href', '/accounts');
    await userEvent.click(link);
    expect(navigate).toHaveBeenCalledWith('/accounts');
  });

  it('has the path of the tenant in its address, so a new tab opens the same page', () => {
    render(
      <UiProvider navigate={vi.fn()} basePath="/t/acme">
        <Link to="/accounts">Accounts</Link>
        <Link to="/t/other/" isExternal>
          Other
        </Link>
      </UiProvider>,
    );
    expect(screen.getByRole('link', { name: 'Accounts' })).toHaveAttribute(
      'href',
      '/t/acme/accounts',
    );
    expect(screen.getByRole('link', { name: 'Other' })).toHaveAttribute('href', '/t/other/');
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
