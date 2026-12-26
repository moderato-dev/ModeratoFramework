import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';

const maxCodeLength = 40;

export interface CodeFormProps {
  title: string;
  /** Where the code comes from. */
  help: string;
  label: string;
  isPending: boolean;
  onSubmit: (code: string) => void;
}

/** One code: of the authenticator app, a recovery code or a reset code. */
export function CodeForm({ title, help, label, isPending, onSubmit }: CodeFormProps) {
  const { t } = useTranslation('account');
  const [code, setCode] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  return (
    <Form
      aria-label={title}
      onSubmit={() => {
        const typed = code.trim();
        setIsMissing(typed === '');
        if (typed !== '') {
          onSubmit(typed);
        }
      }}
    >
      <Text>{help}</Text>
      <TextField
        name="code"
        testId="code"
        label={label}
        autoComplete="one-time-code"
        maxLength={maxCodeLength}
        isRequired
        value={code}
        onChange={setCode}
        error={isMissing ? t('twoFactor.required') : undefined}
      />
      <Button type="submit" variant="primary" testId="code-submit" isPending={isPending}>
        {t('twoFactor.submit')}
      </Button>
    </Form>
  );
}
