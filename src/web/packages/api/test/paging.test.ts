// @vitest-environment node
import { describe, expect, it, vi } from 'vitest';
import {
  emptyPage,
  normalizePageRequest,
  pageRange,
  paginationOf,
  sortDirectionOf,
} from '../src/index.js';

const result = { items: ['a', 'b'], page: 2, pageSize: 25, totalItems: 27, totalPages: 2 };

describe('paging helpers', () => {
  it('describes the visible range of a page (1-based, inclusive)', () => {
    expect(pageRange(result)).toEqual({ from: 26, to: 27, total: 27 });
    expect(pageRange(emptyPage<string>())).toEqual({ from: 0, to: 0, total: 0 });
  });

  it('turns a PagedResult into Pagination props', () => {
    const onPageChange = vi.fn();
    expect(paginationOf(result, onPageChange)).toEqual({
      page: 2,
      pageSize: 25,
      totalItems: 27,
      totalPages: 2,
      onPageChange,
    });
  });

  it('names a sort direction like the backend, ascending when absent', () => {
    expect([undefined, 'ascending' as const, 'descending' as const].map(sortDirectionOf)).toEqual([
      'Ascending',
      'Ascending',
      'Descending',
    ]);
  });

  it('normalizes a page request like the backend: defaults 1/25, page size at most 100', () => {
    expect(normalizePageRequest({})).toEqual({ page: 1, pageSize: 25 });
    expect(normalizePageRequest({ page: 0, pageSize: 500 })).toEqual({ page: 1, pageSize: 100 });
    expect(normalizePageRequest({ page: 3.7, pageSize: 10 })).toEqual({ page: 3, pageSize: 10 });
  });
});
