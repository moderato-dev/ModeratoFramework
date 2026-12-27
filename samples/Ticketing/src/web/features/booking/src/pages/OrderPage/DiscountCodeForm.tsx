import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import { z } from 'zod/mini';
import { applyDiscountCodeMutation, getOrderQuery } from '@ticketing/api/reservations';
import { discountCodeMaxLength, discountCodePattern } from '@ticketing/shared';

const discountCodeSchema = (t: Translation<'booking'>['t']) =>
  z.object({
    code: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('code.required')),
        z.maxLength(discountCodeMaxLength, t('form.tooLong', { max: discountCodeMaxLength })),
        z.regex(discountCodePattern, t('code.invalid')),
      ),
  });

export function DiscountCodeForm({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const apply = useApiMutation(applyDiscountCodeMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const schema = useMemo(() => discountCodeSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    // The code is optional for the order: checked on apply only, never on leaving the field.
    mode: 'submit',
    defaultValues: { code: '' },
    error: apply.error,
    onSubmit: (code) => {
      apply.mutate(code, {
        onSuccess: () => {
          form.api.reset();
        },
      });
    },
  });

  return (
    <SchemaForm of={form} title={t('code.form')} testId="code">
      <Stack direction="row" align="end">
        <FormField
          of={form}
          as={TextField}
          name="code"
          isRequired={false}
          label={t('code.label')}
          description={t('code.description')}
          autoComplete="off"
          testId="discount-code"
        />
        <Button type="submit" variant="secondary" isPending={apply.isPending} testId="apply-code">
          {t('code.apply')}
        </Button>
      </Stack>
    </SchemaForm>
  );
}
