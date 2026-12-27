import { useTranslation } from '@moderato-dev/i18n';
import { useDebounced } from '@moderato-dev/shell';
import { Combobox } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import type { AssignableRoleItem } from '../api/generated/identity/index.js';
import { suggestUnits } from '../queries.js';

interface UnitComboboxProps {
  role: AssignableRoleItem;
  name: string;
  value: string | null;
  onChange: (unitId: string | null) => void;
  onBlur: () => void;
  error: string | undefined;
}

export function UnitCombobox({ role, name, onChange, onBlur, error }: UnitComboboxProps) {
  const { t } = useTranslation('identity');
  const [chosen, setChosen] = useState<{ id: string; label: string } | null>(null);
  const [typed, setTyped] = useState('');
  const wanted = typed.trim();
  const search = useDebounced(wanted);
  const {
    data,
    error: failure,
    isFetching,
  } = useQuery({
    ...suggestUnits(role.role, search),
    throwOnError: false,
  });
  // Choices of an older search are never shown: a quick Enter would choose the wrong unit.
  const isSettled = search === wanted;
  const found = (isSettled ? (data?.items ?? []) : []).map((unit) => ({
    id: unit.unitId,
    label: unit.name,
    ...(unit.above.length > 0 ? { description: unit.above.join(' / ') } : {}),
  }));
  // The chosen one stays in the list: without it the field empties itself.
  const items = found.length === 0 && chosen?.label === typed ? [chosen] : found;
  return (
    <Combobox
      name={name}
      onBlur={onBlur}
      error={error}
      testId="give-role-unit"
      label={t('give.unit')}
      description={role.isAssignable ? t('give.unitOptional') : t('give.unitHelp')}
      isRequired={!role.isAssignable}
      items={items}
      selectedId={chosen?.id ?? null}
      inputValue={typed}
      onInputChange={setTyped}
      onSelectionChange={(id) => {
        const unit = items.find((item) => item.id === id) ?? null;
        setChosen(unit);
        setTyped(unit?.label ?? '');
        onChange(unit?.id ?? null);
      }}
      isLoading={!isSettled || isFetching}
      emptyText={failure ? t('give.unitsFailed') : t('give.noUnits')}
    />
  );
}
