import { useTranslation } from '@moderato-dev/i18n';
import { userLabel } from '../lib/userLabel.js';
import { useDebounced } from '@moderato-dev/shell';
import { Combobox } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { suggestUsers } from '../queries.js';

interface UserComboboxProps {
  /** Not offered: this user itself. */
  exceptUserId: string;
  error: string | undefined;
  onChange: (userId: string | null) => void;
}

/** Another user, by name, user name or email address. */
export function UserCombobox({ exceptUserId, error, onChange }: UserComboboxProps) {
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
    ...suggestUsers(chosen?.label === search ? '' : search),
    placeholderData: keepPreviousData,
    throwOnError: false,
  });
  // Choices of an older search are never shown: a quick Enter would choose the wrong user.
  const isSettled = search === wanted;
  const found = (isSettled ? (data?.items ?? []) : [])
    .filter((user) => user.appUserId !== exceptUserId)
    .map((user) => ({
      id: user.appUserId,
      label: userLabel(user),
      ...(user.email ? { description: user.email } : {}),
    }));
  const isChosenShown = chosen !== null && found.some((item) => item.id === chosen.id);
  // The chosen one stays in the list: without it the field empties itself.
  const items = chosen?.label === typed && !isChosenShown ? [chosen, ...found] : found;
  return (
    <Combobox
      name="mergedUser"
      testId="merge-user"
      label={t('merge.user')}
      isRequired
      error={error}
      items={items}
      selectedId={chosen?.id ?? null}
      inputValue={typed}
      onInputChange={setTyped}
      onSelectionChange={(id) => {
        const user = items.find((item) => item.id === id) ?? null;
        setChosen(user);
        setTyped(user?.label ?? '');
        onChange(user?.id ?? null);
      }}
      isLoading={!isSettled || isFetching}
      emptyText={failure ? t('merge.usersFailed') : t('merge.noUsers')}
    />
  );
}
