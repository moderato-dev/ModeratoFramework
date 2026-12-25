import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormProblem, schemaValidation, useFieldErrors } from '@moderato-dev/shell';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import {
  identityQueries,
  inviteUserMutation,
  type InvitationChoicesResponse,
} from '../../api/generated/identity/index.js';
import { UnitCombobox } from '../../components/UnitCombobox.js';
import { inviteSchema } from './inviteSchema.js';
import { RoleCheckboxes } from './RoleCheckboxes.js';

interface InviteFormProps {
  choices: InvitationChoicesResponse;
  onDone: () => void;
}

export function InviteForm({ choices, onDone }: InviteFormProps) {
  const { t } = useTranslation('identity');
  const invite = useApiMutation(inviteUserMutation(), { invalidates: [identityQueries.all()] });
  const serverErrors = useFieldErrors(invite.error);
  const schema = useMemo(() => inviteSchema(t, choices), [t, choices]);
  const form = useForm({
    defaultValues: { email: '', roles: [] as string[], unitId: null as string | null },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      invite.mutate(schema.parse(value), { onSuccess: onDone });
    },
  });
  return (
    <Form
      aria-label={t('invite.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={invite.error} testId="invite-problem" />}
    >
      <Stack gap="md">
        <Text tone="muted">{t('invite.help')}</Text>
        <form.Field name="email">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              isRequired
              type="email"
              label={t('invitations.email')}
              testId="invite-email"
            />
          )}
        </form.Field>
        <form.Field
          name="roles"
          listeners={{
            onChange: () => {
              form.setFieldValue('unitId', null);
            },
          }}
        >
          {(field) => <RoleCheckboxes roles={choices.roles} field={bindField<string[]>(field)} />}
        </form.Field>
        <form.Subscribe selector={(state) => state.values.roles}>
          {(chosen) => {
            const roles = choices.roles.filter(({ role }) => chosen.includes(role));
            const [first] = roles;
            if (!first || !roles.every((role) => role.isAssignableToUnits)) {
              return null;
            }
            const isAssignable = choices.isEverywhere && roles.every((role) => role.isAssignable);
            return (
              <form.Field name="unitId" key={chosen.join()}>
                {(field) => (
                  <UnitCombobox
                    role={{ ...first, isAssignable }}
                    field={bindField<string | null>(field)}
                  />
                )}
              </form.Field>
            );
          }}
        </form.Subscribe>
        <Stack direction="row">
          <Button
            type="submit"
            variant="primary"
            isPending={invite.isPending}
            testId="invite-submit"
          >
            {t('invite.submit')}
          </Button>
        </Stack>
      </Stack>
    </Form>
  );
}
