import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import {
  identityQueries,
  makeRoleDefaultMutation,
  type RoleResponse,
} from '../../api/generated/identity/index.js';
import { previewDefault } from '../../queries.js';

interface DefaultRoleDialogProps {
  role: RoleResponse;
  onClose: () => void;
}

/** Shows how many existing users get the role, and asks first: the number confirmed is the number the server checks. */
export function DefaultRoleDialog({ role, onClose }: DefaultRoleDialogProps) {
  const { t } = useTranslation('identity');
  const { data: preview } = useQuery(previewDefault(role.role));
  const make = useApiMutation(makeRoleDefaultMutation(role.role), {
    invalidates: [identityQueries.all()],
  });
  return (
    <Dialog
      isOpen
      testId="default-role-dialog"
      title={t('default.title', { name: role.name })}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="default-role-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            testId="default-role-confirm"
            isDisabled={!preview}
            isPending={make.isPending}
            onPress={() => {
              if (preview) {
                make.mutate({ confirmedUsers: preview.users }, { onSuccess: onClose });
              }
            }}
          >
            {t('default.confirm')}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={make.error} testId="default-role-problem" />
        {preview ? (
          <Text testId="default-role-users">
            {t('default.consequence', { count: preview.users, name: role.name })}
          </Text>
        ) : null}
      </Stack>
    </Dialog>
  );
}
