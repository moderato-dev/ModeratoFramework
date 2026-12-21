import { maxPageSize } from '@moderato-dev/api';
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { catalogFeature, catalogMessages } from '../../index.js';
import { draft, backend, renderAt } from '../../../test/app.js';

describe('The performances on sale', () => {
  it('lists the performances on sale, not drafts or cancelled ones', async () => {
    await renderAt('/catalog');
    expect(await screen.findByRole('link', { name: 'Spring Gala' })).toBeInTheDocument();
    expect(screen.queryByText('Secret Rehearsal')).not.toBeInTheDocument();
    expect(screen.queryByText('Rained Out')).not.toBeInTheDocument();
  });

  it('says so when nothing is on sale', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [catalogMessages] });
    const empty = (request: Request) =>
      request.method === 'QUERY'
        ? Promise.resolve(
            Response.json({
              items: [draft],
              page: 1,
              pageSize: maxPageSize,
              totalItems: 1,
              totalPages: 1,
            }),
          )
        : backend(request);
    render(
      testApp({
        features: [catalogFeature],
        components: tailwindComponents,
        fetch: empty,
        path: '/catalog',
        i18n,
        user: { permissions: ['catalog.read'] },
      }).element,
    );
    expect(await screen.findByText('Nothing on sale right now')).toBeInTheDocument();
  });

  it('speaks Dutch', async () => {
    await renderAt('/catalog', ['catalog.read'], 'nl');
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Voorstellingen' }),
    ).toBeInTheDocument();
  });
});
