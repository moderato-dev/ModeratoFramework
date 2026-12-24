import { useTranslation } from '@moderato-dev/i18n';
import { Combobox } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useDebounced } from '../../lib/useDebounced.js';
import type { suggestUnits, suggestUsers } from '../../queries.js';

interface AuditLookupFieldProps {
  name: 'unitId' | 'userId';
  label: string;
  suggest: typeof suggestUnits | typeof suggestUsers;
  value: string | undefined;
  onChange: (id: string | undefined) => void;
}

/** Finds a user or unit by name; the filter holds its ID. */
export function AuditLookupField({ name, label, suggest, value, onChange }: AuditLookupFieldProps) {
  const { t } = useTranslation('audit');
  // `null`: the user is not typing, the field shows the active filter.
  const [typed, setTyped] = useState<string | null>(null);
  const search = useDebounced(typed ?? '');
  const { data: chosen } = useQuery({
    ...suggest(value ?? ''),
    enabled: value !== undefined,
    throwOnError: false,
  });
  const { data, isFetching } = useQuery({
    ...suggest(search),
    placeholderData: keepPreviousData,
    throwOnError: false,
  });

  const chosenName = value === undefined ? '' : (chosen?.items[0]?.name ?? value);

  return (
    <Combobox
      name={name}
      label={label}
      items={(data?.items ?? []).map((item) => ({ id: item.id, label: item.name }))}
      selectedId={value ?? null}
      inputValue={typed ?? chosenName}
      onInputChange={setTyped}
      onBlur={() => {
        setTyped(null);
      }}
      onSelectionChange={(id) => {
        setTyped(null);
        onChange(id ?? undefined);
      }}
      isLoading={isFetching}
      emptyText={t('filters.noChoices')}
      testId={`audit-${name}`}
    />
  );
}
