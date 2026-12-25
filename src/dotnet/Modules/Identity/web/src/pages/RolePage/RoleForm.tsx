import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  canSave,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
} from '@moderato-dev/shell';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useNavigate } from '@tanstack/react-router';
import { useMemo, useState } from 'react';
import {
  createRoleMutation,
  editRoleMutation,
  identityQueries,
  type PermissionItem,
  type RoleResponse,
} from '../../api/generated/identity/index.js';
import { CopyRoleDialog } from './CopyRoleDialog.js';
import { PermissionsTree } from './PermissionsTree.js';
import { roleSchema } from './roleSchema.js';

interface RoleFormProps {
  /** Without a role: a new own role. */
  role?: RoleResponse;
  permissions: readonly PermissionItem[];
  canSaveRole: boolean;
  canCopy: boolean;
}

export function RoleForm({ role, permissions, canSaveRole, canCopy }: RoleFormProps) {
  const { t } = useTranslation('identity');
  const navigate = useNavigate();
  const [isCopying, setIsCopying] = useState(false);
  const isReadOnly = role?.isStatic === true || !canSaveRole;
  const create = useApiMutation(createRoleMutation(), { invalidates: [identityQueries.all()] });
  const edit = useApiMutation(editRoleMutation(role?.role ?? '', role ? ifMatch(role) : {}), {
    invalidates: [identityQueries.all()],
  });
  const save = role ? edit : create;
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
      save.mutate(
        { name, description: description || null, permissions },
        {
          onSuccess: () => {
            form.reset(value);
            void navigate({ to: '/roles' });
          },
        },
      );
    },
  });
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
              {...bindField<string>(field)}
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
              {...bindField<string>(field)}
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
