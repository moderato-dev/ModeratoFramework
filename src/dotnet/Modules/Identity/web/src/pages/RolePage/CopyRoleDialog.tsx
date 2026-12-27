import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Dialog, TextField } from '@moderato-dev/ui-contracts/components';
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
  const schema = useMemo(() => copySchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: { name: t('copy.name', { name: role.name }) },
    error: copy.error,
    onSubmit: (role) => {
      copy.mutate(role, { onSuccess: onClose });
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
            onPress={() => void form.api.handleSubmit()}
          >
            {t('copy.confirm')}
          </Button>
        </>
      }
    >
      <SchemaForm of={form} title={t('copy.title', { name: role.name })} testId="copy-role">
        <FormField
          of={form}
          as={TextField}
          name="name"
          label={t('role.name')}
          testId="copy-role-name"
        />
      </SchemaForm>
    </Dialog>
  );
}
