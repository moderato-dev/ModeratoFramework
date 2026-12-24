import { useToast } from '@moderato-dev/ui-contracts';
import { Button } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('ToastProvider', () => {
  it('a toast appears in the notifications region and can be dismissed', async () => {
    function Notify() {
      const toast = useToast();
      return (
        <Button
          onPress={() => toast.show({ tone: 'success', title: 'Account renamed', timeout: 0 })}
        >
          Notify
        </Button>
      );
    }
    renderUi(<Notify />);
    await userEvent.click(screen.getByRole('button', { name: 'Notify' }));
    const region = await screen.findByRole('region', { name: 'Notifications' });
    expect(region).toHaveTextContent('Account renamed');
    await userEvent.click(screen.getByRole('button', { name: 'Dismiss' }));
    expect(screen.queryByText('Account renamed')).not.toBeInTheDocument();
  });
});
