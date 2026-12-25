import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useListSearch } from '@moderato-dev/shell';
import { Button, PageHeader, Pagination, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { findInvitations } from '../../queries.js';
import { invitationsRoute as route } from '../../routes.js';
import { InvitationsTable } from './InvitationsTable.js';
import { InviteDialog } from './InviteDialog.js';
import { useChangeInvitation } from './useChangeInvitation.js';

export function InvitationsPage() {
  const { t } = useTranslation('identity');
  const list = useListSearch(route);
  const { data } = useQuery({ ...findInvitations(list.query), placeholderData: keepPreviousData });
  const [isInviting, setIsInviting] = useState(false);
  const change = useChangeInvitation();
  const pages = list.pagination(data);
  return (
    <Stack gap="lg">
      <PageHeader
        title={t('invitations.title')}
        description={t('invitations.description')}
        breadcrumbs={[{ label: t('title'), to: '/users' }, { label: t('invitations.title') }]}
        actions={
          <Button
            variant="primary"
            testId="invite"
            onPress={() => {
              setIsInviting(true);
            }}
          >
            {t('invite.title')}
          </Button>
        }
      />
      <FormProblem error={change.error} testId="invitation-problem" />
      <InvitationsTable
        invitations={data?.items ?? []}
        isLoading={list.isLoading(data)}
        isChanging={change.isPending}
        onChange={(kind, invitationId) => {
          change.mutate({ kind, invitationId });
        }}
      />
      {pages ? <Pagination {...pages} /> : null}
      {isInviting ? (
        <InviteDialog
          onClose={() => {
            setIsInviting(false);
          }}
        />
      ) : null}
    </Stack>
  );
}
