import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import {
  Button,
  Card,
  DateField,
  NumberField,
  Select,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import { createDiscountCodeMutation, reservationsQueries } from '@ticketing/api/reservations';
import { performancesOnSale } from '../../queries.js';
import { createCodeSchema, percentageMax } from './createCodeSchema.js';

export function CreateDiscountCodeForm() {
  const { t } = useTranslation('backoffice');
  const { data: performances } = useQuery({ ...performancesOnSale, throwOnError: false });
  const create = useApiMutation(createDiscountCodeMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const schema = useMemo(() => createCodeSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: {
      code: '',
      percentage: null as number | null,
      performanceId: null as string | null,
      validFrom: null as string | null,
      validUntil: null as string | null,
      maxRedemptions: null as number | null,
    },
    error: create.error,
    onSubmit: (code) => {
      create.mutate(
        {
          ...code,
          validFrom: new Date(`${code.validFrom}T00:00`).toISOString(),
          validUntil: new Date(`${code.validUntil}T23:59`).toISOString(),
        },
        {
          onSuccess: () => {
            form.api.reset();
          },
        },
      );
    },
  });
  return (
    <Card title={t('code.form')} headingLevel={2}>
      <SchemaForm of={form} title={t('code.form')} problemsTitle={t('code.form')}>
        <FormField
          of={form}
          as={TextField}
          name="code"
          label={t('code.code')}
          autoComplete="off"
          testId="code-code"
        />
        <FormField
          of={form}
          as={NumberField}
          name="percentage"
          label={t('code.percentage')}
          minValue={1}
          maxValue={percentageMax}
          step={1}
          testId="code-percentage"
        />
        <FormField
          of={form}
          as={Select}
          name="performanceId"
          label={t('code.performance')}
          placeholder={t('codes.everyPerformance')}
          options={(performances?.items ?? []).map((p) => ({
            value: p.performanceId,
            label: t('code.performance.option', { title: p.title, when: new Date(p.startsAt) }),
          }))}
          testId="code-performance"
        />
        <FormField
          of={form}
          as={DateField}
          name="validFrom"
          label={t('code.validFrom')}
          testId="code-from"
        />
        <FormField
          of={form}
          as={DateField}
          name="validUntil"
          label={t('code.validUntil')}
          testId="code-until"
        />
        <FormField
          of={form}
          as={NumberField}
          name="maxRedemptions"
          label={t('code.maxRedemptions')}
          minValue={1}
          step={1}
          testId="code-max"
        />
        <Stack direction="row">
          <Button type="submit" isPending={create.isPending} testId="create-code">
            {t('code.submit')}
          </Button>
        </Stack>
      </SchemaForm>
    </Card>
  );
}
