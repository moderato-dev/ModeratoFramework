import { useTranslation } from '@moderato-dev/i18n';
import { usePage } from '@moderato-dev/shell';
import { Card, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { adminApi, type AdminReach } from '../lib/reach.js';
import { PersonalKeysTable } from './PersonalKeysTable.js';

/** The personal keys of the users. Without any there is no card: most apps do not have them. */
export function AdminPersonalKeysCard({ reach }: { reach: AdminReach }) {
  const { t } = useTranslation('authorization-server');
  const { page, setPage, existing } = usePage();
  const { data } = useQuery({
    ...adminApi[reach].personalKeys({ Page: page, PageSize: 25 }),
    placeholderData: keepPreviousData,
  });
  const shown = existing(data);
  if (!data || data.totalItems === 0) {
    return null;
  }
  return (
    <Card title={t('keys.title')} headingLevel={2}>
      <Stack gap="md">
        <PersonalKeysTable reach={reach} keys={shown?.items ?? []} isLoading={!shown} />
        {shown && shown.totalPages > 1 ? (
          <Pagination {...shown} testId="keys-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
