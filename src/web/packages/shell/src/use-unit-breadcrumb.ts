import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { appFetch } from './api.js';

// `GET /api/moderato/units/current` (`MapModeratoUnitBreadcrumb`).
interface CurrentUnits {
  levels: readonly {
    unitType: string;
    id: string;
    slug: string;
    name: string;
    isArchived: boolean;
    hasList: boolean;
  }[];
}

// `GET /api/moderato/units/options`: only units the user may see.
interface UnitOptions {
  items: readonly { id: string; slug: string; name: string }[];
  hasMore: boolean;
}

const searchDelayMs = 200;

/** The units of the current path, highest first. A failure leaves the header without them; the page shows the problem. */
export function useCurrentUnits(isInUnit: boolean) {
  const { data } = useQuery({
    queryKey: ['moderato', 'units', 'current'],
    queryFn: ({ signal }) => appFetch<CurrentUnits>('/api/moderato/units/current', { signal }),
    enabled: isInUnit,
    throwOnError: false,
  });
  return data?.levels ?? [];
}

/** The searchable list of the level that is open. */
export function useUnitOptions() {
  const [open, setOpen] = useState<{ unitType: string; search: string }>();
  const [search, setSearch] = useState('');
  useEffect(() => {
    const timer = setTimeout(() => {
      setSearch(open?.search.trim() ?? '');
    }, searchDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [open]);
  const unitType = open?.unitType ?? '';
  const query = useQuery({
    queryKey: ['moderato', 'units', 'options', unitType, search],
    queryFn: ({ signal }) =>
      appFetch<UnitOptions>(
        `/api/moderato/units/options?${new URLSearchParams({ unitType, search }).toString()}`,
        { signal },
      ),
    enabled: open !== undefined,
    throwOnError: false,
  });
  // Choices of an older search are never shown: a quick Enter would open the wrong unit.
  const isSettled = search === (open?.search.trim() ?? '');
  return {
    data: isSettled ? query.data : undefined,
    error: isSettled ? query.error : null,
    isLoading: !isSettled || query.isFetching,
    openUnitType: open?.unitType,
    openList: (type: string, text: string) => {
      if (text === '') {
        setSearch('');
      }
      setOpen({ unitType: type, search: text });
    },
  };
}
