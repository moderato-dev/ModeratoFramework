import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import { bindField, FormProblem, schemaValidation, useFieldErrors } from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(apply.error);
  const schema = useMemo(() => discountCodeSchema(t), [t]);
  const form = useForm({
    defaultValues: { code: '' },
    // The code is optional for the order: checked on apply only, never on leaving the field.
    ...schemaValidation(schema, { mode: 'submit' }),
    onSubmit: ({ value, formApi }) => {
      apply.mutate(schema.parse(value), {
        onSuccess: () => {
          formApi.reset();
        },
      });
    },
  });

  return (
    <Form
      aria-label={t('code.form')}
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={apply.error} testId="code-problem" />}
    >
      <Stack direction="row" align="end">
        <form.Field name="code">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              maxLength={discountCodeMaxLength}
              label={t('code.label')}
              description={t('code.description')}
              autoComplete="off"
              testId="discount-code"
            />
          )}
        </form.Field>
        <Button type="submit" variant="secondary" isPending={apply.isPending} testId="apply-code">
          {t('code.apply')}
        </Button>
      </Stack>
    </Form>
  );
}
