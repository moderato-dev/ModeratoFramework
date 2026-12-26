import { useTranslation } from '@moderato-dev/i18n';
import { usePermission } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Stack, Table, Text } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { DeadLetterListItem } from '../../api/generated/platform/index.js';
import { platformPermissions } from '../../lib/platformPermissions.js';
import { ContentDialog } from './ContentDialog.js';
import { ConfirmActionDialog, type ConfirmAction } from './ConfirmActionDialog.js';

export function DeadLettersTable({
  items,
  isLoading,
}: {
  items: readonly DeadLetterListItem[];
  isLoading: boolean;
}) {
  const { t } = useTranslation('platform');
  const canViewContent = usePermission(platformPermissions.deadLettersContent);
  const canReplay = usePermission(platformPermissions.deadLettersReplay);
  const canDiscard = usePermission(platformPermissions.deadLettersDiscard);
  const [content, setContent] = useState<DeadLetterListItem | null>(null);
  const [action, setAction] = useState<{ kind: ConfirmAction; item: DeadLetterListItem } | null>(
    null,
  );
  const columns: TableColumn<DeadLetterListItem>[] = [
    { id: 'kind', header: t('column.kind'), cell: (item) => t(`kind.${item.kind}`) },
    { id: 'type', header: t('column.type'), isRowHeader: true, cell: (item) => item.type },
    { id: 'source', header: t('column.source'), cell: (item) => item.source },
    {
      id: 'tenant',
      header: t('column.tenant'),
      cell: (item) => item.tenantId ?? t('noTenant'),
    },
    { id: 'at', header: t('column.at'), cell: (item) => t('at', { at: new Date(item.at) }) },
    { id: 'attempts', header: t('column.attempts'), cell: (item) => item.attempts },
    { id: 'error', header: t('column.error'), cell: (item) => item.error },
    {
      id: 'action',
      header: t('column.action'),
      cell: (item) => (
        <Stack direction="row" wrap>
          {canViewContent ? (
            <Button
              size="sm"
              variant="secondary"
              testId={`view-${item.id}`}
              aria-label={t('viewNamed', { type: item.type })}
              onPress={() => {
                setContent(item);
              }}
            >
              {t('view')}
            </Button>
          ) : (
            <Text tone="muted" testId={`missing-right-${item.id}`}>
              {t('missingRight', { right: platformPermissions.deadLettersContent })}
            </Text>
          )}
          {canReplay ? (
            <Button
              size="sm"
              variant="secondary"
              testId={`replay-${item.id}`}
              aria-label={t('replayNamed', { type: item.type })}
              onPress={() => {
                setAction({ kind: 'replay', item });
              }}
            >
              {t('replay')}
            </Button>
          ) : null}
          {canDiscard ? (
            <Button
              size="sm"
              variant="danger"
              testId={`discard-${item.id}`}
              aria-label={t('discardNamed', { type: item.type })}
              onPress={() => {
                setAction({ kind: 'discard', item });
              }}
            >
              {t('discard')}
            </Button>
          ) : null}
        </Stack>
      ),
    },
  ];
  return (
    <>
      <Table
        testId="dead-letters"
        caption={t('title')}
        columns={columns}
        rows={items}
        getRowId={(item) => `${item.kind}-${item.id}`}
        isLoading={isLoading}
        emptyState={<EmptyState title={t('empty')} />}
      />
      <ContentDialog
        item={content}
        onClose={() => {
          setContent(null);
        }}
      />
      <ConfirmActionDialog
        action={action}
        onClose={() => {
          setAction(null);
        }}
      />
    </>
  );
}
