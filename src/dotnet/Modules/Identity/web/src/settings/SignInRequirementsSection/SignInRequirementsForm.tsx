import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, FormProblem, UnsavedChangesGuard } from '@moderato-dev/shell';
import { Button, Checkbox, Form, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import {
  changeSignInRequirementsMutation,
  identityQueries,
  type RoleSignInRequirement,
} from '../../api/generated/identity/index.js';

interface SignInRequirementsFormProps {
  roles: readonly RoleSignInRequirement[];
}

/** What the app asks itself is checked and cannot be changed: an organisation only adds to it. */
export function SignInRequirementsForm({ roles }: SignInRequirementsFormProps) {
  const { t } = useTranslation('identity');
  const save = useApiMutation(changeSignInRequirementsMutation(), {
    invalidates: [identityQueries.all()],
  });
  const form = useForm({
    defaultValues: {
      secondStepRoles: roles.filter(({ hasSecondStep }) => hasSecondStep).map(({ role }) => role),
    },
    onSubmit: ({ value }) => {
      save.mutate(value, {
        onSuccess: () => {
          form.reset();
        },
      });
    },
  });

  return (
    <Form
      aria-label={t('signInRequirements.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={save.error} testId="sign-in-requirements-problem" />}
    >
      <Stack gap="md">
        <Text tone="muted">{t('signInRequirements.help')}</Text>
        <form.Field name="secondStepRoles">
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
        </form.Field>
        <form.Subscribe selector={(state) => state}>
          {() => (
            <Stack direction="row">
              <Button
                type="submit"
                isDisabled={!canSave(form)}
                isPending={save.isPending}
                testId="sign-in-requirements-save"
              >
                {t('signInRequirements.save')}
              </Button>
            </Stack>
          )}
        </form.Subscribe>
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
