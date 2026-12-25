import { useTranslation } from '@moderato-dev/i18n';
import { Select, TextField } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { LastSignIn } from '../../api/generated/identity/index.js';
import { userStatuses, type UserFilters } from '../../lib/userFilters.js';
import { getUserAccess } from '../../queries.js';

interface UsersFilterFieldsProps {
  filters: UserFilters;
  onChange: (patch: UserFilters) => void;
}

const lastSignIns = Object.values(LastSignIn);

export function UsersFilterFields({ filters, onChange }: UsersFilterFieldsProps) {
  const { t } = useTranslation('identity');
  const { data: access } = useQuery(getUserAccess());
  return (
    <>
      <TextField
        name="q"
        type="search"
        label={t('filters.search')}
        value={filters.q ?? ''}
        onChange={(q) => {
          onChange({ q });
        }}
        testId="user-search"
      />
      <Select
        name="status"
        label={t('filters.status')}
        placeholder={t('filters.all')}
        options={userStatuses.map((value) => ({ value, label: t(`status.${value}`) }))}
        value={filters.status ?? null}
        onChange={(value) => {
          onChange({ status: userStatuses.find((status) => status === value) });
        }}
        testId="user-status"
      />
      <Select
        name="role"
        label={t('filters.role')}
        placeholder={t('filters.all')}
        options={(access?.roles ?? []).map(({ role, name }) => ({ value: role, label: name }))}
        value={filters.role ?? null}
        onChange={(role) => {
          onChange({ role: role ?? undefined });
        }}
        testId="user-role"
      />
      <Select
        name="lastSignIn"
        label={t('filters.lastSignIn')}
        placeholder={t('filters.all')}
        options={lastSignIns.map((value) => ({ value, label: t(`lastSignIn.${value}`) }))}
        value={filters.lastSignIn ?? null}
        onChange={(value) => {
          onChange({ lastSignIn: lastSignIns.find((lastSignIn) => lastSignIn === value) });
        }}
        testId="user-last-sign-in"
      />
    </>
  );
}
