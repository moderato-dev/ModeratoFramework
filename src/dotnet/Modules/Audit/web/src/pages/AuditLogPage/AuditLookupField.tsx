import { useTranslation } from '@moderato-dev/i18n';
import { Combobox } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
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
  const wanted = typed ?? '';
  const search = useDebounced(wanted);
  const { data: chosen } = useQuery({
    ...suggest(value ?? ''),
    enabled: value !== undefined,
    throwOnError: false,
  });
  const { data, isFetching } = useQuery({ ...suggest(search), throwOnError: false });

  // Choices of an older search are never shown: a quick Enter would filter on the wrong one.
  const isSettled = search === wanted;
  const choices = isSettled ? (data?.items ?? []) : [];
  const chosenName = value === undefined ? '' : (chosen?.items[0]?.name ?? value);

  return (
    <Combobox
      name={name}
      label={label}
      items={choices.map((item) => ({ id: item.id, label: item.name }))}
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
      isLoading={!isSettled || isFetching}
      emptyText={t('filters.noChoices')}
      testId={`audit-${name}`}
    />
  );
}
