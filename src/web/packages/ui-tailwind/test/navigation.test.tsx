import { Pagination, Tabs } from '@moderato-dev/ui-contracts';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { visiblePages } from '../src/index.js';
import { renderUi } from './render.js';

describe('Tabs', () => {
  it('moves between tabs with the arrow keys and shows the selected panel', async () => {
    renderUi(
      <Tabs
        aria-label="Account"
        tabs={[
          { id: 'a', label: 'Overview', content: 'Balance' },
          { id: 'b', label: 'Statements', content: 'Monthly' },
        ]}
      />,
    );
    await userEvent.tab();
    expect(screen.getByRole('tab', { name: 'Overview' })).toHaveFocus();
    await userEvent.keyboard('{ArrowRight}');
    expect(screen.getByRole('tab', { name: 'Statements' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('tabpanel')).toHaveTextContent('Monthly');
  });
});

describe('Pagination', () => {
  it('is a labelled navigation that marks the current page', () => {
    renderUi(<Pagination page={3} pageSize={25} totalItems={480} totalPages={20} onPageChange={vi.fn()} />);
    const nav = screen.getByRole('navigation', { name: 'Pagination' });
    expect(nav).toHaveTextContent('51–75 of 480');
    expect(screen.getByRole('button', { name: 'Page 3' })).toHaveAttribute('aria-current', 'page');
  });

  it('goes to the next page and cannot go before the first', async () => {
    const onPageChange = vi.fn();
    renderUi(<Pagination page={1} pageSize={25} totalItems={480} totalPages={20} onPageChange={onPageChange} />);
    expect(screen.getByRole('button', { name: 'Previous page' })).toBeDisabled();
    await userEvent.click(screen.getByRole('button', { name: 'Next page' }));
    expect(onPageChange).toHaveBeenCalledWith(2);
  });

  it('changes the page size when offered', async () => {
    const onPageSizeChange = vi.fn();
    renderUi(
      <Pagination
        page={1}
        pageSize={25}
        totalItems={480}
        totalPages={20}
        onPageChange={vi.fn()}
        onPageSizeChange={onPageSizeChange}
      />,
    );
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Rows per page' }), '50');
    expect(onPageSizeChange).toHaveBeenCalledWith(50);
  });

  it.each([
    [1, 1, [1]],
    [1, 20, [1, 2, 'gap', 20]],
    [8, 20, [1, 'gap', 7, 8, 9, 'gap', 20]],
    [20, 20, [1, 'gap', 19, 20]],
    [3, 5, [1, 2, 3, 4, 5]],
  ])('on page %i of %i shows %j', (page, total, expected) => {
    expect(visiblePages(page, total)).toEqual(expected);
  });
});
