import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';

export interface LoginCodeFormProps {
  email: string;
  isPending: boolean;
  onAnswer: (answer: { code: string } | { isNewCodeWanted: true }) => void;
}

/** The code of the mail to the known address. */
export function LoginCodeForm({ email, isPending, onAnswer }: LoginCodeFormProps) {
  const { t } = useTranslation('account');
  const [code, setCode] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  return (
    <Form
      aria-label={t('linkLogin.title')}
      onSubmit={() => {
        const typed = code.replaceAll(/\s/g, '');
        setIsMissing(typed === '');
        if (typed !== '') {
          onAnswer({ code: typed });
        }
      }}
    >
      <Text testId="code-text">{t('linkLogin.code', { email })}</Text>
      <TextField
        name="code"
        testId="code"
        label={t('linkLogin.codeLabel')}
        autoComplete="one-time-code"
        isRequired
        value={code}
        onChange={setCode}
        error={isMissing ? t('linkLogin.codeRequired') : undefined}
      />
      <Button type="submit" variant="primary" testId="code-submit" isPending={isPending}>
        {t('linkLogin.submit')}
      </Button>
      <Button
        variant="ghost"
        testId="new-code"
        onPress={() => {
          setCode('');
          onAnswer({ isNewCodeWanted: true });
        }}
      >
        {t('linkLogin.newCode')}
      </Button>
    </Form>
  );
}
