import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Button,
  Card,
  EmptyState,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import type {
  MailTextResponse,
  MailTextVersionItem,
} from '../../api/generated/mail-templates/index.js';
import { mailTextsApi, type Reach } from '../../lib/reach.js';

interface MailTextVersionsProps {
  reach: Reach;
  text: MailTextResponse;
  onUse: ((subject: string, body: string) => void) | undefined;
}

/** Every change of this text, newest first; an older text goes back into the editor. */
export function MailTextVersions({ reach, text, onUse }: MailTextVersionsProps) {
  const { t } = useTranslation('mail-templates');
  const [page, setPage] = useState(1);
  const { data } = useQuery({
    ...mailTextsApi[reach].versions(text.mailType, text.language, { Page: page, PageSize: 10 }),
    placeholderData: keepPreviousData,
  });
  const columns: TableColumn<MailTextVersionItem>[] = [
    {
      id: 'changedAt',
      header: t('column.changedAt'),
      isRowHeader: true,
      cell: (item) => t('at', { at: new Date(item.changedAt) }),
    },
    { id: 'changedBy', header: t('column.changedBy'), cell: (item) => item.changedBy ?? '' },
    { id: 'subject', header: t('subject'), cell: (item) => item.subject ?? t('versions.original') },
    {
      id: 'action',
      header: t('column.action'),
      cell: ({ version, subject, body, changedAt }) =>
        onUse && subject && body ? (
          <Button
            size="sm"
            variant="secondary"
            testId={`use-version-${String(version)}`}
            aria-label={t('versions.useNamed', { at: new Date(changedAt) })}
            onPress={() => {
              onUse(subject, body);
            }}
          >
            {t('versions.use')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Card title={t('versions.title')} headingLevel={2}>
      <Stack gap="md">
        <Table
          testId="mail-text-versions"
          caption={t('versions.title')}
          columns={columns}
          rows={data?.items ?? []}
          isLoading={!data}
          getRowId={(item) => String(item.version)}
          selectionMode="none"
          emptyState={<EmptyState title={t('versions.empty')} />}
        />
        {data && data.totalPages > 1 ? (
          <Pagination {...data} testId="versions-pagination" onPageChange={setPage} />
        ) : null}
      </Stack>
    </Card>
  );
}
