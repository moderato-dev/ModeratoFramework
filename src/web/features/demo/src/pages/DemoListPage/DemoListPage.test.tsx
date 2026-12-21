import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('Demo', () => {
  it('lists the items with their count', async () => {
    render((await renderAt('/demo')).element);
    expect(await screen.findByRole('heading', { level: 1, name: 'Demo' })).toBeInTheDocument();
    expect(await screen.findByText('2 items')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Grace' })).toBeInTheDocument();
  });

  it('searches through the URL', async () => {
    const { element, router } = await renderAt('/demo');
    render(element);
    await userEvent.type(await screen.findByRole('searchbox', { name: 'Search' }), 'gra');
    expect(await screen.findByText('1 item')).toBeInTheDocument();
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'gra' });
    });
  });
});
