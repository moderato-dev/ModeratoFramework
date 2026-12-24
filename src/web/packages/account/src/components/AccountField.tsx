import { useTranslation } from '@moderato-dev/i18n';
import { TextField } from '@moderato-dev/ui-contracts/components';

export interface AccountFieldProps {
  userName: string;
}

/** Who signs in, as a field: a password manager needs it next to the password. */
export function AccountField({ userName }: AccountFieldProps) {
  const { t } = useTranslation('account');
  return (
    <TextField
      name="username"
      testId="account"
      label={t('account')}
      autoComplete="username"
      isReadOnly
      value={userName}
      onChange={() => undefined}
    />
  );
}
