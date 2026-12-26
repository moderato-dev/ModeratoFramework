import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Button, Grid, Stack, Text } from '@moderato-dev/ui-contracts/components';

interface RecoveryCodesProps {
  codes: readonly string[];
  onClose: () => void;
}

/** Shown this once: the server keeps only their hashes. */
export function RecoveryCodes({ codes, onClose }: RecoveryCodesProps) {
  const { t } = useTranslation('identity');
  return (
    <Stack gap="md">
      <Alert tone="warning">{t('recoveryCodes.keep')}</Alert>
      <Grid testId="recovery-codes">
        {codes.map((code) => (
          <Text key={code} weight="bold">
            {code}
          </Text>
        ))}
      </Grid>
      <Stack direction="row">
        <Button variant="primary" testId="recovery-codes-close" onPress={onClose}>
          {t('recoveryCodes.kept')}
        </Button>
      </Stack>
    </Stack>
  );
}
