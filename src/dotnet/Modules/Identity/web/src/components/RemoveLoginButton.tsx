import { useTranslation } from '@moderato-dev/i18n';
import { Button } from '@moderato-dev/ui-contracts/components';

interface RemoveLoginButtonProps {
  login: { loginId: string; name: string };
  onPress: () => void;
}

/** In a row of a table with logins. */
export function RemoveLoginButton({ login, onPress }: RemoveLoginButtonProps) {
  const { t } = useTranslation('identity');
  return (
    <Button
      size="sm"
      variant="danger"
      testId={`remove-login-${login.loginId}`}
      aria-label={t('login.removeNamed', { name: login.name })}
      onPress={onPress}
    >
      {t('login.remove')}
    </Button>
  );
}
