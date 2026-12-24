import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Badge, DescriptionList, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { ConsentQuestion } from './questions.js';

export type ApplicationCardProps = Pick<ConsentQuestion, 'application' | 'userName' | 'tenant'>;

const ownComputer = ['localhost', '127.0.0.1', '[::1]', '::1'];

/** Who asks, for which account, and where the answer goes. */
export function ApplicationCard({ application, userName, tenant }: ApplicationCardProps) {
  const { t } = useTranslation('account');
  const { name, publishedBy, redirectHost, isVerified } = application;
  const goesTo =
    redirectHost !== null && ownComputer.includes(redirectHost)
      ? t('consent.thisComputer', { host: redirectHost })
      : redirectHost;
  return (
    <Stack gap="md">
      <Stack direction="row" gap="sm" align="center" wrap>
        <Text weight="bold" size="lg" testId="application-name">
          {name}
        </Text>
        {!isVerified && (
          <Badge tone="warning" testId="not-verified">
            {t('consent.notVerified')}
          </Badge>
        )}
      </Stack>
      {!isVerified && (
        <Alert tone="warning" live="off">
          {t('consent.notVerifiedHelp')}
        </Alert>
      )}
      <DescriptionList
        testId="application-facts"
        items={[
          ...(publishedBy ? [{ term: t('consent.publishedBy'), description: publishedBy }] : []),
          ...(goesTo ? [{ term: t('consent.goesTo'), description: goesTo }] : []),
          { term: t('account'), description: userName },
          ...(tenant ? [{ term: t('consent.tenant'), description: tenant }] : []),
        ]}
      />
    </Stack>
  );
}
