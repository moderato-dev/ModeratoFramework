import type { PagedResult } from '@moderato-dev/api';
import { useState } from 'react';

type PageOf = Pick<PagedResult<unknown>, 'page' | 'totalPages'>;

/** The page of a list in a card: not in the URL. It goes to the last page when the shown one no longer exists. */
export function usePage() {
  const [page, setPage] = useState(1);
  /** The data to show; `undefined` while loading or on the way to the last page. */
  const existing = <T extends PageOf>(data: T | undefined): T | undefined => {
    if (!data || data.totalPages === 0 || data.page <= data.totalPages) {
      return data;
    }

    // Not for the previous page's data, still shown while the last page loads (`keepPreviousData`).
    if (data.page === page) {
      setPage(data.totalPages);
    }
    return undefined;
  };
  return { page, setPage, existing };
}
