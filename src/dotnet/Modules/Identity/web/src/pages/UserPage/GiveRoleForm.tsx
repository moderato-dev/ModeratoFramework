import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Select, Stack } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import {
  assignRole,
  identityQueries,
  type AssignableRoleItem,
} from '../../api/generated/identity/index.js';
import { giveRoleSchema } from './giveRoleSchema.js';
import { UnitCombobox } from '../../components/UnitCombobox.js';

interface GiveRoleFormProps {
  userId: string;
  roles: readonly AssignableRoleItem[];
}

export function GiveRoleForm({ userId, roles }: GiveRoleFormProps) {
  const { t } = useTranslation('identity');
  const give = useApiMutation(
    ({ role, unitId }: { role: string; unitId: string | null }, init) =>
      assignRole(userId, role, unitId ? { unitId } : undefined, init),
    { invalidates: [identityQueries.all()] },
  );
  const schema = useMemo(() => giveRoleSchema(t, roles), [t, roles]);
  const form = useSchemaForm({
    schema,
    defaultValues: { role: null as string | null, unitId: null as string | null },
    error: give.error,
    onSubmit: (role) => {
      give.mutate(role, {
        onSuccess: () => {
          form.api.reset();
        },
      });
    },
  });
  return (
    <SchemaForm
      of={form}
      title={t('give.title')}
      problemsTitle={t('give.title')}
      testId="give-role"
    >
      <form.api.Field
        name="role"
        listeners={{
          onChange: () => {
            form.api.setFieldValue('unitId', null);
          },
        }}
      >
        {(field) => (
          <Select
            {...bindField<string | null>(field, form.serverErrors)}
            isRequired
            label={t('roles.role')}
            description={t('give.consequence')}
            options={roles.map(({ role, name }) => ({ value: role, label: name }))}
            testId="give-role"
          />
        )}
      </form.api.Field>
      <form.api.Subscribe selector={(state) => state.values.role}>
        {(chosen) => {
          const role = roles.find((item) => item.role === chosen);
          return role?.isAssignableToUnits ? (
            <FormField of={form} as={UnitCombobox} name="unitId" key={role.role} role={role} />
          ) : null;
        }}
      </form.api.Subscribe>
      <Stack direction="row">
        <Button type="submit" isPending={give.isPending} testId="give-role-submit">
          {t('give.submit')}
        </Button>
      </Stack>
    </SchemaForm>
  );
}
