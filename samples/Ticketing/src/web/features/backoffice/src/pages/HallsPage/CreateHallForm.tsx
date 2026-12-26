import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Card, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { emptyZone, useCreateHallForm } from './useCreateHallForm.js';
import { ZoneFields } from './ZoneFields.js';

export function CreateHallForm() {
  const { t } = useTranslation('backoffice');
  const { form, schema, create } = useCreateHallForm();
  const serverErrors = useFieldErrors(create.error);
  return (
    <Card title={t('hall.form')} headingLevel={2}>
      <Form
        aria-label={t('hall.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={<FormErrorSummary form={form} title={t('hall.form')} />}
      >
        <Stack gap="md">
          <FormProblem error={create.error} />
          <form.Field name="name">
            {(field) => (
              <TextField
                {...bindField<string>(field, serverErrors)}
                {...fieldConstraints(schema.shape.name)}
                label={t('hall.name')}
                testId="hall-name"
              />
            )}
          </form.Field>
          <form.Field name="zones" mode="array">
            {(zones) => (
              <Stack gap="lg">
                {zones.state.value.map((_, index) => (
                  <ZoneFields
                    key={index}
                    form={form}
                    index={index}
                    serverErrors={serverErrors}
                    onRemove={
                      zones.state.value.length > 1
                        ? () => {
                            zones.removeValue(index);
                            create.reset(); // the server's messages are by row number
                          }
                        : undefined
                    }
                  />
                ))}
                <Stack direction="row">
                  <Button
                    onPress={() => {
                      zones.pushValue(emptyZone);
                    }}
                    testId="hall-zone-add"
                  >
                    {t('hall.zone.add')}
                  </Button>
                </Stack>
              </Stack>
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={create.isPending} testId="create-hall">
              {t('hall.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
