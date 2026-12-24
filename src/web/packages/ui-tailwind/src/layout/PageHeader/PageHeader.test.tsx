import { PageHeader } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('PageHeader', () => {
  it('a page header is the h1 with breadcrumbs that mark the current page', () => {
    renderUi(
      <PageHeader
        title="Daily"
        breadcrumbs={[{ label: 'Accounts', to: '/accounts' }, { label: 'Daily' }]}
      />,
    );
    expect(screen.getByRole('heading', { level: 1, name: 'Daily' })).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Breadcrumbs' });
    expect(nav).toContainElement(screen.getByRole('link', { name: 'Accounts' }));
    expect(screen.getAllByText('Daily')[0]).toHaveAttribute('aria-current', 'page');
  });
});
