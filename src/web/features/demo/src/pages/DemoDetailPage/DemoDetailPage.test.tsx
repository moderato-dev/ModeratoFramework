import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('Demo', () => {
  it('opens the details of an item', async () => {
    render((await renderAt('/demo')).element);
    const name = await screen.findByRole('rowheader', { name: 'Ada' });
    await userEvent.click(within(name).getByRole('link'));
    await waitFor(() => {
      expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Ada');
    });
  });
});
