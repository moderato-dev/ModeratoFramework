import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  canSave,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => roleSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      name: role?.name ?? '',
      description: role?.description ?? '',
      permissions: role?.permissions ?? ([] as string[]),
    },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      const { name, description, permissions } = schema.parse(value);
      save.mutate({ name, description: description || null, permissions });
    },
  });
  useEffect(() => {
    resetForm.current = () => {
      form.reset(form.state.values);
    };
  }, [form]);
  return (
    <Form
      aria-label={role?.name ?? t('role.new')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="role-problem" />
          <FormErrorSummary form={form} title={t('role.title')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field name="name">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              isRequired
              isReadOnly={isReadOnly}
              label={t('role.name')}
              testId="role-name"
            />
          )}
        </form.Field>
        <form.Field name="description">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              rows={3}
              isReadOnly={isReadOnly}
              label={t('role.description')}
              testId="role-description"
            />
          )}
        </form.Field>
        <Text tone="muted">
          {t(isReadOnly ? 'role.permissionsReadOnly' : 'role.permissionsHint')}
        </Text>
        <form.Field name="permissions">
          {(field) => (
            <PermissionsTree
              permissions={permissions}
              selected={field.state.value}
              isReadOnly={isReadOnly}
              onChange={field.handleChange}
            />
          )}
        </form.Field>
        <Stack direction="row">
          {isReadOnly ? null : (
            <form.Subscribe selector={(state) => state}>
              {() => (
                <Button
                  type="submit"
                  isDisabled={!canSave(form)}
                  isPending={save.isPending}
                  testId="role-save"
                >
                  {t('save')}
                </Button>
              )}
            </form.Subscribe>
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
      </Stack>
      <UnsavedChangesGuard form={form} />
      {role && isCopying ? (
        <CopyRoleDialog
          role={role}
          onClose={() => {
            setIsCopying(false);
          }}
        />
      ) : null}
    </Form>
  );
}
