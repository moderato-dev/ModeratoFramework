import { useTranslation } from '@moderato-dev/i18n';
import { bindField, FormProblem, schemaValidation, useFieldErrors } from '@moderato-dev/shell';
import {
  Button,
  DescriptionList,
  Form,
  QrCode,
  Stack,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { z } from 'zod/mini';
import type { NewAuthenticatorResponse } from '../../api/generated/identity/index.js';

interface AuthenticatorCodeFormProps {
  authenticator: NewAuthenticatorResponse;
  error: Error | null;
  isPending: boolean;
  onSubmit: (code: string) => void;
}

/** The key as a QR code and as text; the first code shows that the app has it. */
export function AuthenticatorCodeForm({
  authenticator,
  error,
  isPending,
  onSubmit,
}: AuthenticatorCodeFormProps) {
  const { t } = useTranslation('identity');
  const serverErrors = useFieldErrors(error);
  const schema = z.object({
    code: z.string().check(z.trim(), z.minLength(1, t('authenticator.codeRequired'))),
  });
  const form = useForm({
    defaultValues: { code: '' },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      onSubmit(schema.parse(value).code);
    },
  });
  return (
    <Form
      aria-label={t('authenticator.setUp')}
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={error} testId="authenticator-problem" />}
    >
      <Text>{t('authenticator.scan')}</Text>
      <QrCode
        testId="authenticator-qr"
        label={t('authenticator.qrCode')}
        value={authenticator.uri}
      />
      <DescriptionList
        testId="authenticator-key"
        items={[{ term: t('authenticator.key'), description: authenticator.key }]}
      />
      <form.Field name="code">
        {(field) => (
          <TextField
            {...bindField<string>(field, serverErrors)}
            isRequired
            autoComplete="one-time-code"
            label={t('authenticator.code')}
            testId="authenticator-code"
          />
        )}
      </form.Field>
      <Stack direction="row">
        <Button type="submit" variant="primary" isPending={isPending} testId="authenticator-save">
          {t('authenticator.turnOn')}
        </Button>
      </Stack>
    </Form>
  );
}
