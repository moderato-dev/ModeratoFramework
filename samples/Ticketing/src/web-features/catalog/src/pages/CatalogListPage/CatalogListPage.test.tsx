import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { draft, onSale, performance, renderAt } from '../../../test/app.js';

describe('The performances on sale', () => {
  it('lists the performances on sale, not drafts or cancelled ones', async () => {
    await renderAt('/catalog');
    expect(await screen.findByRole('rowheader', { name: 'Spring Gala' })).toBeInTheDocument();
    expect(screen.queryByRole('rowheader', { name: 'Secret Rehearsal' })).not.toBeInTheDocument();
    expect(screen.queryByRole('rowheader', { name: 'Rained Out' })).not.toBeInTheDocument();
  });

  it('says so when nothing is on sale', async () => {
    await renderAt('/catalog', undefined, 'en', [draft]);
    expect(await screen.findByTestId('nothing-on-sale')).toHaveTextContent(
      'Nothing on sale right now',
    );
  });

  it('reaches every performance on sale, page by page', async () => {
    const shows = Array.from({ length: 30 }, (_, i) =>
      performance(
        `${onSale.performanceId.slice(0, -2)}${String(i + 10)}`,
        `Show ${String(i + 1)}`,
        'OnSale',
      ),
    );
    await renderAt('/catalog', undefined, 'en', shows);
    expect(await screen.findByRole('rowheader', { name: 'Show 25' })).toBeInTheDocument();
    expect(screen.queryByRole('rowheader', { name: 'Show 26' })).not.toBeInTheDocument();
    await userEvent.click(screen.getByTestId('pagination-next'));
    expect(await screen.findByRole('rowheader', { name: 'Show 30' })).toBeInTheDocument();
  });

  it('opens the last page for a page number beyond it', async () => {
    const shows = Array.from({ length: 30 }, (_, i) =>
      performance(
        `${onSale.performanceId.slice(0, -2)}${String(i + 10)}`,
        `Show ${String(i + 1)}`,
        'OnSale',
      ),
    );
    const { router } = await renderAt('/catalog?page=99', undefined, 'en', shows);
    expect(await screen.findByRole('rowheader', { name: 'Show 30' })).toBeInTheDocument();
    expect(router.state.location.search).toMatchObject({ page: 2 });
  });

  it('speaks Dutch', async () => {
    await renderAt('/catalog', ['catalog.read'], 'nl');
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent('Voorstellingen');
  });
});
