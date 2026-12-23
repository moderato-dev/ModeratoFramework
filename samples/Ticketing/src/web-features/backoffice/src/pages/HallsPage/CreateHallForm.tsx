import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  errorSummaryOf,
  fieldConstraints,
  FormProblem,
  schemaValidation,
} from '@moderato-dev/shell';
import {
  Button,
  Card,
  ErrorSummary,
  Form,
  NumberField,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import { catalogQueries, createHallMutation } from '@ticketing/api/catalog';
import { createHallSchema, rowsMax, seatsPerRowMax } from './createHallSchema.js';
import { zoneOf } from './zoneOf.js';

export function CreateHallForm() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createHallMutation(), { invalidates: [catalogQueries.all()] });
  const schema = useMemo(() => createHallSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      name: '',
      zone: '',
      rows: null as number | null,
      seatsPerRow: null as number | null,
    },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      const hall = schema.parse(value);
      create.mutate(
        { name: hall.name, zones: [zoneOf(hall.zone, hall.rows, hall.seatsPerRow)] },
        {
          onSuccess: () => {
            formApi.reset();
          },
        },
      );
    },
  });
  return (
    <Card title={t('hall.form')} headingLevel={2}>
      <Form
        aria-label={t('hall.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(s) => s.submissionAttempts}>
            {() => <ErrorSummary title={t('hall.form')} errors={errorSummaryOf(form)} />}
          </form.Subscribe>
        }
      >
        <Stack gap="md">
          <FormProblem error={create.error} />
          <form.Field name="name">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.name)}
                label={t('hall.name')}
                testId="hall-name"
              />
            )}
          </form.Field>
          <form.Field name="zone">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.zone)}
                label={t('hall.zone')}
                testId="hall-zone"
              />
            )}
          </form.Field>
          <form.Field name="rows">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.rows)}
                label={t('hall.rows')}
                minValue={1}
                maxValue={rowsMax}
                step={1}
                testId="hall-rows"
              />
            )}
          </form.Field>
          <form.Field name="seatsPerRow">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.seatsPerRow)}
                label={t('hall.seatsPerRow')}
                minValue={1}
                maxValue={seatsPerRowMax}
                step={1}
                testId="hall-seats"
              />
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
