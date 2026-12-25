import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Button,
  EmptyState,
  Stack,
  StatusBadge,
  Table,
} from '@moderato-dev/ui-contracts/components';
import type { InvitationItem } from '../../api/generated/identity/index.js';
import type { InvitationChange } from './useChangeInvitation.js';

interface InvitationsTableProps {
  invitations: readonly InvitationItem[];
  isLoading: boolean;
  isChanging: boolean;
  onChange: (kind: InvitationChange, invitationId: string) => void;
}

export function InvitationsTable(props: InvitationsTableProps) {
  const { invitations, isLoading, isChanging, onChange } = props;
  const { t } = useTranslation('identity');
  const rolesOf = ({ roles, unitName }: InvitationItem) => {
    const names = roles.map((role) => role.name).join(', ');
    if (!names) {
      return t('invitations.noRoles');
    }
    return unitName ? t('invitations.rolesOnUnit', { roles: names, unit: unitName }) : names;
  };
  const button = (kind: InvitationChange, { invitationId, email }: InvitationItem) => (
    <Button
      size="sm"
      testId={`${kind}-${invitationId}`}
      aria-label={t(`invitations.${kind}Named`, { email })}
      isDisabled={isChanging}
      onPress={() => {
        onChange(kind, invitationId);
      }}
    >
      {t(`invitations.${kind}`)}
    </Button>
  );
  const columns: TableColumn<InvitationItem>[] = [
    {
      id: 'email',
      header: t('invitations.email'),
      isRowHeader: true,
      cell: (invitation) => invitation.email,
    },
    { id: 'roles', header: t('invitations.roles'), cell: rolesOf },
    {
      id: 'sentAt',
      header: t('invitations.sentAt'),
      cell: (invitation) => t('at', { at: new Date(invitation.sentAt) }),
    },
    {
      id: 'expiresAt',
      header: t('invitations.expiresAt'),
      cell: (invitation) => t('at', { at: new Date(invitation.expiresAt) }),
    },
    {
      id: 'status',
      header: t('column.status'),
      cell: ({ isExpired }) => (
        <StatusBadge kind={isExpired ? 'inactive' : 'active'}>
          {isExpired ? t('invitations.expired') : t('invitations.open')}
        </StatusBadge>
      ),
    },
    {
      id: 'action',
      header: t('column.action'),
      cell: (invitation) => (
        <Stack direction="row" gap="sm">
          {button('sendAgain', invitation)}
          {button('withdraw', invitation)}
        </Stack>
      ),
    },
  ];
  return (
    <Table
      testId="invitations"
      caption={t('invitations.title')}
      columns={columns}
      rows={invitations}
      getRowId={(invitation) => invitation.invitationId}
      isLoading={isLoading}
      emptyState={<EmptyState title={t('invitations.empty')} />}
    />
  );
}
