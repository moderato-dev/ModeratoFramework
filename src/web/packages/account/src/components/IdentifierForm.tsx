import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';

export interface IdentifierFormProps {
  isPending: boolean;
  onSubmit: (userName: string) => void;
}

/** The first page asks only who the user is. */
export function IdentifierForm({ isPending, onSubmit }: IdentifierFormProps) {
  const { t } = useTranslation('account');
  const [userName, setUserName] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  return (
    <Form
      aria-label={t('identifier.title')}
      onSubmit={() => {
        setIsMissing(userName.trim() === '');
        if (userName.trim() !== '') {
          onSubmit(userName.trim());
        }
      }}
    >
      <TextField
        name="username"
        testId="user-name"
        label={t('identifier.userName')}
        autoComplete="username"
        maxLength={256}
        isRequired
        value={userName}
        onChange={setUserName}
        error={isMissing ? t('identifier.required') : undefined}
      />
      <Button type="submit" variant="primary" testId="identifier-next" isPending={isPending}>
        {t('identifier.next')}
      </Button>
    </Form>
  );
}
