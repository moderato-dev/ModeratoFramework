import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import { applyServerErrors, bindField, schemaValidation } from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useMemo, useState } from 'react';
import { z } from 'zod/mini';
import { applyDiscountCodeMutation, getOrderQuery } from '@ticketing/api/reservations';

const codeMaxLength = 32;
const codePattern = /^[A-Za-z0-9-]+$/;

const discountCodeSchema = (t: Translation<'booking'>['t']) =>
  z.object({
    code: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('code.required')),
        z.maxLength(codeMaxLength, t('form.tooLong', { max: codeMaxLength })),
        z.regex(codePattern, t('code.invalid')),
      ),
  });

export function DiscountCodeForm({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const apply = useApiMutation(applyDiscountCodeMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const [codeError, setCodeError] = useState<string | undefined>();
  const schema = useMemo(() => discountCodeSchema(t), [t]);
  const form = useForm({
    defaultValues: { code: '' },
    // The code is optional for the order: checked on apply only, never on leaving the field.
    ...schemaValidation(schema, { mode: 'submit' }),
    onSubmit: async ({ value, formApi }) => {
      setCodeError(undefined);
      try {
        await apply.mutateAsync(schema.parse(value));
        formApi.reset();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setCodeError(problemText(error, t('code.failed')));
        }
      }
    },
  });

  return (
    <Form aria-label={t('code.form')} onSubmit={() => void form.handleSubmit()}>
      <Stack direction="row" align="end">
        <form.Field name="code">
          {(field) => {
            const bound = bindField<string>(field);
            return (
              <TextField
                {...bound}
                maxLength={codeMaxLength}
                label={t('code.label')}
                description={t('code.description')}
                pattern="[A-Za-z0-9\-]+"
                autoComplete="off"
                testId="discount-code"
                error={codeError ?? bound.error}
                onChange={(value) => {
                  setCodeError(undefined);
                  bound.onChange(value);
                }}
              />
            );
          }}
        </form.Field>
        <Button type="submit" variant="secondary" isPending={apply.isPending} testId="apply-code">
          {t('code.apply')}
        </Button>
      </Stack>
    </Form>
  );
}
