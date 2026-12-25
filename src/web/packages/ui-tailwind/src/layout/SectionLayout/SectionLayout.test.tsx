import { SectionLayout } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

const items = [
  { id: 'orders', label: 'Orders', description: 'Seats per order', to: '/settings/orders' },
  { id: 'mail', label: 'E-mail', to: '/settings/mail' },
];

const layout = (currentId?: string) => (
  <SectionLayout
    label="Settings"
    items={items}
    currentId={currentId}
    listTo="/settings"
    testId="settings"
  >
    <p data-testid="content" />
  </SectionLayout>
);

describe('SectionLayout', () => {
  it('lists the sections as a named navigation and marks the open one', () => {
    renderUi(layout('mail'));

    expect(screen.getByRole('navigation')).toHaveAccessibleName('Settings');
    expect(screen.getByTestId('settings-mail')).toHaveAttribute('aria-current', 'page');
    expect(screen.getByTestId('settings-orders')).not.toHaveAttribute('aria-current');
    expect(screen.getByTestId('settings-orders')).toHaveTextContent('Seats per order');
    expect(screen.getByTestId('content')).toBeInTheDocument();
  });

  it('opens a section with the keyboard, inside the app', async () => {
    const { navigate } = renderUi(layout());

    await userEvent.tab();
    expect(screen.getByTestId('settings-orders')).toHaveFocus();
    await userEvent.keyboard('{Enter}');

    expect(navigate).toHaveBeenCalledExactlyOnceWith('/settings/orders');
  });

  it('has a way back to the list from a section only', async () => {
    const { navigate, unmount } = renderUi(layout('mail'));
    await userEvent.click(screen.getByTestId('settings-back'));
    expect(navigate).toHaveBeenCalledExactlyOnceWith('/settings');
    unmount();

    renderUi(layout());
    expect(screen.queryByTestId('settings-back')).not.toBeInTheDocument();
  });
});
