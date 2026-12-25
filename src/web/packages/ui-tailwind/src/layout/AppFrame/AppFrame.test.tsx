import { AppFrame, Link } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('AppFrame', () => {
  beforeEach(() => {
    renderUi(
      <AppFrame
        navigationLabel="Main"
        navigation={<Link to="/orders">Orders</Link>}
        actions="Kim Peeters"
      >
        The page
      </AppFrame>,
    );
  });

  it('gives the page its landmarks: header, named navigation and main', () => {
    const header = screen.getByRole('banner');
    const navigation = within(header).getByRole('navigation', { name: 'Main' });
    expect(navigation).toBe(screen.getByTestId('navigation'));
    expect(within(navigation).getByRole('link', { name: 'Orders' })).toBeInTheDocument();
    expect(header).toHaveTextContent('Kim Peeters');
    expect(screen.getByRole('main')).toHaveTextContent('The page');
  });

  it('skips the navigation with the first Tab, and leaves the URL alone', async () => {
    const url = window.location.href;
    await userEvent.tab();
    expect(screen.getByRole('link', { name: 'Skip to content' })).toHaveFocus();
    await userEvent.keyboard('{Enter}');
    expect(screen.getByRole('main')).toHaveFocus();
    expect(window.location.href).toBe(url);
  });
});
