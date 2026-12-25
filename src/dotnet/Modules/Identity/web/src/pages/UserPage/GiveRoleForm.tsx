import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, Select, Stack } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(give.error);
  const schema = useMemo(() => giveRoleSchema(t, roles), [t, roles]);
  const form = useForm({
    defaultValues: { role: null as string | null, unitId: null as string | null },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      give.mutate(schema.parse(value), {
        onSuccess: () => {
          formApi.reset();
        },
      });
    },
  });
  return (
    <Form
      aria-label={t('give.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={give.error} testId="give-role-problem" />
          <FormErrorSummary form={form} title={t('give.title')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field
          name="role"
          listeners={{
            onChange: () => {
              form.setFieldValue('unitId', null);
            },
          }}
        >
          {(field) => (
            <Select
              {...bindField<string | null>(field, serverErrors)}
              isRequired
              label={t('roles.role')}
              description={t('give.consequence')}
              options={roles.map(({ role, name }) => ({ value: role, label: name }))}
              testId="give-role"
            />
          )}
        </form.Field>
        <form.Subscribe selector={(state) => state.values.role}>
          {(chosen) => {
            const role = roles.find((item) => item.role === chosen);
            return role?.isAssignableToUnits ? (
              <form.Field name="unitId" key={role.role}>
                {(field) => (
                  <UnitCombobox role={role} field={bindField<string | null>(field, serverErrors)} />
                )}
              </form.Field>
            ) : null;
          }}
        </form.Subscribe>
        <Stack direction="row">
          <Button type="submit" isPending={give.isPending} testId="give-role-submit">
            {t('give.submit')}
          </Button>
        </Stack>
      </Stack>
    </Form>
  );
}
