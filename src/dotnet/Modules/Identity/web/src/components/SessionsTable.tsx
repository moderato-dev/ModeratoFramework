import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Button,
  EmptyState,
  Stack,
  StatusBadge,
  Table,
} from '@moderato-dev/ui-contracts/components';
import type { UserSessionItem } from '../api/generated/identity/index.js';
import { deviceOf } from '../lib/deviceOf.js';

interface SessionsTableProps {
  testId: string;
  caption: string;
  emptyText: string;
  sessions: readonly UserSessionItem[];
  isLoading: boolean;
  /** Also the ended ones are in the list. */
  showsStatus?: boolean;
  onEnd?: (sessionId: string) => void;
  isEnding?: boolean;
}

/** Sign-ins of a user; the one of this browser is marked. */
export function SessionsTable(props: SessionsTableProps) {
  const { testId, caption, emptyText, sessions, isLoading, showsStatus, onEnd, isEnding } = props;
  const { t } = useTranslation('identity');
  const deviceName = ({ userAgent }: UserSessionItem) =>
    userAgent ? deviceOf(userAgent) : t('sessions.unknown');
  const columns: TableColumn<UserSessionItem>[] = [
    {
      id: 'signedInAt',
      header: t('sessions.signedInAt'),
      isRowHeader: true,
      cell: (session) => t('at', { at: new Date(session.signedInAt) }),
    },
    {
      id: 'lastSeenAt',
      header: t('sessions.lastSeenAt'),
      cell: (session) => t('at', { at: new Date(session.lastSeenAt) }),
    },
    {
      id: 'device',
      header: t('sessions.device'),
      cell: (session) => (
        <Stack direction="row" gap="sm">
          {deviceName(session)}
          {session.isCurrent ? (
            <StatusBadge kind="active" testId="this-device">
              {t('sessions.thisDevice')}
            </StatusBadge>
          ) : null}
        </Stack>
      ),
    },
    {
      id: 'ipAddress',
      header: t('sessions.ipAddress'),
      cell: (session) => session.ipAddress ?? t('sessions.unknown'),
    },
  ];
  if (showsStatus) {
    columns.push({
      id: 'status',
      header: t('column.status'),
      cell: ({ isOpen }) => (
        <StatusBadge kind={isOpen ? 'active' : 'inactive'}>
          {isOpen ? t('sessions.open') : t('sessions.ended')}
        </StatusBadge>
      ),
    });
  }
  if (onEnd) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (session) => (
        <Button
          size="sm"
          testId={`end-${session.userSessionId}`}
          aria-label={t('sessions.endNamed', { device: deviceName(session) })}
          isDisabled={isEnding === true}
          onPress={() => {
            onEnd(session.userSessionId);
          }}
        >
          {t('sessions.end')}
        </Button>
      ),
    });
  }
  return (
    <Table
      testId={testId}
      caption={caption}
      columns={columns}
      rows={sessions}
      getRowId={(session) => session.userSessionId}
      isLoading={isLoading}
      emptyState={<EmptyState title={emptyText} />}
    />
  );
}
