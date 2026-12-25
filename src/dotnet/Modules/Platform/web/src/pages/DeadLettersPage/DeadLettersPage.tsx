import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import {
  PageHeader,
  Pagination,
  Select,
  Stack,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { deadLetterKinds } from '../../lib/platformPermissions.js';
import { findDeadLetters } from '../../queries.js';
import { deadLettersRoute as route } from '../../routes.js';
import { DeadLettersTable } from './DeadLettersTable.js';

export function DeadLettersPage() {
  const { t } = useTranslation('platform');
  const list = useListSearch(route);
  const { data } = useQuery({ ...findDeadLetters(list.query), placeholderData: keepPreviousData });
  const pages = list.pagination(data);
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <Stack direction="row" align="end" wrap>
        <TextField
          name="q"
          type="search"
          testId="dead-letter-search"
          label={t('search')}
          value={list.filters.q}
          onChange={(q) => {
            list.setFilters({ q });
          }}
        />
        <Select
          name="kind"
          testId="dead-letter-kind"
          label={t('kind.label')}
          placeholder={t('kind.all')}
          options={deadLetterKinds.map((kind) => ({ value: kind, label: t(`kind.${kind}`) }))}
          value={list.filters.kind ?? null}
          onChange={(value) => {
            list.setFilters({ kind: deadLetterKinds.find((kind) => kind === value) });
          }}
        />
      </Stack>
      {data ? (
        <Text tone="muted" testId="dead-letter-count">
          {t('count', { count: data.totalItems })}
        </Text>
      ) : null}
      <DeadLettersTable items={data?.items ?? []} isLoading={list.isLoading(data)} />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
