import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormProblem, schemaValidation, useFieldErrors } from '@moderato-dev/shell';
import { Button, Dialog, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import {
  copyRoleMutation,
  identityQueries,
  type RoleResponse,
} from '../../api/generated/identity/index.js';
import { copySchema } from './roleSchema.js';

interface CopyRoleDialogProps {
  role: RoleResponse;
  onClose: () => void;
}

/** A fixed role is read-only: an own role with its permissions is what an administrator can change. */
export function CopyRoleDialog({ role, onClose }: CopyRoleDialogProps) {
  const { t } = useTranslation('identity');
  const copy = useApiMutation(copyRoleMutation(role.role), {
    invalidates: [identityQueries.all()],
  });
  const serverErrors = useFieldErrors(copy.error);
  const schema = useMemo(() => copySchema(t), [t]);
  const form = useForm({
    defaultValues: { name: t('copy.name', { name: role.name }) },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      copy.mutate(schema.parse(value), { onSuccess: onClose });
    },
  });
  return (
    <Dialog
      isOpen
      testId="copy-role-dialog"
      title={t('copy.title', { name: role.name })}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="copy-role-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            testId="copy-role-confirm"
            isPending={copy.isPending}
            onPress={() => void form.handleSubmit()}
          >
            {t('copy.confirm')}
          </Button>
        </>
      }
    >
      <Form
        aria-label={t('copy.title', { name: role.name })}
        onSubmit={() => void form.handleSubmit()}
      >
        <Stack gap="md">
          <FormProblem error={copy.error} testId="copy-role-problem" />
          <form.Field name="name">
            {(field) => (
              <TextField
                {...bindField<string>(field, serverErrors)}
                isRequired
                label={t('role.name')}
                testId="copy-role-name"
              />
            )}
          </form.Field>
        </Stack>
      </Form>
    </Dialog>
  );
}
