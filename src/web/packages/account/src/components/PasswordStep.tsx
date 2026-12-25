import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { AccountField } from './AccountField.js';

export interface PasswordStepProps {
  userName: string;
  isPending: boolean;
  /** Undefined: the app has no such page. */
  onForgot: (() => void) | undefined;
  onSubmit: (password: string) => void;
}

export function PasswordStep({ userName, isPending, onForgot, onSubmit }: PasswordStepProps) {
  const { t } = useTranslation('account');
  const [password, setPassword] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  return (
    <Form
      aria-label={t('password.title')}
      onSubmit={() => {
        setIsMissing(password === '');
        if (password !== '') {
          onSubmit(password);
        }
      }}
    >
      <AccountField userName={userName} />
      <TextField
        name="password"
        testId="password"
        type="password"
        label={t('password.password')}
        autoComplete="current-password"
        isRequired
        value={password}
        onChange={setPassword}
        error={isMissing ? t('password.required') : undefined}
      />
      <Button type="submit" variant="primary" testId="password-submit" isPending={isPending}>
        {t('password.submit')}
      </Button>
      {onForgot && (
        <Button variant="ghost" testId="forgot-password" onPress={onForgot}>
          {t('forgotPassword.link')}
        </Button>
      )}
    </Form>
  );
}
