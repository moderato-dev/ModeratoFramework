import { useTranslation } from '@moderato-dev/i18n';
import {
  canSave,
  FormField,
  SchemaForm,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Button, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useEffect, useMemo, useRef, useState } from 'react';
import type { PermissionItem, RoleResponse } from '../../api/generated/identity/index.js';
import { CopyRoleDialog } from './CopyRoleDialog.js';
import { PermissionsTree } from './PermissionsTree.js';
import { roleSchema } from './roleSchema.js';
import { useSaveRole } from './useSaveRole.js';

interface RoleFormProps {
  /** Without a role: a new own role. */
  role?: RoleResponse;
  permissions: readonly PermissionItem[];
  canSaveRole: boolean;
  canCopy: boolean;
}

export function RoleForm({ role, permissions, canSaveRole, canCopy }: RoleFormProps) {
  const { t } = useTranslation('identity');
  const [isCopying, setIsCopying] = useState(false);
  const resetForm = useRef<() => void>(null);
  const isReadOnly = role?.isStatic === true || !canSaveRole;
  const save = useSaveRole(role, resetForm);
  const schema = useMemo(() => roleSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: {
      name: role?.name ?? '',
      description: role?.description ?? '',
      permissions: role?.permissions ?? ([] as string[]),
    },
    error: save.error,
    onSubmit: ({ name, description, permissions }) => {
      save.mutate({ name, description: description || null, permissions });
    },
  });
  useEffect(() => {
    resetForm.current = () => {
      form.api.reset(form.api.state.values);
    };
  }, [form]);
  return (
    <SchemaForm
      of={form}
      title={role?.name ?? t('role.new')}
      problemsTitle={t('role.title')}
      testId="role"
    >
      <FormField
        of={form}
        as={TextField}
        name="name"
        isReadOnly={isReadOnly}
        label={t('role.name')}
        testId="role-name"
      />
      <FormField
        of={form}
        as={TextField}
        name="description"
        rows={3}
        isReadOnly={isReadOnly}
        label={t('role.description')}
        testId="role-description"
      />
      <Text tone="muted">
        {t(isReadOnly ? 'role.permissionsReadOnly' : 'role.permissionsHint')}
      </Text>
      <form.api.Field name="permissions">
        {(field) => (
          <PermissionsTree
            permissions={permissions}
            selected={field.state.value}
            isReadOnly={isReadOnly}
            onChange={field.handleChange}
          />
        )}
      </form.api.Field>
      <Stack direction="row">
        {isReadOnly ? null : (
          <form.api.Subscribe selector={(state) => state}>
            {() => (
              <Button
                type="submit"
                isDisabled={!canSave(form.api)}
                isPending={save.isPending}
                testId="role-save"
              >
                {t('save')}
              </Button>
            )}
          </form.api.Subscribe>
        )}
        {role && canCopy ? (
          <Button
            variant="secondary"
            testId="role-copy"
            onPress={() => {
              setIsCopying(true);
            }}
          >
            {t('copy.action')}
          </Button>
        ) : null}
      </Stack>
      <UnsavedChangesGuard form={form.api} />
      {role && isCopying ? (
        <CopyRoleDialog
          role={role}
          onClose={() => {
            setIsCopying(false);
          }}
        />
      ) : null}
    </SchemaForm>
  );
}
