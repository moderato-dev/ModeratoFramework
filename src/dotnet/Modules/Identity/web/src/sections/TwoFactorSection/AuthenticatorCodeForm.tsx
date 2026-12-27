import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import {
  Button,
  DescriptionList,
  QrCode,
  Stack,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';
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
  const schema = z.object({
    code: z.string().check(z.trim(), z.minLength(1, t('authenticator.codeRequired'))),
  });
  const form = useSchemaForm({
    schema,
    defaultValues: { code: '' },
    error: error,
    onSubmit: ({ code }) => {
      onSubmit(code);
    },
  });
  return (
    <SchemaForm of={form} title={t('authenticator.setUp')} testId="authenticator">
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
      <FormField
        of={form}
        as={TextField}
        name="code"
        autoComplete="one-time-code"
        label={t('authenticator.code')}
        testId="authenticator-code"
      />
      <Stack direction="row">
        <Button type="submit" variant="primary" isPending={isPending} testId="authenticator-save">
          {t('authenticator.turnOn')}
        </Button>
      </Stack>
    </SchemaForm>
  );
}
