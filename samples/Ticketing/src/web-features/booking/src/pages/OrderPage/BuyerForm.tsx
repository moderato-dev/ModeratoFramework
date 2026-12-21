import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { applyServerErrors, bindField, errorSummaryOf, rules, useAuth } from '@moderato-dev/shell';
import {
  Alert,
  Button,
  Card,
  ErrorSummary,
  Form,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useState } from 'react';
import { getOrderQuery, requestCheckoutMutation } from '@ticketing/api/reservations';

const emailPattern = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

export function BuyerForm({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const { user } = useAuth();
  const checkout = useApiMutation(requestCheckoutMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const [failure, setFailure] = useState<string | undefined>();
  const nameRequired = rules.required(t('buyer.nameRequired'));
  const validEmail = ({ value }: { value: string }) =>
    rules.required(t('buyer.emailRequired'))({ value }) ??
    rules.pattern(emailPattern, t('buyer.emailInvalid'))({ value });
  const form = useForm({
    defaultValues: { buyerName: user.name, buyerEmail: user.email ?? '' },
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      try {
        await checkout.mutateAsync({
          buyerName: value.buyerName.trim(),
          buyerEmail: value.buyerEmail.trim(),
        });
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('buyer.failed')));
        }
      }
    },
  });
  const summary = (
    <form.Subscribe selector={(state) => state.submissionAttempts}>
      {() => <ErrorSummary title={t('buyer.problems')} errors={errorSummaryOf(form)} />}
    </form.Subscribe>
  );

  return (
    <Card title={t('buyer.title')} headingLevel={2}>
      <Form
        aria-label={t('buyer.title')}
        onSubmit={() => void form.handleSubmit()}
        summary={summary}
      >
        <Stack gap="md">
          {failure ? (
            <Alert tone="danger" live="assertive">
              {failure}
            </Alert>
          ) : null}
          <form.Field
            name="buyerName"
            validators={{ onSubmit: nameRequired, onBlur: nameRequired }}
          >
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('buyer.name')}
                isRequired
                maxLength={128}
                autoComplete="name"
                testId="buyer-name"
              />
            )}
          </form.Field>
          <form.Field name="buyerEmail" validators={{ onSubmit: validEmail }}>
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('buyer.email')}
                type="email"
                isRequired
                maxLength={256}
                autoComplete="email"
                testId="buyer-email"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={checkout.isPending} testId="checkout">
              {t('buyer.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
