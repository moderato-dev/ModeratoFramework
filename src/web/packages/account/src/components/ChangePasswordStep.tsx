import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { refusalTexts, ruleTexts, type PasswordRules } from '../passwordRules.js';
import type { SignInStepProps } from '../step.js';
import { AccountField } from './AccountField.js';

/** After a one-time password: the user chooses an own one before there is a session. */
export function ChangePasswordStep({ state, problem, isPending, onComplete }: SignInStepProps) {
  const { t } = useTranslation('account');
  const [password, setPassword] = useState('');
  const [repeated, setRepeated] = useState('');
  const [isDifferent, setIsDifferent] = useState(false);
  const rules = state.data as PasswordRules;
  const refusal =
    problem?.code === 'bff.password-refused'
      ? refusalTexts(t, rules, problem).join(' ')
      : undefined;
  return (
    <Form
      aria-label={t('changePassword.title')}
      onSubmit={() => {
        setIsDifferent(password !== repeated);
        if (password === repeated) {
          onComplete({ newPassword: password });
        }
      }}
    >
      <Text>{t('changePassword.body')}</Text>
      <AccountField userName={state.userName ?? ''} />
      <TextField
        name="new-password"
        testId="new-password"
        type="password"
        label={t('changePassword.new')}
        description={ruleTexts(t, rules).join(' ')}
        autoComplete="new-password"
        isRequired
        value={password}
        onChange={setPassword}
        error={refusal}
      />
      <TextField
        name="repeat-password"
        testId="repeat-password"
        type="password"
        label={t('changePassword.repeat')}
        autoComplete="new-password"
        isRequired
        value={repeated}
        onChange={setRepeated}
        error={isDifferent ? t('changePassword.different') : undefined}
      />
      <Button type="submit" variant="primary" testId="change-password" isPending={isPending}>
        {t('changePassword.submit')}
      </Button>
    </Form>
  );
}
