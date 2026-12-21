import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { applyServerErrors, bindField, rules } from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useState } from 'react';
import { applyDiscountCodeMutation, getOrderQuery } from '@ticketing/api/reservations';

const codePattern = /^[A-Za-z0-9-]+$/;

export function DiscountCodeForm({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const apply = useApiMutation(applyDiscountCodeMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const [codeError, setCodeError] = useState<string | undefined>();
  const validCode = ({ value }: { value: string }) =>
    rules.required(t('code.required'))({ value }) ??
    rules.pattern(codePattern, t('code.invalid'))({ value });
  const form = useForm({
    defaultValues: { code: '' },
    onSubmit: async ({ value, formApi }) => {
      setCodeError(undefined);
      try {
        await apply.mutateAsync({ code: value.code.trim() });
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
        <form.Field name="code" validators={{ onSubmit: validCode }}>
          {(field) => {
            const bound = bindField<string>(field);
            return (
              <TextField
                {...bound}
                label={t('code.label')}
                description={t('code.description')}
                maxLength={32}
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
