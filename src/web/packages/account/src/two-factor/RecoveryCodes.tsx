import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Grid, Stack, Text } from '@moderato-dev/ui-contracts/components';

/** Shown this once: the app keeps only their hashes. */
export function RecoveryCodes({ codes }: { codes: readonly string[] }) {
  const { t } = useTranslation('account');
  return (
    <Stack gap="md">
      <Alert tone="warning">{t('recoveryCodes.body')}</Alert>
      <Grid testId="recovery-codes">
        {codes.map((code) => (
          <Text key={code} weight="bold">
            {code}
          </Text>
        ))}
      </Grid>
    </Stack>
  );
}
