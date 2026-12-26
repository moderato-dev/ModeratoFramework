import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import {
  Button,
  Card,
  DateField,
  Form,
  NumberField,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import { createDiscountCodeMutation, reservationsQueries } from '@ticketing/api/reservations';
import { createCodeSchema, percentageMax } from './createCodeSchema.js';
import { PerformanceSelect } from './PerformanceSelect.js';

export function CreateDiscountCodeForm() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createDiscountCodeMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const serverErrors = useFieldErrors(create.error);
  const schema = useMemo(() => createCodeSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      code: '',
      percentage: null as number | null,
      performanceId: null as string | null,
      validFrom: null as string | null,
      validUntil: null as string | null,
      maxRedemptions: null as number | null,
    },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      const valid = schema.parse(value);
      create.mutate(
        {
          ...valid,
          validFrom: new Date(`${valid.validFrom}T00:00`).toISOString(),
          validUntil: new Date(`${valid.validUntil}T23:59`).toISOString(),
        },
        {
          onSuccess: () => {
            formApi.reset();
          },
        },
      );
    },
  });
  return (
    <Card title={t('code.form')} headingLevel={2}>
      <Form
        aria-label={t('code.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={<FormErrorSummary form={form} title={t('code.form')} />}
      >
        <Stack gap="md">
          <FormProblem error={create.error} />
          <form.Field name="code">
            {(field) => (
              <TextField
                {...bindField<string>(field, serverErrors)}
                {...fieldConstraints(schema.shape.code)}
                label={t('code.code')}
                autoComplete="off"
                testId="code-code"
              />
            )}
          </form.Field>
          <form.Field name="percentage">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.percentage)}
                label={t('code.percentage')}
                minValue={1}
                maxValue={percentageMax}
                step={1}
                testId="code-percentage"
              />
            )}
          </form.Field>
          <form.Field name="performanceId">
            {(field) => (
              <PerformanceSelect
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.performanceId)}
              />
            )}
          </form.Field>
          <form.Field name="validFrom">
            {(field) => (
              <DateField
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.validFrom)}
                label={t('code.validFrom')}
                testId="code-from"
              />
            )}
          </form.Field>
          <form.Field name="validUntil">
            {(field) => (
              <DateField
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.validUntil)}
                label={t('code.validUntil')}
                testId="code-until"
              />
            )}
          </form.Field>
          <form.Field name="maxRedemptions">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.maxRedemptions)}
                label={t('code.maxRedemptions')}
                minValue={1}
                step={1}
                testId="code-max"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={create.isPending} testId="create-code">
              {t('code.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
