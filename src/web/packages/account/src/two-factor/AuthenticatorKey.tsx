import { useTranslation } from '@moderato-dev/i18n';
import { DescriptionList, QrCode, Stack, Text } from '@moderato-dev/ui-contracts/components';

/** The key as a QR code, and as text for who cannot scan. */
export function AuthenticatorKey({ value, uri }: { value: string; uri: string }) {
  const { t } = useTranslation('account');
  return (
    <Stack gap="md">
      <Text>{t('setUp.scan')}</Text>
      <QrCode testId="authenticator-qr" label={t('setUp.qrCode')} value={uri} />
      <DescriptionList
        testId="authenticator-key"
        items={[{ term: t('setUp.key'), description: value }]}
      />
    </Stack>
  );
}
