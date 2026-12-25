import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useState, type ReactNode } from 'react';
import { refusalTexts, ruleTexts, type PasswordRules } from '../passwordRules.js';
import type { SignInProblem } from '../request.js';

export interface NewPasswordFormProps {
  title: string;
  submitText: string;
  rules: PasswordRules | undefined;
  /** Why the server refused the last password; undefined for another problem. */
  refusal: SignInProblem | undefined;
  isPending: boolean;
  onSubmit: (password: string) => void;
  /** Above the fields. */
  children?: ReactNode;
}

/** A new password, typed twice. */
export function NewPasswordForm({
  title,
  submitText,
  rules,
  refusal,
  isPending,
  onSubmit,
  children,
}: NewPasswordFormProps) {
  const { t } = useTranslation('account');
  const [password, setPassword] = useState('');
  const [repeated, setRepeated] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  const [isDifferent, setIsDifferent] = useState(false);
  const refused = refusal && refusalTexts(t, rules, refusal).join(' ');
  return (
    <Form
      aria-label={title}
      onSubmit={() => {
        setIsMissing(password === '');
        setIsDifferent(password !== repeated);
        if (password !== '' && password === repeated) {
          onSubmit(password);
        }
      }}
    >
      {children}
      <TextField
        name="new-password"
        testId="new-password"
        type="password"
        label={t('changePassword.new')}
        description={rules && ruleTexts(t, rules).join(' ')}
        autoComplete="new-password"
        isRequired
        value={password}
        onChange={setPassword}
        error={isMissing ? t('changePassword.required') : refused}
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
        {submitText}
      </Button>
    </Form>
  );
}
