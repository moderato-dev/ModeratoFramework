import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getSignInRequirementsQuery } from '../../api/generated/identity/index.js';
import { SignInRequirementsForm } from './SignInRequirementsForm.js';

export function SignInRequirementsSection() {
  const { t } = useTranslation('identity');
  const { data } = useQuery(getSignInRequirementsQuery());
  return (
    <Card title={t('signInRequirements.title')} headingLevel={2}>
      {data ? (
        <SignInRequirementsForm roles={data.roles} />
      ) : (
        <Spinner label={t('signInRequirements.loading')} />
      )}
    </Card>
  );
}
