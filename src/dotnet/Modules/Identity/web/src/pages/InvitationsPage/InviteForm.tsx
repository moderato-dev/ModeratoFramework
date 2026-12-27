import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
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
  const schema = useMemo(() => inviteSchema(t, choices), [t, choices]);
  const form = useSchemaForm({
    schema,
    defaultValues: { email: '', roles: [] as string[], unitId: null as string | null },
    error: invite.error,
    onSubmit: (invitation) => {
      invite.mutate(invitation, { onSuccess: onDone });
    },
  });
  return (
    <SchemaForm of={form} title={t('invite.title')} testId="invite">
      <Text tone="muted">{t('invite.help')}</Text>
      <FormField
        of={form}
        as={TextField}
        name="email"
        type="email"
        label={t('invitations.email')}
        testId="invite-email"
      />
      <form.api.Field
        name="roles"
        listeners={{
          onChange: () => {
            form.api.setFieldValue('unitId', null);
          },
        }}
      >
        {(field) => (
          <RoleCheckboxes
            roles={choices.roles}
            field={bindField<string[]>(field, form.serverErrors)}
          />
        )}
      </form.api.Field>
      <form.api.Subscribe selector={(state) => state.values.roles}>
        {(chosen) => {
          const roles = choices.roles.filter(({ role }) => chosen.includes(role));
          const [first] = roles;
          if (!first || !roles.every((role) => role.isAssignableToUnits)) {
            return null;
          }
          const isAssignable = choices.isEverywhere && roles.every((role) => role.isAssignable);
          return (
            <FormField
              of={form}
              as={UnitCombobox}
              name="unitId"
              key={chosen.join()}
              role={{ ...first, isAssignable }}
            />
          );
        }}
      </form.api.Subscribe>
      <Stack direction="row">
        <Button type="submit" variant="primary" isPending={invite.isPending} testId="invite-submit">
          {t('invite.submit')}
        </Button>
      </Stack>
    </SchemaForm>
  );
}
