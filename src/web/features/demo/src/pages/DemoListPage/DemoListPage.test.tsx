import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('Demo', () => {
  it('lists the items with their count', async () => {
    render((await renderAt('/demo')).element);
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent('Demo');
    expect(await screen.findByTestId('item-count')).toHaveTextContent('2 items');
    expect(screen.getByRole('rowheader', { name: 'Grace' })).toBeInTheDocument();
  });

  it('searches through the URL', async () => {
    const { element, router } = await renderAt('/demo');
    render(element);
    await userEvent.type(await screen.findByTestId('demo-search'), 'gra');
    await waitFor(() => {
      expect(screen.getByTestId('item-count')).toHaveTextContent('1 item');
    });
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'gra' });
    });
  });
});
