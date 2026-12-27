import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { SettingsForm } from '@moderato-dev/shell';
import { Checkbox, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { z } from 'zod/mini';
import {
  changeSignInRequirementsMutation,
  identityQueries,
  type RoleSignInRequirement,
} from '../../api/generated/identity/index.js';

const signInRequirementsSchema = z.object({ secondStepRoles: z.array(z.string()) });

interface SignInRequirementsFormProps {
  roles: readonly RoleSignInRequirement[];
}

/** What the app asks itself is checked and cannot be changed: an organisation only adds to it. */
export function SignInRequirementsForm({ roles }: SignInRequirementsFormProps) {
  const { t } = useTranslation('identity');
  const save = useApiMutation(changeSignInRequirementsMutation(), {
    invalidates: [identityQueries.all()],
  });

  return (
    <SettingsForm
      title={t('signInRequirements.title')}
      schema={signInRequirementsSchema}
      values={{
        secondStepRoles: roles.filter(({ hasSecondStep }) => hasSecondStep).map(({ role }) => role),
      }}
      origins={{}}
      save={save}
      testId="sign-in-requirements"
    >
      {(form) => (
        <>
          <Text tone="muted">{t('signInRequirements.help')}</Text>
          <form.api.Field name="secondStepRoles">
            {({ name: field, state, handleChange, handleBlur }) => (
              <Stack gap="sm">
                {roles.map(({ role, name, isFixed }) => (
                  <Checkbox
                    key={role}
                    name={field}
                    label={name}
                    {...(isFixed ? { description: t('signInRequirements.fixed') } : {})}
                    isDisabled={isFixed}
                    testId={`sign-in-requirement-${role}`}
                    isSelected={state.value.includes(role)}
                    onChange={(isSelected) => {
                      handleChange(
                        isSelected
                          ? [...state.value, role]
                          : state.value.filter((item) => item !== role),
                      );
                    }}
                    onBlur={handleBlur}
                  />
                ))}
              </Stack>
            )}
          </form.api.Field>
        </>
      )}
    </SettingsForm>
  );
}
