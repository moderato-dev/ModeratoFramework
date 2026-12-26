import { userLabel } from '../../lib/userLabel.js';
import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import {
  identityQueries,
  mergeUsersMutation,
  type UserResponse,
} from '../../api/generated/identity/index.js';
import { UserCombobox } from '../../components/UserCombobox.js';

interface MergeUsersDialogProps {
  user: UserResponse;
  onClose: () => void;
}

/** One user of two: this one stays, the chosen one goes for good. */
export function MergeUsersDialog({ user, onClose }: MergeUsersDialogProps) {
  const { t } = useTranslation('identity');
  const [mergedAppUserId, setMerged] = useState<string | null>(null);
  const [isMissing, setIsMissing] = useState(false);
  const merge = useApiMutation(mergeUsersMutation(user.appUserId), {
    invalidates: [identityQueries.all()],
    onSuccess: onClose,
  });
  return (
    <Dialog
      isOpen
      testId="merge-users-dialog"
      title={t('merge.title', { name: userLabel(user) })}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="merge-users-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            variant="danger"
            testId="merge-users-confirm"
            isPending={merge.isPending}
            onPress={() => {
              setIsMissing(mergedAppUserId === null);
              if (mergedAppUserId !== null) {
                merge.mutate({ mergedAppUserId });
              }
            }}
          >
            {t('merge.confirm')}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={merge.error} testId="merge-users-problem" />
        <Text>{t('merge.consequence', { name: userLabel(user) })}</Text>
        <UserCombobox
          exceptUserId={user.appUserId}
          error={isMissing && mergedAppUserId === null ? t('merge.required') : undefined}
          onChange={setMerged}
        />
      </Stack>
    </Dialog>
  );
}
