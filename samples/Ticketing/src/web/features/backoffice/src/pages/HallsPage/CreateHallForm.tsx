import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm } from '@moderato-dev/shell';
import { Button, Card, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { emptyZone, useCreateHallForm } from './useCreateHallForm.js';
import { ZoneFields } from './ZoneFields.js';

export function CreateHallForm() {
  const { t } = useTranslation('backoffice');
  const { form, create } = useCreateHallForm();
  return (
    <Card title={t('hall.form')} headingLevel={2}>
      <SchemaForm of={form} title={t('hall.form')} problemsTitle={t('hall.form')}>
        <FormField of={form} as={TextField} name="name" label={t('hall.name')} testId="hall-name" />
        <form.api.Field name="zones" mode="array">
          {(zones) => (
            <Stack gap="lg">
              {zones.state.value.map((_, index) => (
                <ZoneFields
                  key={index}
                  form={form}
                  index={index}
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
        </form.api.Field>
        <Stack direction="row">
          <Button type="submit" isPending={create.isPending} testId="create-hall">
            {t('hall.submit')}
          </Button>
        </Stack>
      </SchemaForm>
    </Card>
  );
}
